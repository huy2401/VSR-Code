using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using VSRAuto.Tasks;

namespace VSRAuto.ApiSources;

/// <summary>Nguồn API cấu hình được: URL, phương thức, xác thực, tham số có biến ngày, đường dẫn mảng kết quả.</summary>
public sealed class ConfigurableApiSource
{
    private readonly ApiSourceConfig _cfg;
    private readonly HttpClient? _http;
    public ConfigurableApiSource(ApiSourceConfig cfg, HttpClient? http = null) { _cfg = cfg; _http = http; }

    /// <summary>Lấy toàn bộ dữ liệu (theo phân trang nếu bật) rồi tổng hợp nếu bật. maxPages giới hạn tạm thời (dùng cho gửi thử).</summary>
    public async Task<List<ApiUnitMetricRow>> FetchAsync(DateTime now, PeriodInfo? period = null, CancellationToken ct = default, int? maxPages = null)
    {
        var rows = (await FetchAllRawRowsAsync(now, period, ct, maxPages)).Rows;
        return Aggregator.Apply(Pivot.Apply(rows, _cfg.Pivot), _cfg.Aggregation, now, period);
    }

    /// <summary>Lấy các bản ghi gốc (chưa tổng hợp), kèm tổng số API báo và số trang đã gọi.</summary>
    public async Task<(List<ApiUnitMetricRow> Rows, int? Total, int Pages)> FetchAllRawRowsAsync(DateTime now, PeriodInfo? period = null, CancellationToken ct = default, int? maxPages = null)
    {
        var pg = _cfg.Paging;
        var cap = pg.MaxRecords > 0 ? pg.MaxRecords : int.MaxValue;
        LastTruncated = false; LastTotal = null; LastBeforeFilter = 0;
        // Điều kiện lọc áp ngay khi đọc từng trang; "Chỉ lấy tối đa" đếm trên các bản ghi đã lọc.
        var conds = string.IsNullOrWhiteSpace(_cfg.RowFilter) ? null : Aggregator.ParseFilter(_cfg.RowFilter, now, period);
        List<ApiUnitMetricRow> Filter(List<ApiUnitMetricRow> r) => conds == null ? r : r.Where(x => conds.All(c => c(x.Metrics))).ToList();
        if (!pg.Enabled)
        {
            var (status, body) = await FetchRawAsync(now, period, ct);
            if (status < 200 || status >= 300) throw new HttpRequestException($"API trả HTTP {status}: {(body.Length > 300 ? body[..300] : body)}");
            var parsed = Parse(body); LastTotal = ReadTotal(body) ?? parsed.Count; LastBeforeFilter = parsed.Count;
            var one = Filter(parsed);
            if (one.Count > cap) { one = one.Take(cap).ToList(); LastTruncated = true; }
            return (one, LastTotal, 1);
        }
        var all = new List<ApiUnitMetricRow>(); int? total = null; var pages = 0; string? prevFirst = null;
        var size = Math.Max(1, pg.PageSize); var fetched = 0;
        var limit = Math.Min(maxPages ?? int.MaxValue, Math.Max(1, pg.MaxPages));
        for (var page = pg.StartPage; pages < limit; page++)
        {
            ct.ThrowIfCancellationRequested();
            var overrides = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { [pg.PageField] = page.ToString(System.Globalization.CultureInfo.InvariantCulture) };
            if (!string.IsNullOrWhiteSpace(pg.SizeField)) overrides[pg.SizeField] = size.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var (status, body) = await FetchRawAsync(now, period, ct, overrides);
            if (status < 200 || status >= 300) throw new HttpRequestException($"API trả HTTP {status} ở trang {page}: {(body.Length > 300 ? body[..300] : body)}");
            var rows = Parse(body); pages++;
            total ??= ReadTotal(body);
            var firstRaw = rows.Count > 0 ? string.Join("\n", rows.Select(r => r.Raw.GetRawText())) : null;
            if (firstRaw != null && firstRaw == prevFirst)
                throw new InvalidDataException($"Trang {page} trả lại đúng dữ liệu của trang trước — API có thể không nhận tham số '{pg.PageField}'. Kiểm tra cấu hình Phân trang.");
            prevFirst = firstRaw;
            fetched += rows.Count; LastBeforeFilter = fetched;
            all.AddRange(Filter(rows));
            var more = total != null ? fetched < total : rows.Count >= size;
            if (all.Count >= cap) { LastTruncated = all.Count > cap || more; all = all.Take(cap).ToList(); break; }
            if (rows.Count == 0 || !more) break;
        }
        LastTotal = total;
        if (!LastTruncated && total != null && fetched < total && maxPages == null)
            throw new InvalidDataException($"Đã gọi {pages} trang nhưng mới có {fetched}/{total} bản ghi. Tăng 'Số trang tối đa' hoặc kiểm tra 'Kích thước trang' (API có thể giới hạn số bản ghi mỗi trang).");
        return (all, total, pages);
    }

