using System;
using System.Threading.Tasks;
using VSRtool.Models;
using VSRtool.Services;

namespace VSRtool.ViewModels;

public class LoginViewModel : ViewModelBase
{
    private readonly AuthService _authService;
    private string _username = string.Empty;
    private string _password = string.Empty;
    private string _apiUrl = "https://baocao.hatinh.gov.vn/ioc/RestService";
    private bool _rememberMe = true;
    private bool _autoLogin = false;
    private bool _isLoading = false;
    private string _statusMessage = string.Empty;
    private bool _hasError = false;

    public LoginViewModel(AuthService authService)
    {
        _authService = authService;
        LoadSavedState();
    }

    public string Username
    {
        get => _username;
        set => SetProperty(ref _username, value);
    }

    public string Password
    {
        get => _password;
        set => SetProperty(ref _password, value);
    }

    public string ApiUrl
    {
        get => _apiUrl;
        set => SetProperty(ref _apiUrl, value);
    }

    public bool RememberMe
    {
        get => _rememberMe;
        set => SetProperty(ref _rememberMe, value);
    }

    public bool AutoLogin
    {
        get => _autoLogin;
        set => SetProperty(ref _autoLogin, value);
    }

    public bool IsLoading
    {
        get => _isLoading;
        set => SetProperty(ref _isLoading, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    public bool HasError
    {
        get => _hasError;
        set => SetProperty(ref _hasError, value);
    }

    private void LoadSavedState()
    {
        var saved = _authService.LoadSavedCredential();
        if (saved != null)
        {
            _username = saved.Username;
            _password = saved.Password;
            _rememberMe = saved.RememberMe;
            _autoLogin = saved.AutoLogin;
            if (!string.IsNullOrWhiteSpace(saved.ApiUrl))
                _apiUrl = saved.ApiUrl;
        }
    }

    public async Task<AuthSession?> PerformLoginAsync()
    {
        if (string.IsNullOrWhiteSpace(Username))
        {
            StatusMessage = "Vui lòng nhập tên tài khoản";
            HasError = true;
            return null;
        }

        if (string.IsNullOrWhiteSpace(Password))
        {
            StatusMessage = "Vui lòng nhập mật khẩu";
            HasError = true;
            return null;
        }

        IsLoading = true;
        StatusMessage = "Đang kết nối và xác thực máy chủ...";
        HasError = false;

        try
        {
            var (session, error) = await _authService.LoginAsync(Username, Password, ApiUrl);
            if (session != null && session.IsAuthenticated)
            {
                StatusMessage = "Đăng nhập thành công!";
                HasError = false;

                if (RememberMe)
                {
                    _authService.SaveCredential(new AccountCredential
                    {
                        Username = Username,
                        Password = Password,
                        RememberMe = RememberMe,
                        AutoLogin = AutoLogin,
                        ApiUrl = ApiUrl
                    });
                }
                else
                {
                    _authService.ClearSavedCredential();
                }

                return session;
            }
            else
            {
                StatusMessage = error;
                HasError = true;
                return null;
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"Lỗi: {ex.Message}";
            HasError = true;
            return null;
        }
        finally
        {
            IsLoading = false;
        }
    }
}
