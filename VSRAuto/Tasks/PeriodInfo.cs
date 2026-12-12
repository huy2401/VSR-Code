using System.Globalization;
using VSR.Services;

namespace VSRAuto.Tasks;

public enum PeriodKind { Month, Quarter, HalfYear, Year, Day, Week, Range }

/// <summary>Kỳ báo cáo theo chuẩn VSR/IOC: 202606 = tháng 06/2026, 20262 = quý 2, 2026 = năm, 20260615 = ngày, 20261 = nửa đầu năm.</summary>
public sealed record PeriodInfo(string Code, PeriodKind Kind, DateTime Start, DateTime End)
{
    public string Label => Kind switch
    {
        PeriodKind.Month => $"Tháng {Start:MM/yyyy}",
        PeriodKind.Quarter => $"Quý {(Start.Month - 1) / 3 + 1}/{Start:yyyy}",
        PeriodKind.HalfYear => $"{(Start.Month == 1 ? "6 tháng đầu năm" : "6 tháng cuối năm")} {Start:yyyy}",
        PeriodKind.Year => $"Năm {Start:yyyy}",
        PeriodKind.Day => $"Ngày {Start:dd/MM/yyyy}",
        PeriodKind.Range => $"Từ {Start:dd/MM/yyyy} đến {End:dd/MM/yyyy}",
        _ => $"Tuần từ {Start:dd/MM/yyyy} đến {End:dd/MM/yyyy}"
    };

    /// <summary>Phân tích mã kỳ. submitType: 2 tháng, 3 quý, 4 năm, 5 ngày, 6 tuần, 8 nửa năm (null = tự suy từ độ dài mã).</summary>
    public static PeriodInfo? TryParse(string? code, string? submitType = null)
    {
        var s = (code ?? "").Trim();
        if (s.Length < 4 || !s.All(char.IsDigit) || !int.TryParse(s[..4], out var y) || y < 1900 || y > 2200) return null;
        var type = submitType;
        if (string.IsNullOrEmpty(type))
            type = s.Length switch { 4 => "4", 5 => "3", 6 => "2", 8 => "5", 7 => "6", _ => "" };
        try
        {
            switch (type)
            {
                case "2" when s.Length == 6 && int.Parse(s[4..]) is >= 1 and <= 12 and var m:
                {
                    var st = new DateTime(y, m, 1); return new(s, PeriodKind.Month, st, st.AddMonths(1).AddDays(-1));
                }
                case "3" when s.Length == 5 && int.Parse(s[4..]) is >= 1 and <= 4 and var q:
                {
                    var st = new DateTime(y, (q - 1) * 3 + 1, 1); return new(s, PeriodKind.Quarter, st, st.AddMonths(3).AddDays(-1));
                }
                case "4" when s.Length == 4: return new(s, PeriodKind.Year, new DateTime(y, 1, 1), new DateTime(y, 12, 31));
                case "5" when s.Length == 8 && DateTime.TryParseExact(s, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d):
                    return new(s, PeriodKind.Day, d, d);
                case "6" when s.Length >= 7 && int.Parse(s[4..]) is >= 1 and var w && w <= ISOWeek.GetWeeksInYear(y):
                {
                    var st = ISOWeek.ToDateTime(y, w, DayOfWeek.Monday); return new(s, PeriodKind.Week, st, st.AddDays(6));
                }
                case "8":
                {
                    var half = s[4..];
                    var first = half is "1" or "06";
                    return half is "1" or "2" or "06" or "12"
                        ? new(s, PeriodKind.HalfYear, new DateTime(y, first ? 1 : 7, 1), first ? new DateTime(y, 6, 30) : new DateTime(y, 12, 31)) : null;
                }
            }
        }
        catch (FormatException) { }
        catch (ArgumentOutOfRangeException) { } // vd. tuần 53 của năm chỉ có 52 tuần ISO
        return null;
    }

    /// <summary>true khi Start/End lấy từ "Ngày bắt đầu/Ngày kết thúc" của báo cáo trên IOC; false khi tự tính từ mã kỳ.</summary>
    public bool FromReportDates { get; init; }

    /// <summary>
    /// Kỳ của báo cáo: ưu tiên "Ngày bắt đầu" / "Ngày kết thúc" do IOC cấu hình (INPUT_FR/INPUT_TO) —
    /// KHÔNG dùng "Ngày mở" / "Ngày đóng" (START_DATE/END_DATE, là khung thời gian nhập liệu).
    /// Chỉ khi IOC không trả hai ngày này mới tự tính từ mã kỳ.
    /// </summary>
    public static PeriodInfo? FromReport(VSR.Models.ReportItem r)
    {
        var computed = TryParse(r.TimeId, ReportMetadata.ResolveSubmitType(r.PeriodTypeName, r.TimeName));
        if (ParseDate(r.PeriodStartDate) is { } st && ParseDate(r.PeriodEndDate) is { } en && st <= en)
            return new PeriodInfo(computed?.Code ?? r.TimeId ?? "", computed?.Kind ?? PeriodKind.Range, st, en) { FromReportDates = true };
        return computed;
    }

    /// <summary>"{period_end}-5", "{period_start}+2", "{period_end}" → ngày cụ thể; null nếu viết sai.</summary>
    public DateTime? Offset(string? expression)
    {
        var m = System.Text.RegularExpressions.Regex.Match((expression ?? "").Trim(), @"^\{period_(start|end)(?:\}\s*(?:([+-])\s*(\d{1,3}))?|\s*([+-])\s*(\d{1,3})\})$",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (!m.Success) return null;
        var day = m.Groups[1].Value.Equals("end", StringComparison.OrdinalIgnoreCase) ? End : Start;
        var digits = m.Groups[3].Value + m.Groups[5].Value;
        var n = digits.Length > 0 ? int.Parse(digits, CultureInfo.InvariantCulture) : 0;
        return day.Date.AddDays(m.Groups[2].Value + m.Groups[4].Value == "-" ? -n : n);
    }

    private static DateTime? ParseDate(string? s)
    {
        s = (s ?? "").Trim();
        if (s.Length > 10) s = s[..10];
        return DateTime.TryParseExact(s, "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;
    }

    public static PeriodInfo CurrentMonth(DateTime now) =>
        TryParse(now.ToString("yyyyMM"), "2")!;
}