    private int? ReadTotal(string body)
    {
        if (string.IsNullOrWhiteSpace(_cfg.Paging.TotalField)) return null;
        try
        {
            using var doc = JsonDocument.Parse(body);
            var cur = doc.RootElement;
            foreach (var part in _cfg.Paging.TotalField.Split('.', StringSplitOptions.RemoveEmptyEntries))
                if (cur.ValueKind != JsonValueKind.Object || !cur.TryGetProperty(part, out cur)) return null;
            return cur.ValueKind == JsonValueKind.Number && cur.TryGetInt32(out var n) ? n : int.TryParse(cur.ToString(), out var m) ? m : null;
        }
        catch (JsonException) { return null; }
    }

    /// <summary>Số bản ghi lấy được trước khi áp điều kiện lọc.</summary>
    public int LastBeforeFilter { get; private set; }

    /// <summary>Lần lấy gần nhất bị cắt theo "Chỉ lấy tối đa N bản ghi".</summary>
    public bool LastTruncated { get; private set; }
    /// <summary>Tổng số bản ghi API báo ở lần lấy gần nhất (nếu có).</summary>
    public int? LastTotal { get; private set; }

    /// <summary>Yêu cầu HTTP thô của lần gọi gần nhất (Authorization đã che) để so với Postman.</summary>
    public string LastRawRequest { get; private set; } = "";

    private static async Task<string> DescribeAsync(HttpRequestMessage m)
    {
        var sb = new StringBuilder($"{m.Method} {m.RequestUri}\n");
        foreach (var h in m.Headers)
            sb.Append(h.Key).Append(": ").Append(h.Key.Equals("Authorization", StringComparison.OrdinalIgnoreCase) ? (h.Value.FirstOrDefault()?.Split(' ')[0] ?? "") + " ***" : string.Join(", ", h.Value)).Append('\n');
        if (m.Content != null)
        {
            foreach (var h in m.Content.Headers) sb.Append(h.Key).Append(": ").Append(string.Join(", ", h.Value)).Append('\n');
            sb.Append('\n').Append(await m.Content.ReadAsStringAsync());
        }
        return sb.ToString();
    }

    /// <summary>Các tham số đã thực sự gửi ở lần gọi gần nhất (để đối chiếu với Postman).</summary>
    public string LastRequestSummary { get; private set; } = "";

    /// <summary>Gọi API và trả nguyên mã HTTP + nội dung (dùng cho nút chạy thử).</summary>
    public Task<(int Status, string Body)> FetchRawAsync(DateTime now, PeriodInfo? period = null, CancellationToken ct = default, Dictionary<string, string>? overrides = null)
        => FetchCoreAsync(now, period, ct, overrides, retriedLogin: false);

