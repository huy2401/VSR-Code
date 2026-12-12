using System.Globalization;
using System.Text.Json;

namespace VSRAuto.ApiSources;

public sealed class ApiFetchRequest
{
    public DateOnly FromDate { get; set; } = new(2026, 7, 1);
    public DateOnly ToDate { get; set; } = new(2026, 11, 30);
    public string DateFilterType { get; set; } = "thoihan";
    public string LoaiNhiemVu { get; set; } = "thuongxuyen";
    public string MauBaoCao { get; set; } = "solieunhiemvutoantinh";
    public string Username { get; set; } = "userpublicvbcddh";
    public string Password { get; set; } = string.Empty;
    public string Domain { get; set; } = "https://vanbanchidao.hatinh.gov.vn";
}

public sealed class ApiUnitMetricRow
{
    public string UnitName { get; init; } = string.Empty;
    public Dictionary<string, string> Metrics { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public JsonElement Raw { get; init; }
    /// <summary>Các trường gốc của API trước khi ánh xạ (dùng để lấy tên chỉ tiêu động).</summary>
    public Dictionary<string, string>? Original { get; init; }
    /// <summary>"code" hoặc "name": khớp dòng báo cáo chính xác theo mã/tên chỉ tiêu (từ ánh xạ cột mặc định).</summary>
    public string? KeyKind { get; init; }
    /// <summary>Giá trị cho cột mặc định (unit, stt) khi tạo chỉ tiêu con mới.</summary>
    public Dictionary<string, string>? Defaults { get; init; }
}

public interface IReportApiSource
{
    string SourceKey { get; }
    string DisplayName { get; }
    Task<List<ApiUnitMetricRow>> FetchAsync(ApiFetchRequest request, CancellationToken cancellationToken = default);
}

public sealed class VbcddhApiSource : IReportApiSource
{
    public const string Endpoint = "https://hscv.hatinh.gov.vn/qlvb/vbcddh.nsf/apigetsolieunhiemvu?openagent";
    private readonly HttpClient _http;

    public VbcddhApiSource(HttpClient? httpClient = null) => _http = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
    public string SourceKey => "vbcddh.tasks";
    public string DisplayName => "VBCDDH — Thống kê nhiệm vụ";

    public async Task<List<ApiUnitMetricRow>> FetchAsync(ApiFetchRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
            throw new InvalidOperationException("Nhập tài khoản và mật khẩu API VBCDDH.");
        if (request.ToDate < request.FromDate) throw new ArgumentException("Ngày đến phải bằng hoặc sau ngày bắt đầu.");
        if (request.DateFilterType is not ("thoihan" or "ngaynhan")) throw new ArgumentException("Kiểu lọc ngày không hợp lệ.");

        var dateKey = request.DateFilterType == "thoihan" ? "thoihan" : "ngaynhan";
        var fields = new List<KeyValuePair<string, string>>
        {
            new("maubaocao", request.MauBaoCao),
            new("q_loainhiemvu", request.LoaiNhiemVu),
            new(dateKey + "_from", request.FromDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)),
            new(dateKey + "_to", request.ToDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)),
            new("domain", request.Domain)
        };
        using var message = new HttpRequestMessage(HttpMethod.Post, Endpoint)
        {
            Content = ConfigurableApiSource.FormBody(fields)
        };
        var basic = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(request.Username + ":" + request.Password));
        message.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Basic", basic);
        message.Headers.Accept.ParseAdd("application/json");
        using var response = await _http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode) throw new HttpRequestException($"API trả HTTP {(int)response.StatusCode}: {Trim(body)}");
        using var doc = JsonDocument.Parse(body);
        var items = FindArray(doc.RootElement);
        if (items is null) throw new InvalidDataException("API không trả về danh sách JSON. Kiểm tra response hoặc tham số mẫu.");
        var result = new List<ApiUnitMetricRow>();
        foreach (var item in items.Value.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object) continue;
            var metrics = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string unit = string.Empty;
            foreach (var p in item.EnumerateObject())
            {
                if (IsUnitNameKey(p.Name)) unit = Scalar(p.Value);
                metrics[p.Name] = Scalar(p.Value);
            }
            result.Add(new ApiUnitMetricRow { UnitName = unit, Metrics = metrics, Raw = item.Clone() });
        }
        return result;
    }

    private static JsonElement? FindArray(JsonElement root)
    {
        if (root.ValueKind == JsonValueKind.Array) return root;
        if (root.ValueKind != JsonValueKind.Object) return null;
        foreach (var p in root.EnumerateObject())
        {
            if (p.Value.ValueKind == JsonValueKind.Array && new[] { "data", "items", "rows", "result", "results" }.Contains(p.Name, StringComparer.OrdinalIgnoreCase)) return p.Value;
        }
        foreach (var p in root.EnumerateObject())
            if (p.Value.ValueKind == JsonValueKind.Object && FindArray(p.Value) is { } nested) return nested;
        return null;
    }
    private static bool IsUnitNameKey(string key) => new[] { "donvithuchien", "don_vi_thuc_hien", "ten_don_vi", "donvithuchien_name", "org_name", "unitname", "tendonvi", "ten don vi" }.Contains(key.Replace(" ", "_"), StringComparer.OrdinalIgnoreCase);
    private static string Scalar(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString() ?? string.Empty,
        JsonValueKind.Number => value.ToString(),
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        JsonValueKind.Null or JsonValueKind.Undefined => string.Empty,
        _ => value.GetRawText()
    };
    private static string Trim(string text) => text.Length > 400 ? text[..400] : text;
}
