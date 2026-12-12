using System;
using System.Collections.Generic;
using System.Globalization;

namespace VSR.Services;

/// <summary>Kiểu kỳ dùng khi giao/thu hồi hàng loạt (theo SUBMIT_TYPE của biểu mẫu trên IOC).</summary>
public enum AssignmentPeriodKind { Day, Week, Month, TwoMonths, Quarter, HalfYear, NineMonths, Year }

/// <summary>Một kỳ báo cáo gửi lên FNC001_P15H (các trường giống hệt web IOC).</summary>
public sealed record AssignmentPeriod(string Label, string TimeId, string TimeName,
    string TimeFr, string TimeTo, string InputFr, string InputTo);

/// <summary>Cấu hình kỳ OR_PERIOD (FNC001_S18): ngày/tháng/năm bắt đầu tính kỳ dữ liệu.</summary>
public sealed record AssignmentPeriodConfig(int StartDay, int StartMonth, int StartYear);

/// <summary>Khoảng kỳ người dùng chọn: từ (năm, số kỳ) đến (năm, số kỳ); kỳ ngày dùng FromDate/ToDate.</summary>
public sealed record AssignmentPeriodRange(int FromYear, int FromIndex, int ToYear, int ToIndex,
    DateTime FromDate = default, DateTime ToDate = default);

public static class ReportAssignmentPeriods
{
    public const int MaxPeriods = 400;

    /// <summary>SUBMIT_TYPE của biểu mẫu → kiểu kỳ. Đột xuất (1) và loại lạ trả về null.</summary>
    public static AssignmentPeriodKind? FromSubmitType(string? submitType) => submitType?.Trim() switch
    {
        "5" => AssignmentPeriodKind.Day,
        "6" => AssignmentPeriodKind.Week,
        "2" => AssignmentPeriodKind.Month,
        "7" => AssignmentPeriodKind.TwoMonths,
        "3" => AssignmentPeriodKind.Quarter,
        "8" => AssignmentPeriodKind.HalfYear,
        "9" => AssignmentPeriodKind.NineMonths,
        "4" or "10" => AssignmentPeriodKind.Year,
        _ => null
    };

    public static string KindName(AssignmentPeriodKind kind) => kind switch
    {
        AssignmentPeriodKind.Day => "Báo cáo ngày",
        AssignmentPeriodKind.Week => "Báo cáo tuần",
        AssignmentPeriodKind.Month => "Báo cáo tháng",
        AssignmentPeriodKind.TwoMonths => "Báo cáo 2 tháng",
        AssignmentPeriodKind.Quarter => "Báo cáo quý",
        AssignmentPeriodKind.HalfYear => "Báo cáo 6 tháng",
        AssignmentPeriodKind.NineMonths => "Báo cáo 9 tháng",
        _ => "Báo cáo năm"
    };

    /// <summary>Mã kỳ OR_PERIOD mặc định (giống VSR Tool, tenant Hà Tĩnh).</summary>
    public static string DefaultPeriodId(AssignmentPeriodKind kind) => kind switch
    {
        AssignmentPeriodKind.Day => "713",
        AssignmentPeriodKind.Week => "707",
        AssignmentPeriodKind.Month => "282",
        AssignmentPeriodKind.TwoMonths => "711",
        AssignmentPeriodKind.Quarter => "1079",
        AssignmentPeriodKind.HalfYear => "712",
        AssignmentPeriodKind.NineMonths => "710",
        _ => "284"
    };

    /// <summary>Số kỳ tối đa trong một năm ("số kỳ" trong khoảng chọn).</summary>
    public static int MaxIndex(AssignmentPeriodKind kind, int year) => kind switch
    {
        AssignmentPeriodKind.Week => ISOWeek.GetWeeksInYear(year),
        AssignmentPeriodKind.Month or AssignmentPeriodKind.TwoMonths => 12,
        AssignmentPeriodKind.Quarter => 4,
        AssignmentPeriodKind.HalfYear => 2,
        _ => 1
    };

    public static string IndexName(AssignmentPeriodKind kind) => kind switch
    {
        AssignmentPeriodKind.Week => "Tuần",
        AssignmentPeriodKind.Month or AssignmentPeriodKind.TwoMonths => "Tháng",
        AssignmentPeriodKind.Quarter => "Quý",
        AssignmentPeriodKind.HalfYear => "Nửa năm (1 = đầu năm, 2 = cuối năm)",
        _ => ""
    };

    /// <summary>Cấu hình dự phòng khi không đọc được FNC001_S18: kỳ hiện tại, bắt đầu từ ngày 1.</summary>
    public static AssignmentPeriodConfig FallbackConfig(AssignmentPeriodKind kind) =>
        kind is AssignmentPeriodKind.Week or AssignmentPeriodKind.Month
            ? new AssignmentPeriodConfig(1, 0, 1)
            : new AssignmentPeriodConfig(1, 1, 1);