    /// <summary>Dựng yêu cầu HTTP (URL, thân, header) chưa có phần xác thực. Dùng chung cho gọi API và xuất cURL.</summary>
    public HttpRequestMessage BuildMessage(DateTime now, PeriodInfo? period = null, Dictionary<string, string>? overrides = null)
    {
        if (!Uri.TryCreate(_cfg.Url, UriKind.Absolute, out var uri) || (uri.Scheme != "https" && uri.Scheme != "http"))
            throw new InvalidOperationException("URL API không hợp lệ.");
        // Giá trị gõ cứng (không có biến {…}) luôn được giữ nguyên; gắn kỳ chỉ áp cho ô trống hoặc ô dùng biến ngày.
        string BoundValue(string name, string raw, string value)
        {
            if (!string.IsNullOrWhiteSpace(raw) && !raw.Contains('{')) return value;
            var b = _cfg.PeriodBindings.FirstOrDefault(x => x.Field.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (b == null) return value;
            if (period == null) throw new InvalidOperationException($"Trường '{name}' gắn với kỳ báo cáo nhưng chưa xác định được kỳ.");
            return b.Kind == PeriodValueKind.Code ? period.Code
                : (b.Kind == PeriodValueKind.Start ? period.Start : period.End).ToString(string.IsNullOrWhiteSpace(b.Format) ? "dd/MM/yyyy" : b.Format, System.Globalization.CultureInfo.InvariantCulture);
        }
        List<KeyValuePair<string, string>> Expand(IEnumerable<KeyValue> src, DateTime now) =>
            src.Where(p => p.Enabled && !string.IsNullOrWhiteSpace(p.Name))
               .Select(p => new KeyValuePair<string, string>(p.Name, overrides != null && overrides.TryGetValue(p.Name, out var ov) ? ov : BoundValue(p.Name, p.Value, TemplateVariables.Expand(p.Value, now, period)))).ToList();
        var query = Expand(_cfg.QueryParams, now);
        var pars = Expand(_cfg.Parameters, now);
        var parsInQuery = _cfg.Method == ApiMethod.Get || _cfg.Body == ApiBodyKind.Query;
        if (overrides != null)
            foreach (var o in overrides.Where(o => !query.Concat(pars).Any(p => p.Key.Equals(o.Key, StringComparison.OrdinalIgnoreCase))))
                pars.Add(new KeyValuePair<string, string>(o.Key, o.Value));
        if (parsInQuery) query.AddRange(pars);

        LastRequestSummary = string.Join("; ", query.Concat(parsInQuery ? Enumerable.Empty<KeyValuePair<string, string>>() : pars).Select(p => p.Key + "=" + p.Value));
        var full = uri.ToString();
        if (query.Count > 0)
            full += (uri.Query.Length > 0 ? "&" : "?") + string.Join("&", query.Select(p => Uri.EscapeDataString(p.Key) + "=" + Uri.EscapeDataString(p.Value)));
        var message = new HttpRequestMessage(_cfg.Method == ApiMethod.Get ? HttpMethod.Get : HttpMethod.Post, full);
        if (!parsInQuery && _cfg.Method == ApiMethod.Post)
        {
            if (_cfg.Body == ApiBodyKind.Json)
                message.Content = new StringContent(!string.IsNullOrWhiteSpace(_cfg.RawBody) ? TemplateVariables.Expand(_cfg.RawBody, now, period)
                    : JsonSerializer.Serialize(pars.ToDictionary(p => p.Key, p => p.Value)), Encoding.UTF8, "application/json");
            else message.Content = FormBody(pars);
        }
        foreach (var h in Expand(_cfg.Headers, now))
        {
            if (!message.Headers.TryAddWithoutValidation(h.Key, h.Value))
                message.Content?.Headers.TryAddWithoutValidation(h.Key, h.Value);
        }
        message.Headers.Accept.ParseAdd("application/json");
        return message;
    }

    private async Task<(int Status, string Body)> FetchCoreAsync(DateTime now, PeriodInfo? period, CancellationToken ct, Dictionary<string, string>? overrides, bool retriedLogin)
    {
        using var message = BuildMessage(now, period, overrides);
        var secret = SecretProtector.Unprotect(_cfg.ProtectedSecret);
        string? loginToken = null;
        if (_cfg.Auth == ApiAuthKind.BearerLogin)
            loginToken = await ApiTokenProvider.GetAsync(_cfg.TokenUrl, _cfg.Username, secret, _http, _cfg.TimeoutSeconds, ct, SecretProtector.Unprotect(_cfg.ProtectedSecurityCode));
        if (_cfg.Auth == ApiAuthKind.SsoLogin)
        {
            loginToken = await ApiTokenProvider.GetSsoAsync(_cfg.TokenUrl, _cfg.Username, secret, _cfg.TimeoutSeconds, ct);
            message.Headers.TryAddWithoutValidation("Tenant", "root"); // giống trang web
        }
        switch (_cfg.Auth)
        {
            case ApiAuthKind.Basic:
                message.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(_cfg.Username + ":" + secret))); break;
            case ApiAuthKind.Bearer:
                message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secret); break;
            case ApiAuthKind.BearerLogin:
            case ApiAuthKind.SsoLogin:
                message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", loginToken); break;
            case ApiAuthKind.Header when !string.IsNullOrWhiteSpace(_cfg.AuthHeaderName):
                message.Headers.TryAddWithoutValidation(_cfg.AuthHeaderName, secret); break;
        }

        LastRawRequest = await DescribeAsync(message);
        var http = _http ?? new HttpClient { Timeout = TimeSpan.FromSeconds(Math.Clamp(_cfg.TimeoutSeconds, 5, 600)) };
        try
        {
            using var response = await http.SendAsync(message, ct);
            var text = await response.Content.ReadAsStringAsync(ct);
            // Token hết hạn/bị thu hồi: bỏ token cũ, lấy token mới và gửi lại đúng một lần.
            if (_cfg.Auth is ApiAuthKind.BearerLogin or ApiAuthKind.SsoLogin && (int)response.StatusCode == 401 && !retriedLogin)
            {
                ApiTokenProvider.Invalidate(_cfg.TokenUrl, _cfg.Username);
                return await FetchCoreAsync(now, period, ct, overrides, retriedLogin: true);
            }
            return ((int)response.StatusCode, text);
        }
        finally { if (_http == null) http.Dispose(); }
    }

    /// <summary>
    /// Thân form x-www-form-urlencoded giống Postman: giữ nguyên '/' và ':' (vd 01/07/2026, https://...).
    /// Một số API (agent Domino .nsf?openagent) đọc thân thô, không giải mã %2F, nên ngày dạng 01%2F07%2F2026 bị bỏ qua.
    /// </summary>
    public static HttpContent FormBody(IEnumerable<KeyValuePair<string, string>> pars)
    {
        static string Enc(string v) => Uri.EscapeDataString(v ?? "").Replace("%2F", "/").Replace("%3A", ":");
        var text = string.Join("&", pars.Select(p => Enc(p.Key) + "=" + Enc(p.Value)));
        var content = new StringContent(text, Encoding.UTF8);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/x-www-form-urlencoded");
        return content;
    }

    /// <summary>Liệt kê các đường dẫn tới mảng bản ghi trong JSON (vd "data", "result.items") để chọn thay vì gõ tay.</summary>
    public static List<string> FindArrayPaths(string body)
    {
        var paths = new List<string>();
        try
        {
            using var doc = JsonDocument.Parse(body);
            void Walk(JsonElement e, string path, int depth)
            {
                if (e.ValueKind == JsonValueKind.Array)
                {
                    if (e.GetArrayLength() > 0 && e[0].ValueKind == JsonValueKind.Object) paths.Add(path);
                    return;
                }
                if (e.ValueKind != JsonValueKind.Object || depth > 4) return;
                foreach (var p in e.EnumerateObject()) Walk(p.Value, path.Length == 0 ? p.Name : path + "." + p.Name, depth + 1);
            }
            Walk(doc.RootElement, "", 0);
        }
        catch (JsonException) { }
        return paths;
    }

    public List<ApiUnitMetricRow> Parse(string body)
    {
        using var doc = JsonDocument.Parse(body);
        var items = Locate(doc.RootElement);
        if (items is null) throw new InvalidDataException("API không trả về danh sách JSON. Kiểm tra 'Đường dẫn mảng' hoặc response.");
        var result = new List<ApiUnitMetricRow>();
        foreach (var item in items.Value.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object) continue;
            var metrics = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var unit = string.Empty;
            foreach (var p in item.EnumerateObject())
            {
                var v = p.Value.ValueKind == JsonValueKind.String ? VSRAuto.Engine.AutoFillEngine.CleanHtml(Scalar(p.Value)) : Scalar(p.Value);
                metrics[p.Name] = v;
                if (!string.IsNullOrWhiteSpace(_cfg.RowKeyField)
                    ? string.Equals(p.Name, _cfg.RowKeyField, StringComparison.OrdinalIgnoreCase)
                    : IsUnitNameKey(p.Name)) unit = v;
            }
            result.Add(new ApiUnitMetricRow { UnitName = unit, Metrics = metrics, Raw = item.Clone() });
        }
        return result;
    }

    private JsonElement? Locate(JsonElement root)
    {
        if (!string.IsNullOrWhiteSpace(_cfg.ArrayPath))
        {
            var cur = root;
            foreach (var part in _cfg.ArrayPath.Split('.', StringSplitOptions.RemoveEmptyEntries))
            {
                if (cur.ValueKind != JsonValueKind.Object || !cur.TryGetProperty(part, out var next)) return null;
                cur = next;
            }
            return cur.ValueKind == JsonValueKind.Array ? cur : null;
        }
        return FindArray(root);
    }

    /// <summary>Không gắn tên cố định: lấy mảng bản ghi (object) nhiều phần tử nhất trong JSON; gốc là mảng thì dùng luôn.</summary>
    private static JsonElement? FindArray(JsonElement root)
    {
        if (root.ValueKind == JsonValueKind.Array) return root;
        JsonElement? best = null; var bestCount = -1;
        void Walk(JsonElement e, int depth)
        {
            if (e.ValueKind == JsonValueKind.Array)
            {
                var n = e.GetArrayLength();
                if (n > 0 && e[0].ValueKind == JsonValueKind.Object && n > bestCount) { best = e; bestCount = n; }
                return;
            }
            if (e.ValueKind != JsonValueKind.Object || depth > 4) return;
            foreach (var p in e.EnumerateObject()) Walk(p.Value, depth + 1);
        }
        Walk(root, 0);
        return best;
    }
    private static bool IsUnitNameKey(string key) => new[] { "donvithuchien", "don_vi_thuc_hien", "ten_don_vi", "donvithuchien_name", "org_name", "unitname", "tendonvi" }.Contains(key.Replace(" ", "_"), StringComparer.OrdinalIgnoreCase);
    private static string Scalar(JsonElement v) => v.ValueKind switch
    {
        JsonValueKind.String => v.GetString() ?? "",
        JsonValueKind.Number => v.ToString(),
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        JsonValueKind.Null or JsonValueKind.Undefined => "",
        _ => v.GetRawText()
    };
}
