using System;
using System.Threading.Tasks;
using VSRtool.Models;
using VSRtool.Services;

namespace VSRtool.ViewModels;

public class MainViewModel : ViewModelBase
{
    private readonly AuthService _authService;
    private readonly ApiService _apiService;

    private bool _isLoggedIn = false;
    private bool _isReloading = false;
    private AuthSession? _session;
    private int _selectedTabIndex = 0;

    public LoginViewModel LoginVM { get; }
    public AssignReportViewModel AssignVM { get; }
    public RevokeReportViewModel RevokeVM { get; }
    public CatalogManagerViewModel CatalogVM { get; }
    public SaveDataToDbViewModel SaveDbVM { get; }
    public WriteDataFromDbViewModel WriteDbVM { get; }
    public DeleteNotificationViewModel DeleteNotifVM { get; }

    public MainViewModel()
    {
        _authService = new AuthService();
        _apiService = new ApiService();

        LoginVM = new LoginViewModel(_authService);
        AssignVM = new AssignReportViewModel(_apiService);
        RevokeVM = new RevokeReportViewModel(_apiService);
        CatalogVM = new CatalogManagerViewModel(_apiService);
        SaveDbVM = new SaveDataToDbViewModel(_apiService);
        WriteDbVM = new WriteDataFromDbViewModel(_apiService, _authService);
        DeleteNotifVM = new DeleteNotificationViewModel(_apiService, _authService);

        // Check for auto-login on startup
        _ = CheckAutoLoginAsync();
    }

    public bool IsLoggedIn
    {
        get => _isLoggedIn;
        set => SetProperty(ref _isLoggedIn, value);
    }

    public bool IsReloading
    {
        get => _isReloading;
        set => SetProperty(ref _isReloading, value);
    }

    public AuthSession? Session
    {
        get => _session;
        set
        {
            if (SetProperty(ref _session, value))
            {
                OnPropertyChanged(nameof(UserDisplayInfo));
                OnPropertyChanged(nameof(SessionDetails));
            }
        }
    }

    public int SelectedTabIndex
    {
        get => _selectedTabIndex;
        set => SetProperty(ref _selectedTabIndex, value);
    }

    public string UserDisplayInfo => _session != null
        ? $"{_session.Username} (Org ID: {_session.OrgId})"
        : "Chưa đăng nhập";

    public string SessionDetails => _session != null
        ? $"Tenant: {_session.TenantId} • User ID: {_session.UserId} • UUID: {_session.Uuid[..Math.Min(8, _session.Uuid.Length)]}..."
        : string.Empty;

    public async Task CheckAutoLoginAsync()
    {
        var saved = _authService.LoadSavedCredential();
        if (saved != null && saved.AutoLogin && !string.IsNullOrWhiteSpace(saved.Username) && !string.IsNullOrWhiteSpace(saved.Password))
        {
            LoginVM.Username = saved.Username;
            LoginVM.Password = saved.Password;
            LoginVM.RememberMe = saved.RememberMe;
            LoginVM.AutoLogin = saved.AutoLogin;

            await ExecuteLoginAsync();
        }
    }

    public async Task ExecuteLoginAsync()
    {
        var session = await LoginVM.PerformLoginAsync();
        if (session != null)
        {
            Session = session;
            IsLoggedIn = true;

            _ = InitializeAllTabsAsync(session);
        }
    }

    private async Task InitializeAllTabsAsync(AuthSession session)
    {
        try
        {
            AssignVM.IsLoadingData = true;
            RevokeVM.IsLoadingData = true;
            AssignVM.WriteLog("Đang tải danh sách biểu mẫu và đơn vị dùng chung từ hệ thống...");

            // Fetch once from IOC API
            var reports = await _apiService.FetchReportsAsync(session);
            var orgs = await _apiService.FetchOrganizationsAsync(session);

            // Populate all tabs with the same fetched data
            AssignVM.SetSharedData(session, reports, orgs);
            RevokeVM.SetSharedData(session, reports, orgs);
            SaveDbVM.SetSharedData(session, reports, orgs);
            WriteDbVM.SetSharedData(session, reports, orgs);
            DeleteNotifVM.SetSharedData(session, reports, orgs);

            _ = CatalogVM.InitializeAsync(session);
        }
        catch (Exception ex)
        {
            AssignVM.WriteLog($"❌ Lỗi khởi tạo: {ex.Message}");
            _ = AssignVM.InitializeAsync(session);
            _ = RevokeVM.InitializeAsync(session);
            _ = CatalogVM.InitializeAsync(session);
            _ = SaveDbVM.InitializeAsync(session);
        }
        finally
        {
            AssignVM.IsLoadingData = false;
            RevokeVM.IsLoadingData = false;
        }
    }

    public async Task ReloadAllAsync()
    {
        if (_session == null || _isReloading) return;

        IsReloading = true;
        try
        {
            AssignVM.WriteLog("🔄 Bắt đầu tải lại toàn bộ thông số và dữ liệu dùng chung từ máy chủ IOC...");
            RevokeVM.WriteLog("🔄 Bắt đầu tải lại toàn bộ thông số và dữ liệu dùng chung từ máy chủ IOC...");
            SaveDbVM.WriteLog("🔄 Bắt đầu tải lại toàn bộ thông số và dữ liệu dùng chung từ máy chủ IOC...");
            WriteDbVM.WriteLog("🔄 Bắt đầu tải lại toàn bộ thông số và dữ liệu dùng chung từ máy chủ IOC...");
            DeleteNotifVM.WriteLog("🔄 Bắt đầu tải lại toàn bộ thông số và dữ liệu dùng chung từ máy chủ IOC...");

            var reports = await _apiService.FetchReportsAsync(_session);
            var orgs = await _apiService.FetchOrganizationsAsync(_session);

            AssignVM.SetSharedData(_session, reports, orgs);
            RevokeVM.SetSharedData(_session, reports, orgs);
            SaveDbVM.SetSharedData(_session, reports, orgs);
            WriteDbVM.SetSharedData(_session, reports, orgs);
            DeleteNotifVM.SetSharedData(_session, reports, orgs);

            await CatalogVM.InitializeAsync(_session);
        }
        catch (Exception ex)
        {
            AssignVM.WriteLog($"❌ Lỗi tải lại dữ liệu: {ex.Message}");
            RevokeVM.WriteLog($"❌ Lỗi tải lại dữ liệu: {ex.Message}");
            CatalogVM.WriteLog($"❌ Lỗi tải lại dữ liệu: {ex.Message}");
            SaveDbVM.WriteLog($"❌ Lỗi tải lại dữ liệu: {ex.Message}");
            WriteDbVM.WriteLog($"❌ Lỗi tải lại dữ liệu: {ex.Message}");
            DeleteNotifVM.WriteLog($"❌ Lỗi tải lại dữ liệu: {ex.Message}");
        }
        finally
        {
            IsReloading = false;
        }
    }

    public void Logout()
    {
        _session?.Clear();
        Session = null;
        IsLoggedIn = false;

        // Reset auto login flag in saved credential so it won't instantly re-login
        var saved = _authService.LoadSavedCredential();
        if (saved != null)
        {
            saved.AutoLogin = false;
            _authService.SaveCredential(saved);
            LoginVM.AutoLogin = false;
        }

        LoginVM.StatusMessage = "Đã đăng xuất khỏi hệ thống.";
        LoginVM.HasError = false;
    }
}
