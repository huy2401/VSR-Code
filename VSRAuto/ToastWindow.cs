using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using VSRAuto.Tasks;

namespace VSRAuto;

/// <summary>Thông báo nhỏ ở góc dưới bên phải màn hình khi bản chạy ngầm chạy xong; tự tắt, bấm vào để tắt ngay, không cướp bàn phím.</summary>
public sealed class ToastWindow : Window
{
    private const int MaxLines = 4;

    public ToastWindow(BackgroundRun.Report report)
    {
        var accent = new SolidColorBrush(Color.Parse(report.Ok ? "#1E8E4E" : "#C62828"));
        Width = 360; SizeToContent = SizeToContent.Height; CanResize = false;
        WindowDecorations = WindowDecorations.None; Topmost = true; ShowInTaskbar = false; ShowActivated = false;
        WindowStartupLocation = WindowStartupLocation.Manual;
        var lines = new StackPanel { Spacing = 6, Margin = new Thickness(14, 12) };
        lines.Children.Add(new TextBlock { Text = report.Title, FontSize = 15, FontWeight = FontWeight.SemiBold, Foreground = accent });
        foreach (var (name, ok, summary) in report.Tasks.OrderBy(t => t.Ok).Take(MaxLines))
        {
            lines.Children.Add(new TextBlock { Text = (ok ? "✓ " : "✕ ") + name, FontWeight = FontWeight.SemiBold, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis });
            lines.Children.Add(new TextBlock { Text = summary, FontSize = 12, Foreground = Brushes.DimGray, TextWrapping = TextWrapping.Wrap, MaxLines = 3, TextTrimming = TextTrimming.CharacterEllipsis });
        }
        if (report.Tasks.Count > MaxLines) lines.Children.Add(new TextBlock { Text = $"… và {report.Tasks.Count - MaxLines} tác vụ khác", FontSize = 12, Foreground = Brushes.DimGray });
        var bar = new Border { Width = 5, Background = accent };
        DockPanel.SetDock(bar, Dock.Left);
        Content = new Border { BorderBrush = Brushes.LightGray, BorderThickness = new Thickness(1), Background = Brushes.White, Child = new DockPanel { Children = { bar, lines } } };

        // Có lỗi thì để lâu hơn cho kịp đọc.
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(report.Ok ? 6 : 15) };
        timer.Tick += (_, _) => { timer.Stop(); Close(); };
        PointerPressed += (_, _) => Close();
        Opened += (_, _) => { PlaceInCorner(); timer.Start(); };
        SizeChanged += (_, _) => PlaceInCorner();
    }

    private void PlaceInCorner()
    {
        if (Screens.Primary is not { } screen) return;
        var area = screen.WorkingArea;
        Position = new PixelPoint(area.Right - (int)((Bounds.Width + 14) * screen.Scaling), area.Bottom - (int)((Bounds.Height + 14) * screen.Scaling));
    }
}