    /// <summary>Sinh danh sách kỳ. Trả về thông báo lỗi nếu khoảng chọn không hợp lệ.</summary>
    public static (List<AssignmentPeriod> Periods, string Error) Generate(AssignmentPeriodKind kind,
        AssignmentPeriodRange range, AssignmentPeriodConfig? config = null)
    {
        var cfg = config ?? FallbackConfig(kind);
        var result = new List<AssignmentPeriod>();
        if (kind == AssignmentPeriodKind.Day)
        {
            if (range.FromDate == default || range.ToDate == default) return (result, "Chưa chọn ngày bắt đầu/kết thúc.");
            if (range.ToDate.Date < range.FromDate.Date) return (result, "Ngày kết thúc phải sau hoặc bằng ngày bắt đầu.");
            if ((range.ToDate.Date - range.FromDate.Date).TotalDays >= MaxPeriods)
                return (result, $"Tối đa {MaxPeriods} kỳ mỗi lần.");
            for (var d = range.FromDate.Date; d <= range.ToDate.Date; d = d.AddDays(1))
            {
                var s = Fmt(d);
                result.Add(new AssignmentPeriod($"Ngày {s}", d.ToString("yyyyMMdd", CultureInfo.InvariantCulture), s, s, s, s, s));
            }
            return (result, "");
        }

        if (range.FromYear is < 2000 or > 2100 || range.ToYear is < 2000 or > 2100) return (result, "Năm không hợp lệ.");
        var fromIndex = MaxIndex(kind, range.FromYear) == 1 ? 1 : range.FromIndex;
        var toIndex = MaxIndex(kind, range.ToYear) == 1 ? 1 : range.ToIndex;
        if (fromIndex < 1 || fromIndex > MaxIndex(kind, range.FromYear) || toIndex < 1 || toIndex > MaxIndex(kind, range.ToYear))
            return (result, $"{IndexName(kind)} không hợp lệ.");
        if (range.ToYear < range.FromYear || (range.ToYear == range.FromYear && toIndex < fromIndex))
            return (result, "Kỳ kết thúc phải sau hoặc bằng kỳ bắt đầu.");

        for (var y = range.FromYear; y <= range.ToYear; y++)
        {
            var first = y == range.FromYear ? fromIndex : 1;
            var last = y == range.ToYear ? toIndex : MaxIndex(kind, y);
            for (var i = first; i <= last; i++)
            {
                if (result.Count >= MaxPeriods) return (new List<AssignmentPeriod>(), $"Tối đa {MaxPeriods} kỳ mỗi lần.");
                result.Add(Build(kind, y, i, cfg));
            }
        }
        return (result, "");
    }

