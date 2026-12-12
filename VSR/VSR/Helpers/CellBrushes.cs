using System.Collections.Generic;
using Avalonia.Media;

namespace VSR.Helpers;

/// <summary>
/// Bút vẽ màu dùng chung cho ô lưới. Ô được dựng lại liên tục khi cuộn, nên không tạo mới và phân tích màu mỗi lần.
/// Chỉ dùng trên luồng giao diện; không sửa thuộc tính của bút vẽ nhận được.
/// </summary>
internal static class CellBrushes
{
    private static readonly Dictionary<string, SolidColorBrush> Cache = new();

    public static SolidColorBrush Get(string hex)
    {
        if (!Cache.TryGetValue(hex, out var brush))
            Cache[hex] = brush = new SolidColorBrush(Color.Parse(hex));
        return brush;
    }
}
