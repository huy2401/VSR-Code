using System.Globalization;
using System.Text.Json;
using VSRAuto.Tasks;

namespace VSRAuto.ApiSources;

/// <summary>
/// Xoay dữ liệu "mỗi bản ghi là một chỉ tiêu, bên trong có danh sách đơn vị" thành "mỗi đơn vị một dòng":
/// trường "VPUB_07" (giaTri), "VPUB_14.tuSo", "VPUB_14.mauSo"… Số toàn tỉnh thành một dòng riêng.
/// </summary>
public static class Pivot
{
    private static readonly (string Json, string Suffix)[] Values = { ("giaTri", ""), ("tuSo", ".tuSo"), ("mauSo", ".mauSo") };

    public static List<ApiUnitMetricRow> Apply(List<ApiUnitMetricRow> rows, PivotConfig cfg)
    {
        if (!cfg.Enabled)
        {
            // Không xoay: chỉ tính thêm các trường Derived trên từng dòng (vd cộng hai cột của API).
            foreach (var row in rows)
                foreach (var d in cfg.Derived)
                    if (Calculate(row.Metrics, d.Value) is { } v) row.Metrics[d.Name] = v;
            return rows;
        }
        var total = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { [cfg.KeyField] = "", [cfg.LabelField] = cfg.TotalLabel };
        var units = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        var order = new List<Dictionary<string, string>>();
        foreach (var row in rows)
        {
            if (!row.Metrics.TryGetValue(cfg.CodeField, out var code) || string.IsNullOrWhiteSpace(code)) continue;
            Copy(row.Raw, total, code);
            if (!row.Raw.TryGetProperty(cfg.DetailField, out var list) || list.ValueKind != JsonValueKind.Array) continue;
            foreach (var item in list.EnumerateArray())
            {
                var key = Text(item, cfg.KeyField);
                if (key.Length == 0) continue;
                if (!units.TryGetValue(key, out var unit))
                {
                    unit = new(StringComparer.OrdinalIgnoreCase) { [cfg.KeyField] = key, [cfg.LabelField] = Text(item, cfg.LabelField) };
                    units[key] = unit; order.Add(unit);
                }
                Copy(item, unit, code);
            }
        }
        if (order.Count == 0 && total.Count == 2) throw new InvalidDataException($"Không tách được dữ liệu: bản ghi API không có trường '{cfg.CodeField}'.");
        if (!string.IsNullOrWhiteSpace(cfg.TotalLabel)) order.Insert(0, total);
        foreach (var m in order)
            foreach (var d in cfg.Derived)
                if (Calculate(m, d.Value) is { } v) m[d.Name] = v;
        return order.Select(m => new ApiUnitMetricRow { UnitName = m[cfg.LabelField], Metrics = m }).ToList();
    }

    private static void Copy(JsonElement from, Dictionary<string, string> to, string code)
    {
        foreach (var (json, suffix) in Values)
        {
            var v = Text(from, json);
            if (v.Length > 0) to[code + suffix] = v;
        }
    }

    private static string Text(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var p) && p.ValueKind != JsonValueKind.Null
            ? (p.ValueKind == JsonValueKind.String ? p.GetString() ?? "" : p.GetRawText()) : "";

    /// <summary>
    /// "A - B" hoặc "A + B - C" (cách nhau bằng dấu cách); "A + B / C + D" là tỷ lệ phần trăm (A+B)/(C+D), làm tròn 2 số.
    /// Thiếu một số hạng hoặc mẫu số bằng 0 thì không tính.
    /// </summary>
    private static string? Calculate(Dictionary<string, string> metrics, string expression)
    {
        var parts = expression.Split(" / ");
        if (parts.Length > 2) return null;
        if (parts.Length == 2)
            return Sum(metrics, parts[0]) is { } a && Sum(metrics, parts[1]) is { } b && b != 0
                ? Math.Round(a * 100 / b, 2).ToString(CultureInfo.InvariantCulture) : null;
        return Sum(metrics, expression)?.ToString(CultureInfo.InvariantCulture);
    }

    private static decimal? Sum(Dictionary<string, string> metrics, string expression)
    {
        decimal sum = 0, sign = 1;
        foreach (var token in expression.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (token is "+" or "-") { sign = token == "-" ? -1 : 1; continue; }
            if (!metrics.TryGetValue(token, out var s) || !decimal.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var n)) return null;
            sum += sign * n;
        }
        return sum;
    }
}
