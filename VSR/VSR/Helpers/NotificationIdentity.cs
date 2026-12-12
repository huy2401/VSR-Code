using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using VSR.Models;

namespace VSR.Helpers;

internal static class NotificationIdentity
{
    private static string Normalize(string? text) => Regex.Replace(text?.Trim() ?? "", @"\s+", " ").ToUpperInvariant();

    private static DateTime SentAt(NotificationItem item)
    {
        foreach (var value in new[] { $"{item.SndDt} {item.SndHour}", item.SndDtCp, item.SndDt })
            if (DateTime.TryParse(value, CultureInfo.GetCultureInfo("vi-VN"), DateTimeStyles.AllowWhiteSpaces, out var date)) return date;
        return DateTime.MinValue;
    }

    /// <summary>
    /// Khóa của một sự kiện lặp lại: cùng báo cáo, cùng kỳ, cùng hành động và cùng đơn vị gửi. Giao rồi thu hồi
    /// để sửa và giao lại tạo thêm thông báo "đã giao" mới cho đúng sự kiện này. Hành động khác nhau
    /// (đã trình, đã duyệt...) hoặc đơn vị gửi khác nhau luôn được giữ riêng. Thiếu tên, kỳ hoặc hành động thì không gộp.
    /// </summary>
    private static string? RepeatKey(NotificationItem item)
    {
        var name = Normalize(item.ObjName);
        var period = Normalize(item.TimeName);
        var action = Normalize(item.ActionName);
        if (name.Length == 0 || period.Length == 0 || action.Length == 0) return null;
        return string.Join("|", name, period, action, Normalize(item.OrgName));
    }

    private static long MsgIdNumber(NotificationItem item) =>
        long.TryParse(item.MsgIdString, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id) ? id : long.MinValue;

    /// <summary>Thông báo chưa đọc đã bị thông báo mới hơn cùng sự kiện thay thế (mới nhất theo giờ gửi, hòa thì MSG_ID lớn hơn).</summary>
    public static HashSet<string> OlderUnreadIds(IEnumerable<NotificationItem> items)
    {
        var older = new HashSet<string>(StringComparer.Ordinal);
        var groups = items.Where(n => n.IsUnread && !string.IsNullOrWhiteSpace(n.MsgIdString))
            .GroupBy(n => RepeatKey(n))
            .Where(g => g.Key != null);
        foreach (var group in groups)
        {
            foreach (var superseded in group.DistinctBy(n => n.MsgIdString)
                         .OrderByDescending(SentAt).ThenByDescending(MsgIdNumber).Skip(1))
                older.Add(superseded.MsgIdString);
        }
        return older;
    }

    public static List<NotificationItem> LatestUnread(IEnumerable<NotificationItem> items)
    {
        var unread = items.Where(n => n.IsUnread).DistinctBy(n => n.MsgIdString).ToList();
        var older = OlderUnreadIds(unread);
        return older.Count == 0 ? unread : unread.Where(n => !older.Contains(n.MsgIdString)).ToList();
    }
}
