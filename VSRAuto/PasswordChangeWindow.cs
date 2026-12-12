using Avalonia.Controls;
using Avalonia.Layout;
using VSR.Services;

namespace VSRAuto;

/// <summary>Hộp thoại đổi mật khẩu khi IOC yêu cầu (tương tự VSR). Mật khẩu hiển thị rõ.</summary>
public sealed class PasswordChangeWindow : Window
{
    public string? NewPassword { get; private set; }

    public PasswordChangeWindow(PasswordChangeChallenge challenge)
    {
        Title = "Đổi mật khẩu IOC"; Width = 520; Height = 330; WindowStartupLocation = WindowStartupLocation.CenterOwner; CanResize = false;
        var info = new TextBlock { Text = $"Hệ thống IOC yêu cầu đổi mật khẩu cho tài khoản \"{challenge.Username}\" trước khi tiếp tục.", TextWrapping = Avalonia.Media.TextWrapping.Wrap };
        var pass = new TextBox { PlaceholderText = "Mật khẩu mới" };
        var confirm = new TextBox { PlaceholderText = "Nhập lại mật khẩu mới" };
        var error = new TextBlock { Foreground = Avalonia.Media.Brushes.Firebrick, IsVisible = false, TextWrapping = Avalonia.Media.TextWrapping.Wrap };
        var ok = new Button { Content = "Đổi mật khẩu", IsDefault = true };
        var cancel = new Button { Content = "Hủy", IsCancel = true };
        var auth = new AuthService();
        ok.Click += async (_, _) =>
        {
            error.IsVisible = false; ok.IsEnabled = false; cancel.IsEnabled = false;
            try
            {
                var (success, err) = await auth.ChangePasswordAsync(challenge, pass.Text ?? "", confirm.Text ?? "");
                if (success) { NewPassword = pass.Text; Close(); }
                else { error.Text = err; error.IsVisible = true; }
            }
            catch (Exception ex) { error.Text = ex.Message; error.IsVisible = true; }
            finally { ok.IsEnabled = true; cancel.IsEnabled = true; }
        };
        cancel.Click += (_, _) => Close();
        Content = new StackPanel
        {
            Margin = new Avalonia.Thickness(20), Spacing = 10,
            Children = { info, pass, confirm, error, new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel, ok } } }
        };
    }
}
