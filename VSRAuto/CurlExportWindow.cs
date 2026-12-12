using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace VSRAuto;

/// <summary>Hiện các lệnh cURL đã xuất, mỗi lệnh có nút sao chép riêng.</summary>
public sealed class CurlExportWindow : Window
{
    public CurlExportWindow(IReadOnlyList<(string Title, string Command)> bash, IReadOnlyList<(string Title, string Command)> powerShell)
    {
        Title = "Xuất cURL"; Width = 800; SizeToContent = SizeToContent.Height; MaxHeight = 760;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var panel = new StackPanel { Margin = new Thickness(16), Spacing = 10 };
        panel.Children.Add(new TextBlock
        {
            Text = "Không kèm tài khoản, mật khẩu hay token: người nhận tự điền vào các chữ TEN_DANG_NHAP, MAT_KHAU, TOKEN, DIEN_VAO_DAY. Biến ngày đã đổi thành ngày của tháng hiện tại.",
            TextWrapping = TextWrapping.Wrap, Foreground = Brushes.Gray, FontSize = 12
        });
        var kind = new ComboBox { ItemsSource = new[] { "Postman, Git Bash, nút Import cURL", "PowerShell (Windows)" }, SelectedIndex = 0, Width = 320 };
        panel.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { new TextBlock { Text = "Dùng cho", VerticalAlignment = VerticalAlignment.Center }, kind } });
        var list = new StackPanel { Spacing = 10 };
        panel.Children.Add(list);
        kind.SelectionChanged += (_, _) => Show(list, kind.SelectedIndex == 1 ? powerShell : bash);
        Show(list, bash);
        Content = new ScrollViewer { Content = panel };
    }

    private static void Show(StackPanel panel, IReadOnlyList<(string Title, string Command)> steps)
    {
        panel.Children.Clear();
        for (var i = 0; i < steps.Count; i++)
        {
            var command = steps[i].Command;
            var copy = new Button { Content = "Sao chép" };
            copy.Click += async (_, _) =>
            {
                try { await TextCopy.ClipboardService.SetTextAsync(command); copy.Content = "Đã chép"; }
                catch (Exception) { copy.Content = "Không chép được"; }
            };
            var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            head.Children.Add(new TextBlock { Text = steps.Count > 1 ? $"Bước {i + 1}. {steps[i].Title}" : steps[i].Title, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            Grid.SetColumn(copy, 1); head.Children.Add(copy);
            panel.Children.Add(head);
            panel.Children.Add(new TextBox { Text = command, IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, FontFamily = new FontFamily("Consolas,Courier New"), MaxHeight = 260 });
        }
    }
}
