using Avalonia.Controls;
using Avalonia.Interactivity;
using VSR.Services;

namespace VSR.Views;

public partial class ChangePasswordDialog : Window
{
    private readonly PasswordChangeChallenge _challenge;
    private readonly AuthService _authService = new();

    public bool IsConfirmed { get; private set; }
    public string NewPassword { get; private set; } = string.Empty;

    public ChangePasswordDialog() : this(new PasswordChangeChallenge()) { }

    public ChangePasswordDialog(PasswordChangeChallenge challenge)
    {
        InitializeComponent();
        _challenge = challenge;
        AccountInfoText.Text = $"Hệ thống IOC yêu cầu đổi mật khẩu cho tài khoản \"{challenge.Username}\" trước khi tiếp tục.";
    }

    private void OnToggleNewPassClick(object? sender, RoutedEventArgs e)
    {
        NewPasswordBox.PasswordChar = NewPasswordBox.PasswordChar == '●' ? '\0' : '●';
    }

    private void OnToggleConfirmPassClick(object? sender, RoutedEventArgs e)
    {
        ConfirmPasswordBox.PasswordChar = ConfirmPasswordBox.PasswordChar == '●' ? '\0' : '●';
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e)
    {
        IsConfirmed = false;
        Close();
    }

    private async void OnSubmitClick(object? sender, RoutedEventArgs e)
    {
        var newPass = NewPasswordBox.Text ?? string.Empty;
        var confirmPass = ConfirmPasswordBox.Text ?? string.Empty;

        ErrorText.IsVisible = false;
        SubmitButton.IsEnabled = false;
        CancelButton.IsEnabled = false;
        SubmitButton.Content = "Đang xử lý...";

        try
        {
            var (success, error) = await _authService.ChangePasswordAsync(_challenge, newPass, confirmPass);
            if (success)
            {
                NewPassword = newPass;
                IsConfirmed = true;
                Close();
            }
            else
            {
                ErrorText.Text = error;
                ErrorText.IsVisible = true;
            }
        }
        finally
        {
            SubmitButton.IsEnabled = true;
            CancelButton.IsEnabled = true;
            SubmitButton.Content = "Đổi mật khẩu";
        }
    }
}

