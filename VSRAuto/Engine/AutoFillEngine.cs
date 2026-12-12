using VSR.Helpers;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using VSR.Models;
using VSRAuto.ApiSources;
using VSRAuto.Tasks;

namespace VSRAuto.Engine;

public sealed class AutoFillEngine
{
    public static string NormalizeKey(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var decomposed = value.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c));
            else sb.Append(' ');
        }
        return Regex.Replace(sb.ToString().Normalize(NormalizationForm.FormC), @"\s+", " ").Trim();
    }

    public (List<AutoFillPreviewRow> Rows, List<string> Warnings) BuildPreview(
        List<ApiUnitMetricRow> apiRows, List<IndicatorItem> indicators, List<ColumnHeaderInfo> headers)
    {
        var (rows, warnings, _) = BuildPreviewDetailed(apiRows, indicators, headers);
        return (rows, warnings);
    }

    /// <summary>Như BuildPreview, kèm danh sách dòng API không khớp chỉ tiêu nào (ứng viên để thêm chỉ tiêu con).</summary>
    /// <summary>Các cặp (dòng API, chỉ tiêu) khớp trong lần BuildPreviewDetailed gần nhất.</summary>
    public List<(ApiUnitMetricRow Api, IndicatorItem Ind)> LastMatches { get; } = new();

    public (List<AutoFillPreviewRow> Rows, List<string> Warnings, List<ApiUnitMetricRow> Unmatched) BuildPreviewDetailed(
        List<ApiUnitMetricRow> apiRows, List<IndicatorItem> indicators, List<ColumnHeaderInfo> headers, List<RowMap>? rowMaps = null)
    {
        var unmatched = new List<ApiUnitMetricRow>();
        LastMatches.Clear();
        var rows = new List<AutoFillPreviewRow>();
        var warnings = new List<string>();
        var writableIndicators = indicators.Where(i => !i.IsHeader && i.IsEditable).ToList();
        // Chuẩn hóa mỗi chỉ tiêu một lần rồi lập bảng tra; dò lại cả danh sách cho từng dòng API là O(n×m).
        var keys = writableIndicators.Select(i => (Ind: i, Code: NormalizeKey(i.IndCode), Name: NormalizeKey(i.IndName))).ToList();
        var byCode = keys.ToLookup(k => k.Code, k => k.Ind, StringComparer.Ordinal);
        var byName = keys.ToLookup(k => k.Name, k => k.Ind, StringComparer.Ordinal);
        foreach (var api in apiRows)
        {
            var unit = NormalizeKey(api.UnitName);
            List<IndicatorItem> matches;
            var manual = rowMaps?.FirstOrDefault(rm => NormalizeKey(rm.ApiValue) == unit && unit.Length > 0);
            var manualTarget = manual == null ? null : FindIndicator(writableIndicators, manual.Indicator);
            if (manualTarget != null) matches = new List<IndicatorItem> { manualTarget };
            else if (api.KeyKind == "code") matches = byCode[unit].ToList();
            else if (api.KeyKind == "name") matches = byName[unit].ToList();
            else matches = string.IsNullOrEmpty(unit)
                ? writableIndicators
                : keys.Where(k => k.Name.Contains(unit, StringComparison.Ordinal) || unit.Contains(k.Name, StringComparison.Ordinal) || k.Code == unit).Select(k => k.Ind).ToList();
            // Ưu tiên khớp chính xác tên/mã để "Sở A" không khớp nhầm "Sở AB".
            var exact = string.IsNullOrEmpty(unit) ? matches : matches.Where(i => NormalizeKey(i.IndName) == unit || NormalizeKey(i.IndCode) == unit).ToList();
            if (exact.Count > 0) matches = exact;
            if (matches.Count == 0)
            {
                warnings.Add($"Không khớp đơn vị/dòng API: {api.UnitName}");
                unmatched.Add(api);
                continue;
            }
            if (matches.Count > 1 && !string.IsNullOrEmpty(unit))
            {
                warnings.Add($"Đơn vị API '{api.UnitName}' khớp nhiều dòng; bỏ qua để tránh ghi nhầm.");
                continue;
            }
            foreach (var ind in matches)
            {
                LastMatches.Add((api, ind));
                foreach (var metric in api.Metrics)
                {
                    // "Tên cột#2" = cột thứ 2 trùng tên đó (vd báo cáo có hai cột "Quá hạn").
                    var nth = Regex.Match(metric.Key, @"^(.*)#(\d+)$");
                    var key = NormalizeKey(nth.Success ? nth.Groups[1].Value : metric.Key);
                    var col = headers.Where(h => new[] { h.HeaderName, h.FldCode, h.AttrCode, h.Field }.Any(x => NormalizeKey(x) == key))
                        .Skip(nth.Success ? Math.Max(0, int.Parse(nth.Groups[2].Value) - 1) : 0).FirstOrDefault();
                    if (col is null || string.IsNullOrWhiteSpace(metric.Value)) continue;
                    var oldValue = ind.GetColumnValue(col.FldCode);
                    var newValue = AsCellValue(col, metric.Value);
                    rows.Add(new AutoFillPreviewRow
                    {
                        Target = ind,
                        UnitName = api.UnitName,
                        IndicatorCode = ind.IndCode,
                        IndicatorName = ind.IndName,
                        ColumnCode = col.FldCode,
                        ColumnName = col.HeaderName,
                        OldValue = oldValue,
                        NewValue = newValue,
                        Status = SameValue(col, oldValue, newValue) ? "Giữ nguyên" : "Cập nhật"
                    });
                }
            }
        }
        if (rows.Count == 0) warnings.Add("Không tìm thấy chỉ tiêu/cột API tương ứng với báo cáo. Chưa thay đổi dữ liệu.");
        return (rows, warnings, unmatched);
    }

    /// <summary>Số của API dùng dấu chấm thập phân (như Oracle). Đổi sang dạng ô báo cáo (kiểu Việt Nam) để lúc gửi ra đúng số API:
    /// nếu để nguyên, "1.567" bị hiểu là một nghìn năm trăm sáu mươi bảy.</summary>
    private static string AsCellValue(ColumnHeaderInfo col, string value) =>
        decimal.TryParse(value.Trim(), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out _)
            ? ReportValueCodec.ForDisplay(col, value.Trim()) : value;

    /// <summary>So theo giá trị sẽ gửi lên IOC: ô số "1.527" (IOC hiển thị) và "1527" (API) là một, không tính là thay đổi.</summary>
    private static bool SameValue(ColumnHeaderInfo col, string? oldValue, string newValue)
    {
        var a = ReportValueCodec.ForSave(col, oldValue?.Trim()).Trim();
        var b = ReportValueCodec.ForSave(col, newValue.Trim()).Trim();
        return a == b || (!col.IsStringColumn
            && decimal.TryParse(a, NumberStyles.Number, CultureInfo.InvariantCulture, out var x)
            && decimal.TryParse(b, NumberStyles.Number, CultureInfo.InvariantCulture, out var y) && x == y);
    }

    /// <summary>Áp bảng ánh xạ: trường API → cột báo cáo. Nếu tắt tự khớp theo tên, chỉ giữ trường đã ánh xạ.</summary>
    public const string DefaultSuffix = " (mặc định)";
    public const string ColStt = "STT", ColCode = "Mã chỉ tiêu", ColName = "Tên chỉ tiêu", ColUnit = "Đơn vị tính";
    /// <summary>Các cột mặc định của báo cáo VSR (STT, Mã chỉ tiêu, Tên chỉ tiêu, Đơn vị tính).</summary>
    public static readonly string[] DefaultColumns = { ColStt, ColCode, ColName, ColUnit };

    public static string StripDefaultSuffix(string? s) => (s ?? "").Replace(DefaultSuffix, "").Trim();
    public static bool IsDefaultColumn(string? s) => DefaultColumns.Any(d => NormalizeKey(d) == NormalizeKey(StripDefaultSuffix(s)));

    public static List<ApiUnitMetricRow> ApplyMapping(List<ApiUnitMetricRow> rows, MappingConfig mapping)
    {
        var map = mapping.Fields.Where(f => !string.IsNullOrWhiteSpace(f.ApiField) && !string.IsNullOrWhiteSpace(f.Column))
            .Select(f => (Api: f.ApiField, Col: StripDefaultSuffix(f.Column), Tr: f.Translate)).ToList();
        if (map.Count == 0 && mapping.AutoMapByHeaderName && string.IsNullOrWhiteSpace(mapping.KeyField)) return rows;
        var result = new List<ApiUnitMetricRow>();
        foreach (var r in rows)
        {
            var m = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (mapping.AutoMapByHeaderName) foreach (var kv in r.Metrics) m[kv.Key] = kv.Value;
            var unitName = r.UnitName; string? keyKind = r.KeyKind; var defaults = new Dictionary<string, string>();
            if (!string.IsNullOrWhiteSpace(mapping.KeyField) && r.Metrics.TryGetValue(mapping.KeyField, out var keyVal))
            {
                unitName = keyVal; keyKind = mapping.KeyBy == RowMatchKind.ByCode ? "code" : "name";
            }
            foreach (var (api, col, tr) in map)
            {
                if (!TryResolveField(r.Metrics, api, out var v)) continue;
                if (!api.Contains('{')) m.Remove(api);
                v = TranslateValue(v, tr);
                var key = NormalizeKey(col);
                var hasExplicitKey = !string.IsNullOrWhiteSpace(mapping.KeyField);
                if (key == NormalizeKey(ColCode)) { defaults["code"] = v; if (!hasExplicitKey) { unitName = v; keyKind = "code"; } }
                else if (key == NormalizeKey(ColName)) { defaults["name"] = v; if (!hasExplicitKey && keyKind != "code") { unitName = v; keyKind = "name"; } }
                else if (key == NormalizeKey(ColUnit)) defaults["unit"] = v;
                else if (key == NormalizeKey(ColStt)) defaults["stt"] = v;
                else m[col] = v;
            }
            result.Add(new ApiUnitMetricRow { UnitName = unitName, Metrics = m, Raw = r.Raw, Original = r.Original ?? r.Metrics, KeyKind = keyKind, Defaults = defaults.Count > 0 ? defaults : null });
        }
        return result;
    }

    /// <summary>
    /// Lấy giá trị theo tên trường, hoặc ghép nhiều trường bằng mẫu như "{sokyhieu} - {trichyeu}".
    /// "trường#khóa" (hoặc "{trường#khóa}") trích giá trị của khóa con trong trường có nội dung dạng JSON/đối tượng, vd "ketquathuchien#ykien";
    /// nếu có nhiều đối tượng thì nối các giá trị bằng "; ".
    /// </summary>
    public static bool TryResolveField(Dictionary<string, string> metrics, string field, out string value)
    {
        if (!field.Contains('{') && !field.Contains('#') && !field.Contains('[')) return metrics.TryGetValue(field, out value!);
        var template = field.Contains('{') ? field : "{" + field + "}";
        var any = false;
        // Cụm tùy chọn [[ ... ]]: bỏ cả cụm (kể cả chữ cố định bên trong) nếu có bất kỳ {trường} nào trong cụm trống.
        // Vd "Đã hoàn thành [[(Có văn bản: {a} ngày {b})]]".
        template = Regex.Replace(template, @"\[\[(.*?)\]\]", gm =>
        {
            var inner = gm.Groups[1].Value;
            var complete = true; var found = false;
            var text = ReplaceFieldTokens(metrics, inner, ref found, ref complete);
            if (!complete || !found) return "";
            any = true;
            return text.Replace("{", "").Replace("}", ""); // không để giá trị chứa { } bị xử lý lần nữa
        });
        var complete2 = true;
        value = ReplaceFieldTokens(metrics, template, ref any, ref complete2);
        value = value.Replace("", "{").Replace("", "}");
        value = NormalizeSpaces(value);
        return any && value.Length > 0;
    }

    /// <summary>Thay các {trường}, {trường#khóa}, {trường[phần:cỡ]} trong mẫu bằng giá trị; complete=false nếu có trường trống.</summary>
    private static string ReplaceFieldTokens(Dictionary<string, string> metrics, string template, ref bool any, ref bool complete)
    {
        var anyLocal = any; var completeLocal = complete;
        var result = Regex.Replace(template, @"\{([^}]+)\}", mm =>
        {
            var token = mm.Groups[1].Value.Trim();
            // Quy đổi mã → chữ ngay trong mẫu: {trường#khóa|1=Đã hoàn thành;0=Chưa hoàn thành}
            string? table = null;
            var bar = token.IndexOf('|');
            if (bar >= 0) { table = token[(bar + 1)..]; token = token[..bar].Trim(); }
            int part = 0, size = 0;
            var pm = Regex.Match(token, @"\[\s*(\d+)\s*:\s*(\d+)\s*\]\s*$");
            if (pm.Success) { part = int.Parse(pm.Groups[1].Value); size = int.Parse(pm.Groups[2].Value); token = token[..pm.Index].Trim(); }
            var hash = token.IndexOf('#');
            var name = hash >= 0 ? token[..hash].Trim() : token;
            if (!metrics.TryGetValue(name, out var x) || string.IsNullOrWhiteSpace(x)) { completeLocal = false; return ""; }
            if (hash >= 0) x = ExtractKey(x, token[(hash + 1)..].Trim());
            if (string.IsNullOrWhiteSpace(x)) { completeLocal = false; return ""; }
            if (table != null) x = string.Join("; ", x.Split("; ").Select(v => TranslateValue(v, table)));
            if (part > 0 && size > 0)
            {
                var parts = SplitText(NormalizeSpaces(x), size);
                x = part <= parts.Count ? parts[part - 1] : "";
                if (string.IsNullOrWhiteSpace(x)) { completeLocal = false; return ""; }
            }
            anyLocal = true; return x;
        });
        any = anyLocal; complete = completeLocal;
        return result;
    }

    /// <summary>
    /// Kiểm tra các trường được chia nhiều cột (vd noidung[1:1000], noidung[2:1000]): nội dung nào cần nhiều đoạn hơn số cột đã ánh xạ
    /// thì phần dư sẽ không được ghi. Trả về mô tả các trường hợp đó (rỗng nếu đủ cột).
    /// </summary>
    public static List<string> FindSplitOverflow(IEnumerable<ApiUnitMetricRow> rows, IEnumerable<FieldMap> fields)
    {
        var specs = fields.SelectMany(f => Regex.Matches(f.ApiField ?? "", @"(?:^|\{)\s*([^{}\[\]#]+?)(?:#([^{}\[\]]+?))?\s*\[\s*(\d+)\s*:\s*(\d+)\s*\]")
                .Select(m => (Name: m.Groups[1].Value.Trim(), Key: m.Groups[2].Value.Trim(), Part: int.Parse(m.Groups[3].Value), Size: int.Parse(m.Groups[4].Value))))
            .GroupBy(x => (x.Name, x.Key, x.Size)).Select(g => (g.Key.Name, g.Key.Key, g.Key.Size, MaxPart: g.Max(x => x.Part))).ToList();
        var result = new List<string>();
        if (specs.Count == 0) return result;
        foreach (var r in rows)
        {
            var src = r.Original ?? r.Metrics;
            foreach (var sp in specs)
            {
                if (!src.TryGetValue(sp.Name, out var v) || string.IsNullOrWhiteSpace(v)) continue;
                if (sp.Key.Length > 0) v = ExtractKey(v, sp.Key);
                var n = SplitText(NormalizeSpaces(v), sp.Size).Count;
                if (n > sp.MaxPart)
                    result.Add($"{r.UnitName}: '{sp.Name}{(sp.Key.Length > 0 ? "#" + sp.Key : "")}' cần {n} cột × {sp.Size} ký tự nhưng mới ánh xạ {sp.MaxPart} — thêm ánh xạ {sp.Name}{(sp.Key.Length > 0 ? "#" + sp.Key : "")}[{sp.MaxPart + 1}:{sp.Size}]");
            }
        }
        return result;
    }

    /// <summary>Ký tự được phép ngắt đoạn: khoảng trắng và dấu câu, để không cắt đôi một chữ.</summary>
    private static readonly char[] BreakChars = { ' ', '#', ',', ';', '.', ':', '!', '?', ')', ']', '}', '/', '-', '–', '—', '|', '\n' };

    /// <summary>Gộp khoảng trắng thừa nhưng GIỮ xuống dòng (từ &lt;br&gt; của API).</summary>
    public static string NormalizeSpaces(string? s)
    {
        var t = Regex.Replace(s ?? "", @"[^\S\n]+", " ");
        t = Regex.Replace(t, @" *\n *", "\n");
        t = Regex.Replace(t, @"\n{3,}", "\n\n");
        return t.Trim();
    }

    /// <summary>
    /// Đổi nội dung HTML của API thành văn bản thường: &lt;br&gt;, &lt;/p&gt;, &lt;/div&gt;, &lt;/li&gt; → xuống dòng; bỏ các thẻ khác; giải mã &amp;nbsp; &amp;amp;...
    /// Chuỗi không có '&lt;' hoặc '&amp;' được giữ nguyên.
    /// </summary>
    public static string CleanHtml(string? s)
    {
        if (string.IsNullOrEmpty(s) || (s.IndexOf('<') < 0 && s.IndexOf('&') < 0)) return s ?? "";
        var t = Regex.Replace(s, @"<\s*br\s*/?\s*>|<\s*/\s*(p|div|li|tr)\s*>", "\n", RegexOptions.IgnoreCase);
        t = Regex.Replace(t, @"<\s*/?\s*[a-zA-Z][^>]*>", "");
        t = System.Net.WebUtility.HtmlDecode(t).Replace(' ', ' ');
        return NormalizeSpaces(t);
    }

    /// <summary>
    /// Chia văn bản thành các đoạn tối đa size ký tự, ngắt tại khoảng trắng/dấu câu gần nhất trước giới hạn.
    /// Chỉ cắt cứng giữa chữ khi trong cả đoạn không có chỗ ngắt nào (hoặc chỗ ngắt quá gần đầu đoạn).
    /// </summary>
    public static List<string> SplitText(string text, int size)
    {
        var parts = new List<string>();
        if (size <= 0) { parts.Add(text); return parts; }
        var rest = text.Trim();
        while (rest.Length > size)
        {
            var cut = rest.LastIndexOfAny(BreakChars, size - 1) + 1; // ký tự ngắt (vd dấu phẩy) nằm cuối đoạn trước, không vượt size
            if (rest[size] == ' ') cut = size;                          // ngay sau giới hạn là dấu cách: lấy trọn size ký tự
            if (cut < size / 2) cut = size;                            // không có chỗ ngắt hợp lý: cắt cứng
            parts.Add(rest[..cut].TrimEnd());
            rest = rest[cut..].TrimStart();
        }
        if (rest.Length > 0) parts.Add(rest);
        return parts;
    }

    /// <summary>Trích giá trị chuỗi của khóa trong văn bản dạng JSON (kể cả nháy đơn). Nhiều kết quả được nối bằng "; ".</summary>
    public static string ExtractKey(string text, string key)
    {
        if (string.IsNullOrEmpty(key)) return "";
        var pattern = "['\"]" + Regex.Escape(key) + """['"]\s*:\s*(?:'((?:[^'\\]|\\.)*)'|"((?:[^"\\]|\\.)*)"|(-?[0-9][0-9.]*))""";
        var rx = new Regex(pattern, RegexOptions.IgnoreCase);
        var parts = rx.Matches(text).Select(m => (m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Value).Trim())
            .Where(v => v.Length > 0).ToList();
        return string.Join("; ", parts);
    }

    /// <summary>Quy đổi giá trị theo bảng "mã=chữ;mã=chữ".</summary>
    public static string TranslateValue(string value, string? table)
    {
        if (string.IsNullOrWhiteSpace(table)) return value;
        foreach (var part in table.Split(new[] { ';', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var i = part.IndexOf('=');
            if (i <= 0) continue;
            if (string.Equals(part[..i].Trim(), value.Trim(), StringComparison.OrdinalIgnoreCase)) return part[(i + 1)..].Trim();
        }
        return value;
    }

    /// <summary>Tìm chỉ tiêu theo chuỗi "mã | tên", chỉ mã hoặc chỉ tên.</summary>
    public static IndicatorItem? FindIndicator(IEnumerable<IndicatorItem> indicators, string? text)
    {
        var t = (text ?? "").Split('|')[0].Trim();
        var key = NormalizeKey(t);
        if (key.Length == 0) return null;
        var list = indicators.Where(i => !i.IsHeader).ToList();
        return list.FirstOrDefault(i => NormalizeKey(i.IndCode) == key) ?? list.FirstOrDefault(i => NormalizeKey(i.IndName) == key);
    }

    /// <summary>Chọn dòng cha cho chỉ tiêu động: theo tên/mã đã cấu hình, hoặc dòng cha duy nhất có ALLOW_ADD_ROW.</summary>
    public static (IndicatorItem? Parent, string Error) FindDynamicParent(List<IndicatorItem> indicators, DynamicRowsConfig cfg)
    {
        var parents = indicators.Where(i => i.AllowAddRow && !i.IsSubInd).ToList();
        if (parents.Count == 0) return (null, "Báo cáo không có chỉ tiêu nào cho phép thêm dòng con (ALLOW_ADD_ROW).");
        var key = NormalizeKey(cfg.ParentMatch);
        if (key.Length > 0)
        {
            var hit = parents.Where(i => NormalizeKey(i.IndName) == key || NormalizeKey(i.IndCode) == key).ToList();
            if (hit.Count == 0) hit = parents.Where(i => NormalizeKey(i.IndName).Contains(key)).ToList();
            return hit.Count == 1 ? (hit[0], "") : (null, hit.Count == 0
                ? $"Không có chỉ tiêu cha cho phép thêm dòng con khớp '{cfg.ParentMatch}'."
                : $"Có {hit.Count} chỉ tiêu cha khớp '{cfg.ParentMatch}'; hãy nhập chính xác hơn.");
        }
        return parents.Count == 1 ? (parents[0], "") : (null, $"Báo cáo có {parents.Count} chỉ tiêu cha cho phép thêm dòng con ({string.Join("; ", parents.Take(5).Select(p => p.IndName))}); hãy chỉ định chỉ tiêu cha.");
    }

    /// <summary>Tên chỉ tiêu mới cho một dòng API (rỗng nếu không xác định được).</summary>
    public static string DynamicName(ApiUnitMetricRow api, DynamicRowsConfig cfg)
    {
        if (api.Defaults != null && api.Defaults.TryGetValue("name", out var dn) && !string.IsNullOrWhiteSpace(dn)) return dn.Trim();
        if (!string.IsNullOrWhiteSpace(cfg.NameField) && (api.Original ?? api.Metrics).TryGetValue(cfg.NameField, out var v) && !string.IsNullOrWhiteSpace(v)) return v.Trim();
        return api.UnitName?.Trim() ?? "";
    }

    /// <summary>
    /// Áp thông số mặc định (tên, đơn vị tính, STT; mã chỉ khi tạo mới) CHỈ cho chỉ tiêu con thuộc chỉ tiêu cha được đánh dấu cho phép thêm dòng.
    /// Chỉ tiêu thường không bao giờ bị đổi các thông số này. Trả về true nếu có thay đổi.
    /// </summary>
    public static bool ApplySubIndicatorDefaults(IndicatorItem ind, ApiUnitMetricRow api, IEnumerable<IndicatorItem> all, bool isNew, HashSet<string>? usedCodes = null)
    {
        if (api.Defaults == null || !ind.IsSubInd) return false;
        var parent = all.FirstOrDefault(i => i.IndId == ind.ParentId && !i.IsSubInd);
        if (parent == null || !parent.AllowAddRow) return false;
        var changed = false;
        void Set(string key, Func<string> get, Action<string> set)
        {
            if (!api.Defaults.TryGetValue(key, out var v) || string.IsNullOrWhiteSpace(v)) return;
            v = v.Trim();
            if (get() == v) return;
            set(v); changed = true;
        }
        Set("name", () => ind.IndName, v => ind.IndName = v);
        Set("unit", () => ind.IndUnit, v => ind.IndUnit = v);
        Set("stt", () => ind.SttDisplay, v => ind.SttDisplay = v);
        if (isNew && api.Defaults.TryGetValue("code", out var code) && !string.IsNullOrWhiteSpace(code)
            // usedCodes (tập mã đã chuẩn hóa) giúp thêm hàng loạt không phải dò cả danh sách cho từng dòng.
            && (usedCodes?.Add(NormalizeKey(code)) ?? !all.Any(i => !ReferenceEquals(i, ind) && NormalizeKey(i.IndCode) == NormalizeKey(code))))
        { ind.IndCode = code.Trim(); changed = true; }
        return changed;
    }

    public void ApplyPreviewToIndicators(IEnumerable<AutoFillPreviewRow> previewRows, List<IndicatorItem> indicators)
    {
        Dictionary<(string, string), IndicatorItem>? byKey = null; // chỉ lập khi có ô không mang sẵn dòng
        foreach (var row in previewRows.Where(r => r.Status == "Cập nhật"))
        {
            var indicator = row.Target;
            if (indicator is null)
            {
                if (byKey is null)
                {
                    byKey = new();
                    foreach (var i in indicators) byKey.TryAdd((i.IndName, i.IndCode), i); // trùng thì giữ dòng đầu
                }
                byKey.TryGetValue((row.IndicatorName, row.IndicatorCode), out indicator);
            }
            indicator?.SetColumnValue(row.ColumnCode, row.NewValue);
        }
    }
}
