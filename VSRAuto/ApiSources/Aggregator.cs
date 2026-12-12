using System.Globalization;
using System.Text.RegularExpressions;
using VSRAuto.Tasks;

namespace VSRAuto.ApiSources;

/// <summary>Gom nhóm các bản ghi chi tiết của API thành một dòng số liệu cho mỗi giá trị của trường nhóm.</summary>
public static class Aggregator
{
    public static List<ApiUnitMetricRow> Apply(List<ApiUnitMetricRow> rows, AggregationConfig cfg, DateTime now, PeriodInfo? period = null)
    {
        if (!cfg.Enabled) return rows;
        if (string.IsNullOrWhiteSpace(cfg.GroupField)) throw new InvalidOperationException("Chưa chọn trường nhóm cho tổng hợp.");
        if (cfg.Measures.Count == 0) throw new InvalidOperationException("Chưa khai báo chỉ số tổng hợp nào.");
        var filters = cfg.Measures.Select(m => ParseFilter(m.Filter, now, period)).ToList();

        var groups = new Dictionary<string, List<ApiUnitMetricRow>>(StringComparer.OrdinalIgnoreCase);
        var order = new List<string>();
        foreach (var r in rows)
        {
            if (!r.Metrics.TryGetValue(cfg.GroupField, out var key) || string.IsNullOrWhiteSpace(key)) continue;
            key = key.Trim();
            if (!groups.TryGetValue(key, out var list)) { groups[key] = list = new(); order.Add(key); }
            list.Add(r);
        }

        var result = new List<ApiUnitMetricRow>();
        foreach (var key in order)
        {
            var metrics = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { [cfg.GroupField] = key };
            for (var i = 0; i < cfg.Measures.Count; i++)
            {
                var m = cfg.Measures[i];
                if (string.IsNullOrWhiteSpace(m.Name)) continue;
                var matched = groups[key].Where(r => filters[i].All(f => f(r.Metrics))).ToList();
                metrics[m.Name] = Compute(m, matched);
            }
            result.Add(new ApiUnitMetricRow { UnitName = key, Metrics = metrics });
        }
        return result;
    }

    private static string Compute(MeasureConfig m, List<ApiUnitMetricRow> rows)
    {
        string Val(ApiUnitMetricRow r) => r.Metrics.TryGetValue(m.Field, out var v) ? v : "";
        switch (m.Func)
        {
            case AggFunc.Count: return rows.Count.ToString(CultureInfo.InvariantCulture);
            case AggFunc.CountDistinct:
                return rows.Select(Val).Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count().ToString(CultureInfo.InvariantCulture);
            default:
                var nums = rows.Select(r => TryNumber(Val(r), out var d) ? (decimal?)d : null).Where(d => d != null).Select(d => d!.Value).ToList();
                if (m.Func == AggFunc.Sum) return Format(nums.Sum());
                return nums.Count == 0 ? "" : Format(m.Func == AggFunc.Min ? nums.Min() : nums.Max());
        }
    }

    private static string Format(decimal d) => d == decimal.Truncate(d) ? d.ToString("0", CultureInfo.InvariantCulture) : d.ToString("0.####", CultureInfo.InvariantCulture);

    private static bool TryNumber(string s, out decimal d)
    {
        s = (s ?? "").Trim();
        if (s.Contains(',') && !s.Contains('.')) s = s.Replace(',', '.');
        return decimal.TryParse(s, NumberStyles.Number | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out d);
    }

    private static readonly string[] DateFormats = { "dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd", "dd/MM/yyyy HH:mm:ss", "yyyy-MM-dd HH:mm:ss", "yyyy-MM-ddTHH:mm:ss" };
    private static bool TryDate(string s, out DateTime d) => DateTime.TryParseExact((s ?? "").Trim(), DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out d);

    private static readonly Regex Cond = new(@"^\s*(?<f>[^=!<>~\s]+?)\s*(?<op>>=|<=|!=|=|>|<|~)\s*(?<v>.*?)\s*$", RegexOptions.Compiled);
    private static readonly Regex EmptyCond = new(@"^\s*(?<f>\S+)\s+(?<op>!?empty)\s*$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>Phân tích bộ lọc; ném FormatException nếu cú pháp sai.</summary>
    public static List<Func<Dictionary<string, string>, bool>> ParseFilter(string? text, DateTime now, PeriodInfo? period = null)
    {
        var list = new List<Func<Dictionary<string, string>, bool>>();
        foreach (var part in (text ?? "").Split(new[] { ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
        {
            if (string.IsNullOrWhiteSpace(part)) continue;
            string Get(Dictionary<string, string> m, string f) => m.TryGetValue(f, out var v) ? v ?? "" : "";
            var em = EmptyCond.Match(part);
            if (em.Success)
            {
                var f = em.Groups["f"].Value; var want = em.Groups["op"].Value.StartsWith('!');
                list.Add(m => string.IsNullOrWhiteSpace(Get(m, f)) != want);
                continue;
            }
            var c = Cond.Match(part);
            if (!c.Success) throw new FormatException($"Điều kiện không hợp lệ: '{part.Trim()}'. Dùng: trường = giá trị | != | ~ | > | < | >= | <= | trường empty | trường !empty.");
            var field = c.Groups["f"].Value; var op = c.Groups["op"].Value;
            var rhs = TemplateVariables.Expand(c.Groups["v"].Value, now, period).Trim();
            // "tinhtrang = 2 | 4" nghĩa là bằng 2 HOẶC 4 (cũng áp dụng cho != và ~).
            var alts = rhs.Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (alts.Length == 0) alts = new[] { "" };
            list.Add(m =>
            {
                var lhs = Get(m, field).Trim();
                switch (op)
                {
                    case "=": return alts.Any(a => string.Equals(lhs, a, StringComparison.OrdinalIgnoreCase));
                    case "!=": return !alts.Any(a => string.Equals(lhs, a, StringComparison.OrdinalIgnoreCase));
                    case "~": return alts.Any(a => lhs.Contains(a, StringComparison.OrdinalIgnoreCase));
                }
                int cmp;
                if (TryDate(lhs, out var ld) && TryDate(rhs, out var rd)) cmp = ld.CompareTo(rd);
                else if (TryNumber(lhs, out var ln) && TryNumber(rhs, out var rn)) cmp = ln.CompareTo(rn);
                else return false;
                return op switch { ">" => cmp > 0, "<" => cmp < 0, ">=" => cmp >= 0, "<=" => cmp <= 0, _ => false };
            });
        }
        return list;
    }
}
