using System;
using System.Globalization;

namespace VSR.Helpers;

internal static class ReportScheduleInput
{
    internal static bool TryParse(string? text, bool endOfDay, out DateTime value)
    {
        var input = text?.Trim() ?? "";
        if (DateTime.TryParseExact(input, new[] { "dd/MM/yyyy HH:mm:ss", "dd/MM/yyyy HH:mm", "yyyy-MM-dd HH:mm:ss", "yyyy/MM/dd/HH/mm/ss", "dd/MM/yyyy/HH/mm/ss" },
            CultureInfo.InvariantCulture, DateTimeStyles.None, out value)) return true;
        if (!DateTime.TryParseExact(input, new[] { "dd/MM/yyyy", "yyyy-MM-dd", "yyyy/MM/dd" },
            CultureInfo.InvariantCulture, DateTimeStyles.None, out value)) return false;
        if (endOfDay) value = value.Date.AddHours(23).AddMinutes(59).AddSeconds(59);
        return true;
    }

    internal static string Validate(DateTime openAt, DateTime closeAt, DateTime now) => closeAt <= openAt
        ? "Thời gian kết thúc phải sau thời gian mở báo cáo."
        : "";
}
