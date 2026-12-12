using System.Globalization;
using System.Text.RegularExpressions;

namespace VSRAuto.Tasks;

/// <summary>Biến ngày dùng trong tham số API và tên kỳ: {today}, {month_start:MM/yyyy}... Mặc định định dạng dd/MM/yyyy.
/// Cộng/trừ ngày: {period_end-6:yyyy-MM-dd}; hoặc khi cả ô chỉ có một biến: {period_end} - 6.</summary>
public static partial class TemplateVariables
{
    public static readonly string[] Names =
    {
        "today", "yesterday", "month_start", "month_end", "prev_month_start", "prev_month_end",
        "quarter_start", "quarter_end", "year_start", "year_end", "period_start", "period_end", "period_code"
    };

    [GeneratedRegex(@"\{([a-z_]+)(?:\s*([+-]\s*\d{1,3}))?(?::([^}]*))?\}")]
    private static partial Regex Token();

    // Phép cộng/trừ viết ngoài ngoặc chỉ nhận khi cả ô là một biến, để không đụng chữ như "Tháng {month_start:MM} - 2026".
    [GeneratedRegex(@"^\s*\{([a-z_]+)(?::([^}]*))?\}\s*([+-]\s*\d{1,3})\s*$")]
    private static partial Regex Outside();

    public static string Expand(string? template, DateTime now, PeriodInfo? period = null)
    {
        if (string.IsNullOrEmpty(template)) return string.Empty;
        template = Outside().Replace(template, m => "{" + m.Groups[1].Value + m.Groups[3].Value + (m.Groups[2].Success ? ":" + m.Groups[2].Value : "") + "}");
        return Token().Replace(template, match =>
        {
            var name = match.Groups[1].Value;
            if (name.StartsWith("period_", StringComparison.Ordinal) && period == null)
                throw new FormatException($"Biến {match.Value} cần kỳ báo cáo hợp lệ (ví dụ 202606).");
            var days = match.Groups[2].Success ? int.Parse(match.Groups[2].Value.Replace(" ", ""), CultureInfo.InvariantCulture) : 0;
            if (name == "period_code") return days == 0 ? period!.Code : throw new FormatException($"Không cộng/trừ ngày được với mã kỳ: {match.Value}.");
            var date = (name == "period_start" ? period!.Start : name == "period_end" ? period!.End : Resolve(name, now.Date))
                ?? throw new FormatException($"Biến không hợp lệ: {match.Value}. Hỗ trợ: {string.Join(", ", Names)}.");
            var format = match.Groups[3].Success && match.Groups[3].Value.Length > 0 ? match.Groups[3].Value : "dd/MM/yyyy";
            return date.AddDays(days).ToString(format, CultureInfo.InvariantCulture);
        });
    }

    private static DateTime? Resolve(string name, DateTime today)
    {
        var monthStart = new DateTime(today.Year, today.Month, 1);
        var quarterStart = new DateTime(today.Year, (today.Month - 1) / 3 * 3 + 1, 1);
        return name switch
        {
            "today" => today,
            "yesterday" => today.AddDays(-1),
            "month_start" => monthStart,
            "month_end" => monthStart.AddMonths(1).AddDays(-1),
            "prev_month_start" => monthStart.AddMonths(-1),
            "prev_month_end" => monthStart.AddDays(-1),
            "quarter_start" => quarterStart,
            "quarter_end" => quarterStart.AddMonths(3).AddDays(-1),
            "year_start" => new DateTime(today.Year, 1, 1),
            "year_end" => new DateTime(today.Year, 12, 31),
            _ => null
        };
    }
}