    internal static AssignmentPeriod Build(AssignmentPeriodKind kind, int y, int i, AssignmentPeriodConfig cfg)
    {
        switch (kind)
        {
            case AssignmentPeriodKind.Week:
            {
                // Web IOC: moment(YYYYWW).startOf('week') với locale mặc định 'en' → Chủ nhật trước thứ Hai ISO.
                var sunday = ISOWeek.ToDateTime(y, i, DayOfWeek.Monday).AddDays(-1);
                var offset = cfg.StartMonth == 1 ? -(7 - cfg.StartDay) : cfg.StartDay;
                return new AssignmentPeriod($"Tuần {i:D2}/{y}", $"{y}{i:D3}",
                    $"\n                    Tuần {i:D2} năm {y}\n                 ",
                    Fmt(sunday), Fmt(sunday.AddDays(6)), Fmt(sunday.AddDays(offset)), Fmt(sunday.AddDays(offset + 6)));
            }
            case AssignmentPeriodKind.Quarter:
            {
                var (fr, to) = QuarterOrHalfInput(y, i * 3 - 3, i * 3, cfg);
                var start = new DateTime(y, i * 3 - 2, 1);
                return new AssignmentPeriod($"Quý {i}/{y}", $"{y}{i}", $"Quý {i}/{y}",
                    Fmt(start), Fmt(start.AddMonths(3).AddDays(-1)), fr, to);
            }
            case AssignmentPeriodKind.HalfYear:
            {
                var (fr, to) = QuarterOrHalfInput(y, i == 1 ? 0 : 6, i == 1 ? 6 : 12, cfg);
                var month = i == 1 ? 6 : 12;
                var name = i == 1 ? $"6 tháng đầu năm {y}" : $"6 tháng cuối năm {y}";
                return new AssignmentPeriod(name, $"{y}{month:D2}", name,
                    Fmt(new DateTime(y, month, 1)), Fmt(LastDay(y, month)), fr, to);
            }
            case AssignmentPeriodKind.Month:
            {
                int frM = i, frY = y, toM = i, toY = y;
                if (cfg.StartMonth == 1) { frM = i == 1 ? 12 : i - 1; frY = i == 1 ? y - 1 : y; }
                else { toM = i == 12 ? 1 : i + 1; toY = i == 12 ? y + 1 : y; }
                var (fr, to) = DayInput(cfg.StartDay, frM, frY, toM, toY);
                return new AssignmentPeriod($"Tháng {i:D2}/{y}", $"{y}{i:D2}", $"Tháng {i:D2}/{y}",
                    Fmt(new DateTime(y, i, 1)), Fmt(LastDay(y, i)), fr, to);
            }
            case AssignmentPeriodKind.TwoMonths:
            {
                var frY = cfg.StartYear == 1 ? y : y - 1;
                var month = Math.Clamp(cfg.StartMonth, 1, 12);
                var (toM, toY) = month > 10 ? (month - 10, frY + 1) : (month + 2, frY);
                var (fr, to) = DayInput(cfg.StartDay, month, frY, toM, toY);
                return new AssignmentPeriod($"2 tháng ({i:D2}/{y})", $"{y}{i:D2}", $"2 Tháng ({i:D2}/{y})",
                    Fmt(new DateTime(y, i, 1)), Fmt(LastDay(y, i)), fr, to);
            }
            case AssignmentPeriodKind.NineMonths:
            {
                var frY = cfg.StartYear == 1 ? y : y - cfg.StartYear + 1;
                var month = Math.Clamp(cfg.StartMonth, 1, 12);
                var (toM, toY) = month > 4 ? (month - 3, frY + 1) : month == 4 ? (1, frY + 1) : (month + 9, frY);
                var (fr, to) = DayInput(cfg.StartDay, month, frY, toM, toY);
                return new AssignmentPeriod($"9 tháng năm {y}", $"{y}0009", $"9 tháng năm {y}",
                    $"01/01/{y}", $"30/09/{y}", fr, to);
            }
            case AssignmentPeriodKind.Year:
            {
                var frY = cfg.StartYear is >= 2 and <= 6 ? y - (cfg.StartYear - 1) : y;
                var month = Math.Clamp(cfg.StartMonth, 1, 12);
                var (fr, to) = DayInput(cfg.StartDay, month, frY, month, frY + 1);
                return new AssignmentPeriod($"Năm {y}", $"{y}", $"Năm {y}", $"01/01/{y}", $"31/12/{y}", fr, to);
            }
            default:
                throw new ArgumentOutOfRangeException(nameof(kind));
        }
    }

    // FNC001.convertTimeToDate (kỳ tháng/2 tháng/9 tháng/năm): ngày đầu kỳ dữ liệu là START_DAY/frMonth/frYear,
    // ngày cuối là (START_DAY/toMonth/toYear) - 1 ngày; ngày cuối tháng xử lý riêng như web.
    private static (string Fr, string To) DayInput(int startDay, int frM, int frY, int toM, int toY)
    {
        var endOfMonth = startDay == 31 || (startDay == 30 && frM is 2 or 4 or 6 or 9 or 11)
            || ((startDay == 29 || (!DateTime.IsLeapYear(frY) && startDay == 28)) && frM == 2);
        if (endOfMonth)
            return (Fmt(LastDay(frY, frM)), Fmt(LastDay(toY, toM).AddDays(-1)));
        // new Date("M/D/YYYY") của JS tràn ngày sang tháng sau (vd 30/02 → 02/03).
        var next = new DateTime(toY, toM, 1).AddDays(Math.Max(startDay, 1) - 1);
        return ($"{startDay}/{frM}/{frY}", Fmt(next.AddDays(-1)));
    }

    // FNC001.convertTimeToDateType38: quý và 6 tháng tính từ START_DAY/START_MONTH cộng số tháng.
    private static (string Fr, string To) QuarterOrHalfInput(int y, int addFrom, int addTo, AssignmentPeriodConfig cfg)
    {
        var year = cfg.StartYear == 1 ? y : y - 1;
        var month = Math.Clamp(cfg.StartMonth, 1, 12);
        var baseDate = new DateTime(year, month, Math.Clamp(cfg.StartDay, 1, DateTime.DaysInMonth(year, month)));
        return (Fmt(baseDate.AddMonths(addFrom)), Fmt(baseDate.AddMonths(addTo).AddDays(-1)));
    }

    private static DateTime LastDay(int y, int m) => new(y, m, DateTime.DaysInMonth(y, m));
    private static string Fmt(DateTime d) => d.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
}
