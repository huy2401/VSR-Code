using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using VSR.Models;
using VSR.Services;
using VSR.Helpers;

namespace VSR.ViewModels;

public class MainViewModel : ViewModelBase
{
    public ReportNavigationViewModel Navigation { get; } = new();
    public ReportListViewModel ReportList { get; }
    public NotificationCenterViewModel NotificationCenter { get; }
    private void OnNotificationsChanged()
    {
        if (SelectedNavIndex == 2 && Session != null)
        {
            foreach (var item in NotificationCenter.UnreadNotifications.Where(n => n.IsUnread && n.GetTargetCategoryIndex(Session) == 2))
                if (!_trackingNewNotifsSnapshot.Any(n => n.MsgIdString == item.MsgIdString)) _trackingNewNotifsSnapshot.Add(item);
        }

        if (ReportList.FilteredReports.Count == 0)
        {
            ApplyFilter();
            return;
        }

        var unreadNotifs = ReportListBuilder.GetUnreadNotificationsForTab(
            NotificationCenter.UnreadNotifications, Session, SelectedNavIndex, _trackingNewNotifsSnapshot);
        bool isApprovedFilter = SelectedStatusFilter == "Báo cáo đã được duyệt";

        foreach (var groupHeader in ReportList.FilteredReports.Where(r => r.IsGroupHeader).ToList())
        {
            foreach (var child in groupHeader.GroupChildren)
            {
                child.IsChildNew = unreadNotifs.Count > 0
                    && unreadNotifs.Any(notif => NotificationReportMatcher.Matches(notif, child));
            }

            int parentNotifCount = unreadNotifs.Count > 0
                ? groupHeader.GroupChildren.Count(c => c.IsChildNew)
                : 0;
            groupHeader.NewNotificationCount = parentNotifCount;

            if (!isApprovedFilter && parentNotifCount > 0 && !groupHeader.IsExpanded
                && !ReportList.CollapsedGroups.Contains(groupHeader.ObjName))
            {
                ReportList.ToggleGroupExpand(groupHeader);
            }
        }

        // Huy hiệu "+n mới" của các tab được đếm từ danh sách thông báo chưa đọc hiện có. Nhánh này (danh sách đã có dòng)
        // không đi qua ApplyFilter nên phải tự báo thay đổi, nếu không huy hiệu chỉ hiện sau khi bấm Làm mới.
        NotifyCountersChanged();
    }

    private readonly AuthService _authService;
    private readonly VSR.Services.ReportAggregationService _reportAggregationService = new();
    private readonly VSR.Services.ReportCatalogService _reportCatalogService = new();

    private bool _isLoggedIn;
    private AuthSession? _session;
    private bool _isLoadingReports;
    private string _statusMessage = string.Empty;

    // Navigation state: 0 = Nhập báo cáo số liệu, 1 = Gửi báo cáo
    private int _selectedNavIndex = 0;
    private CancellationTokenSource? _tabCts;
    private CancellationTokenSource? _reportRequestCts;
    private CancellationTokenSource? _expiredCountRequestCts;
    private Task _expiredCountLoad = Task.CompletedTask;
    private int _loadedReportTab = -1;
    private readonly LatestRequest _reportLoads = new();
    private Func<AuthSession, int, Task<(List<ReportItem> Reports, string Error)>>? _reloadNotificationSnapshotLoader;

    // Unified Search & Filters
    private string _searchKeyword = string.Empty;
    private string? _selectedReportFilter = "Tất cả biểu mẫu báo cáo";
    private string _selectedPeriodFilter = "Tất cả kỳ";
    private string _selectedStatusFilter = "Tất cả trạng thái";
    private bool _isUpdatingStatusOptions;
    private string _selectedOrgFilter = "Tất cả đơn vị báo cáo";

    public ObservableCollection<string> OrgFilters { get; } = new();

    private List<ReportItem> _allReports = new();
    private readonly UpdateService _updateService = new();

    public LoginViewModel LoginVM { get; }

    public string AppVersion => UpdateService.AppVersion;
    public string AppVersionDisplay => $"Phiên bản {UpdateService.AppVersion}";

    private bool _hasUpdate;
    public bool HasUpdate
    {
        get => _hasUpdate;
        set => SetProperty(ref _hasUpdate, value);
    }

    private string _updateMessage = string.Empty;
    public string UpdateMessage
    {
        get => _updateMessage;
        set => SetProperty(ref _updateMessage, value);
    }

    private string _updateDownloadUrl = string.Empty;
    public string UpdateDownloadUrl
    {
        get => _updateDownloadUrl;
        set => SetProperty(ref _updateDownloadUrl, value);
    }

    public bool IsLoggedIn
    {
        get => _isLoggedIn;
        set => SetProperty(ref _isLoggedIn, value);
    }

    public AuthSession? Session
    {
        get => _session;
        set
        {
            var previousSession = _session;
            if (SetProperty(ref _session, value))
            {
                _reportLoads.Invalidate();
                _reportRequestCts?.Cancel();
                _expiredCountRequestCts?.Cancel();
                if (previousSession != null) IocHttp.CloseSession(previousSession);
                _expiredCountLoad = Task.CompletedTask;
                _knownReportCategories.Clear();
                _loadedReportTab = -1;
                SetReportLoadError(string.Empty);
                IsLoadingReports = false;
                _reloadNotificationSnapshotLoader = null;
                NotificationCenter.Reset();
                OnPropertyChanged(nameof(UserDisplayInfo));
                OnPropertyChanged(nameof(SessionDetails));
                OnPropertyChanged(nameof(IsInputTabVisible));
                OnPropertyChanged(nameof(IsSubmitTabVisible));
                OnPropertyChanged(nameof(IsTrackingTabVisible));
                OnPropertyChanged(nameof(IsApprovalTabVisible));
                OnPropertyChanged(nameof(IsAggregateTabVisible));
                OnPropertyChanged(nameof(IsAssignmentMenuVisible));
                OnPropertyChanged(nameof(RoleHeaderText));
                if (IsAssignmentViewActive && value?.IsAssignmentAllowed != true) IsAssignmentViewActive = false;
                OnPropertyChanged(nameof(CanAdjustExpiredReports));
                OnPropertyChanged(nameof(CanStartScheduleAdjustment));
                OnPropertyChanged(nameof(CanEditExpiredReport));
            }
        }
    }

    public bool IsInputTabVisible => Session?.IsInputTabAllowed ?? true;
    public bool IsSubmitTabVisible => Session?.IsSubmitTabAllowed ?? true;
    public bool IsTrackingTabVisible => Session?.IsTrackingTabAllowed ?? true;
    public bool IsApprovalTabVisible => Session?.IsApprovalTabAllowed ?? true;
    public bool IsAggregateTabVisible => Session?.IsAggregateTabAllowed ?? true;
    public bool IsAssignmentMenuVisible => Session?.IsAssignmentAllowed ?? false;

    private bool _isAssignmentViewActive;
    /// <summary>Đang hiển thị mục "Giao báo cáo" thay cho danh sách báo cáo (không phải một tab báo cáo, SelectedNavIndex giữ nguyên).</summary>
    public bool IsAssignmentViewActive
    {
        get => _isAssignmentViewActive;
        set
        {
            if (value && Session?.IsAssignmentAllowed != true) value = false;
            if (!SetProperty(ref _isAssignmentViewActive, value)) return;
            if (value) IsStatisticsViewActive = false;
            // Bỏ tô sáng tab báo cáo khi đang ở mục Giao báo cáo; khôi phục khi quay lại.
            Navigation.SelectedIndex = value || IsStatisticsViewActive ? -1 : SelectedNavIndex;
            OnPropertyChanged(nameof(IsReportContentVisible));
            OnPropertyChanged(nameof(AssignmentNavBackground));
            OnPropertyChanged(nameof(AssignmentNavBorderBrush));
            OnPropertyChanged(nameof(AssignmentNavBorderThickness));
            OnPropertyChanged(nameof(AssignmentNavForeground));
            OnPropertyChanged(nameof(AssignmentNavFontWeight));
            OnPropertyChanged(nameof(AssignmentNavSubForeground));
        }
    }
    public bool IsReportContentVisible => !IsAssignmentViewActive && !IsStatisticsViewActive;

    private bool _isStatisticsViewActive;
    /// <summary>Đang hiển thị mục "Thống kê tình hình thực hiện" thay cho danh sách báo cáo (SelectedNavIndex giữ nguyên).</summary>
    public bool IsStatisticsViewActive
    {
        get => _isStatisticsViewActive;
        set
        {
            if (!SetProperty(ref _isStatisticsViewActive, value)) return;
            if (value) IsAssignmentViewActive = false;
            Navigation.SelectedIndex = value || IsAssignmentViewActive ? -1 : SelectedNavIndex;
            OnPropertyChanged(nameof(IsReportContentVisible));
            OnPropertyChanged(nameof(StatisticsNavBackground));
            OnPropertyChanged(nameof(StatisticsNavBorderBrush));
            OnPropertyChanged(nameof(StatisticsNavBorderThickness));
            OnPropertyChanged(nameof(StatisticsNavForeground));
            OnPropertyChanged(nameof(StatisticsNavFontWeight));
            OnPropertyChanged(nameof(StatisticsNavSubForeground));
        }
    }
    public string StatisticsNavBackground => IsStatisticsViewActive ? "#F0FDFA" : "Transparent";
    public string StatisticsNavBorderBrush => IsStatisticsViewActive ? "#0D9488" : "#E2E8F0";
    public string StatisticsNavBorderThickness => IsStatisticsViewActive ? "1.5" : "1";
    public string StatisticsNavForeground => IsStatisticsViewActive ? "#115E59" : "#334155";
    public string StatisticsNavFontWeight => IsStatisticsViewActive ? "Bold" : "Normal";
    public string StatisticsNavSubForeground => IsStatisticsViewActive ? "#0D9488" : "#94A3B8";
    public void ShowStatisticsView() => IsStatisticsViewActive = true;

    /// <summary>Tiêu đề nhóm sidebar: vai trò của tài khoản (Nhập liệu / Gửi báo cáo / Tổng hợp / Admin).</summary>
    public string RoleHeaderText => (Session?.RoleDisplayName ?? "Nhập liệu").ToUpperInvariant();
    public string AssignmentNavBackground => IsAssignmentViewActive ? "#F0FDFA" : "Transparent";
    public string AssignmentNavBorderBrush => IsAssignmentViewActive ? "#0D9488" : "#E2E8F0";
    public string AssignmentNavBorderThickness => IsAssignmentViewActive ? "1.5" : "1";
    public string AssignmentNavForeground => IsAssignmentViewActive ? "#115E59" : "#334155";
    public string AssignmentNavFontWeight => IsAssignmentViewActive ? "Bold" : "Normal";
    public string AssignmentNavSubForeground => IsAssignmentViewActive ? "#0D9488" : "#94A3B8";

    public void ShowAssignmentView() => IsAssignmentViewActive = true;

    /// <summary>Rời mục Giao báo cáo khi chọn một tab báo cáo. Trả về true nếu vừa rời (tab đang chọn thì không cần tải lại).</summary>
    private bool LeaveAssignmentView()
    {
        if (!IsAssignmentViewActive && !IsStatisticsViewActive) return false;
        IsAssignmentViewActive = false;
        IsStatisticsViewActive = false;
        return true;
    }

    public string UserDisplayInfo => Session != null
        ? string.IsNullOrWhiteSpace(Session.UnitName) ? Session.Username : $"{Session.Username} ({Session.UnitName})"
        : "Chưa đăng nhập";

    public string SessionDetails => Session != null
        ? $"UUID: {Session.Uuid} | Tenant: {Session.TenantId} | {Session.ApiUrl}"
        : "";

    public bool IsLoadingReports
    {
        get => _isLoadingReports;
        set
        {
            if (SetProperty(ref _isLoadingReports, value))
            {
                OnPropertyChanged(nameof(IsEmptyStateVisible));
                OnPropertyChanged(nameof(HasReportLoadError));
                OnPropertyChanged(nameof(EmptyStateTitle));
                OnPropertyChanged(nameof(EmptyStateDescription));
                OnPropertyChanged(nameof(CanStartScheduleAdjustment));
            }
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    public int SelectedNavIndex
    {
        get => _selectedNavIndex;
        set
        {
            if (SetProperty(ref _selectedNavIndex, value))
            {
                IsStatisticsViewActive = false;
                IsAssignmentViewActive = false; // chuyển tab (kể cả từ thông báo) thì rời mục Giao báo cáo
                Navigation.SelectedIndex = value;
                OnPropertyChanged(nameof(IsInputTabSelected));
                OnPropertyChanged(nameof(IsSubmitTabSelected));
                OnPropertyChanged(nameof(IsTrackingTabSelected));
                OnPropertyChanged(nameof(IsApprovalTabSelected));
                OnPropertyChanged(nameof(IsAggregateTabSelected));
                OnPropertyChanged(nameof(IsSelectionColumnVisible));
                OnPropertyChanged(nameof(CanAdjustExpiredReports));
                OnPropertyChanged(nameof(CanStartScheduleAdjustment));
                OnPropertyChanged(nameof(CanEditExpiredReport));
                OnPropertyChanged(nameof(CanShowBatchAggregate));

                UpdateStatusFilterOptions();
                UpdateAvailableOrgNames();
                ApplyFilter();
                OnPropertyChanged(nameof(CanShowBatchApproveButton));
                OnPropertyChanged(nameof(CanShowBatchRejectButton));
                OnPropertyChanged(nameof(CanShowBatchCorrectionButton));
            }
        }
    }

    public bool IsInputTabSelected => SelectedNavIndex == 0;
    public bool IsSubmitTabSelected => SelectedNavIndex == 1;
    public bool IsTrackingTabSelected => SelectedNavIndex == 2;
    public bool CanAdjustExpiredReports => SelectedNavIndex is 3 or 5 && Session is { IsAuthenticated: true, CanAdjustReportSchedule: true };
    public bool CanStartScheduleAdjustment => CanAdjustExpiredReports && !IsLoadingReports && !IsAdjustingReportSchedule;
    public bool CanEditExpiredReport => SelectedNavIndex == 5 && Session is { IsAuthenticated: true, Role: UserRole.InputOnly or UserRole.Aggregate or UserRole.Admin };
    private bool _isAdjustingReportSchedule;
    public bool IsAdjustingReportSchedule
    {
        get => _isAdjustingReportSchedule;
        set
        {
            if (SetProperty(ref _isAdjustingReportSchedule, value))
                OnPropertyChanged(nameof(CanStartScheduleAdjustment));
        }
    }
    private int _expiredReportsCount;
    public int ExpiredReportsCount => _expiredReportsCount;
    public bool HasExpiredReports => ExpiredReportsCount > 0;
    private void SetExpiredCount(int count)
    {
        _expiredReportsCount = count;
        OnPropertyChanged(nameof(ExpiredReportsCount));
        OnPropertyChanged(nameof(HasExpiredReports));
    }
    private Task RefreshExpiredCountAsync()
    {
        var session = Session;
        if (session == null || !session.IsTrackingTabAllowed) return Task.CompletedTask;
        if (!_expiredCountLoad.IsCompleted) return _expiredCountLoad;
        return _expiredCountLoad = RefreshExpiredCountCoreAsync(session);
    }

    private async Task RefreshExpiredCountCoreAsync(AuthSession session)
    {
        using var requestCts = new CancellationTokenSource();
        _expiredCountRequestCts = requestCts;
        try
        {
            var (reports, error) = await _reportCatalogService.GetReportsForTabAsync(session, 5, cancellationToken: requestCts.Token);
            if (ReferenceEquals(Session, session) && string.IsNullOrEmpty(error))
                SetExpiredCount(reports.Count(r => r.IsExpiredReport));
        }
        catch (OperationCanceledException) when (requestCts.IsCancellationRequested) { }
        finally { if (ReferenceEquals(_expiredCountRequestCts, requestCts)) _expiredCountRequestCts = null; }
    }
    public void SelectExpiredTab()
    {
        if (LeaveAssignmentView() && SelectedNavIndex == 5) return;
        if (SelectedNavIndex == 5 && !IsLoadingReports) return;
        SelectedNavIndex = 5;
        _ = SwitchTabAndReloadAsync(5);
    }
    public bool IsApprovalTabSelected => SelectedNavIndex == 3;
    public bool IsAggregateTabSelected => SelectedNavIndex == 4;
    public bool IsSelectionColumnVisible => SelectedNavIndex == 5 || IsInputTabSelected || IsSubmitTabSelected || IsTrackingTabSelected || IsApprovalTabSelected || IsAggregateTabSelected;
    public bool CanShowBatchAggregate => IsAggregateTabSelected;
    public bool CanShowBatchApproveButton => IsApprovalTabSelected && SelectedStatusFilter != "Báo cáo đã được duyệt";
    public bool CanShowBatchRejectButton => IsApprovalTabSelected && SelectedStatusFilter == "Báo cáo đã được duyệt";
    public bool CanShowBatchCorrectionButton => IsApprovalTabSelected && SelectedStatusFilter != "Báo cáo đã được duyệt";

    private double _firstColumnWidth = 50;
    public double FirstColumnWidth
    {
        get => _firstColumnWidth;
        set => SetProperty(ref _firstColumnWidth, value);
    }

    private int _threadCount = 3;
    public int ThreadCount
    {
        get => _threadCount;
        set => SetProperty(ref _threadCount, Math.Max(1, Math.Min(20, value)));
    }

    private bool _isBatchAggregating;
    public bool IsBatchAggregating
    {
        get => _isBatchAggregating;
        set => SetProperty(ref _isBatchAggregating, value);
    }

    private double _batchProgress;
    public double BatchProgress
    {
        get => _batchProgress;
        set => SetProperty(ref _batchProgress, value);
    }

    private string _batchProgressText = string.Empty;
    public string BatchProgressText
    {
        get => _batchProgressText;
        set => SetProperty(ref _batchProgressText, value);
    }

    /// <summary>
    /// Từ khóa tìm kiếm trong dropdown (gõ vào ô search thứ 2 để lọc danh sách)
    /// </summary>
    public string SearchKeyword
    {
        get => _searchKeyword;
        set
        {
            if (SetProperty(ref _searchKeyword, value))
            {
                UpdateFilteredReportNames();
                ApplyFilter();
            }
        }
    }

    /// <summary>
    /// Biểu mẫu báo cáo được chọn (ô trên cùng)
    /// </summary>
    public string? SelectedReportFilter
    {
        get => _selectedReportFilter;
        set
        {
            if (SetProperty(ref _selectedReportFilter, value))
            {
                OnPropertyChanged(nameof(SelectedReportDisplay));
                ApplyFilter();
            }
        }
    }

    public string SelectedReportDisplay => !string.IsNullOrWhiteSpace(SelectedReportFilter)
        ? SelectedReportFilter
        : "Tất cả biểu mẫu báo cáo";

    public string FilterText
    {
        get => _searchKeyword;
        set => SearchKeyword = value;
    }

    public string SelectedPeriodFilter
    {
        get => _selectedPeriodFilter;
        set
        {
            if (SetProperty(ref _selectedPeriodFilter, value))
            {
                ApplyFilter();
            }
        }
    }

    public string SelectedOrgFilter
    {
        get => _selectedOrgFilter;
        set
        {
            if (SetProperty(ref _selectedOrgFilter, value))
            {
                ApplyFilter();
            }
        }
    }

    private bool _hasLoadedApprovalApprovedReports;

    public string SelectedStatusFilter
    {
        get => _selectedStatusFilter;
        set
        {
            if (SetProperty(ref _selectedStatusFilter, value))
            {
                OnPropertyChanged(nameof(CanShowBatchApproveButton));
                OnPropertyChanged(nameof(CanShowBatchRejectButton));
                OnPropertyChanged(nameof(CanShowBatchCorrectionButton));

                if (value == "Báo cáo đã được duyệt")
                {
                    ReportList.ExpandedGroups.Clear();
                    ReportList.CollapsedGroups.Clear();
                }

                if (SelectedNavIndex == 3 && !_isUpdatingStatusOptions && !string.IsNullOrWhiteSpace(value) && Session is { IsAuthenticated: true })
                {
                    _ = RefreshCurrentTabAsync();
                }
                else
                {
                    ApplyFilter();
                }
            }
        }
    }

    public async Task LoadApprovedApprovalReportsAsync()
    {
        if (_hasLoadedApprovalApprovedReports || Session == null || !Session.IsAuthenticated) return;

        IsLoadingReports = true;
        StatusMessage = "Đang tải danh sách báo cáo đã được duyệt...";

        var (reports, error) = await _reportCatalogService.FetchApprovalReportsAsync(Session, includeApproved: true);

        IsLoadingReports = false;

        if (string.IsNullOrEmpty(error))
        {
            _hasLoadedApprovalApprovedReports = true;

            // Thêm các báo cáo đã duyệt vào _allReports
            var existingKeys = new HashSet<string>(_allReports.Where(r => r.IsApprovalCategory).Select(r => $"{r.InputGrantId}_{r.ObjId}_{r.TimeId}_{r.TargetOrgId}"));

            foreach (var r in reports.Where(r => r.StateId == 4))
            {
                var key = $"{r.InputGrantId}_{r.ObjId}_{r.TimeId}_{r.TargetOrgId}";
                if (!existingKeys.Contains(key))
                {
                    _allReports.Add(r);
                    existingKeys.Add(key);
                }
            }

            StatusMessage = $"Đã tải danh sách báo cáo đã duyệt ({reports.Count(r => r.StateId == 4)} báo cáo).";
            UpdateAvailableReportNames();
            UpdateAvailableOrgNames();
            ApplyFilter();
        }
        else
        {
            StatusMessage = $"Lỗi tải báo cáo đã duyệt: {error}";
            ApplyFilter();
        }
    }

    public ObservableCollection<string> AvailableReportNames { get; } = new();
    public ObservableCollection<string> FilteredReportNames { get; } = new();
    public ObservableCollection<string> PeriodFilters { get; } = new();
    public ObservableCollection<string> StatusFilters { get; } = new();

    private readonly List<NotificationItem> _trackingNewNotifsSnapshot = new();
    private int _lastFilteredActualReportsCount = 0;

    public int TotalCount => _allReports.Count;
    public int FilteredCount => _lastFilteredActualReportsCount;
    public bool IsEmptyStateVisible => FilteredCount == 0 && !IsLoadingReports;
    private bool _reportSessionExpired;
    private string _reportLoadError = string.Empty;
    public bool HasReportLoadError => !string.IsNullOrEmpty(_reportLoadError) && !IsLoadingReports;
    public string EmptyStateTitle => _reportSessionExpired
        ? "Có thể đã hết phiên đăng nhập."
        : HasReportLoadError ? "Không tải được danh sách báo cáo"
        : "Không tìm thấy báo cáo nào phù hợp";
    public string EmptyStateDescription => _reportSessionExpired
        ? "Vui lòng thử đăng xuất và đăng nhập lại."
        : HasReportLoadError ? _reportLoadError
        : "Thử chọn biểu mẫu khác, đơn vị hoặc đổi bộ lọc kỳ / trạng thái.";

    private void SetReportLoadError(string error)
    {
        _reportLoadError = error;
        OnPropertyChanged(nameof(HasReportLoadError));
        OnPropertyChanged(nameof(EmptyStateTitle));
        OnPropertyChanged(nameof(EmptyStateDescription));
    }

    private void SetReportSessionExpired(bool expired)
    {
        _reportSessionExpired = expired;
        OnPropertyChanged(nameof(EmptyStateTitle));
        OnPropertyChanged(nameof(EmptyStateDescription));
    }

    /// <summary>
    /// Đếm số lượng thông báo chưa đọc liên quan đến mục (Tab)
    /// </summary>
    public int GetUnreadNotificationCountForCategory(int categoryIndex)
    {
        var unread = NotificationIdentity.LatestUnread(NotificationCenter.UnreadNotifications);
        if (unread.Count == 0) return 0;
        return unread.Count(n => n.GetTargetCategoryIndex(Session) == categoryIndex);
    }

    public int InputNotificationCount => GetUnreadNotificationCountForCategory(0);
    public int SubmitNotificationCount => GetUnreadNotificationCountForCategory(1);
    public int TrackingNotificationCount => GetUnreadNotificationCountForCategory(2);
    public int ApprovalNotificationCount => GetUnreadNotificationCountForCategory(3);
    public int AggregateNotificationCount => GetUnreadNotificationCountForCategory(4);

    // Chuyển số bên cạnh mục từ số lượng báo cáo bên trong sang số thông báo liên quan theo yêu cầu
    public int InputReportsCount => InputNotificationCount;
    public int SubmitReportsCount => SubmitNotificationCount;
    public int TrackingReportsCount => TrackingNotificationCount;
    public int ApprovalReportsCount => ApprovalNotificationCount;
    public int AggregateReportsCount => AggregateNotificationCount;

    // Các thuộc tính hiển thị huy hiệu "+n mới" bên cạnh các tab menu (nền đỏ, chữ trắng)
    public string InputTabBadgeText => InputReportsCount > 0 ? $"+{InputReportsCount} mới" : "";
    public bool HasInputTabBadge => InputReportsCount > 0;

    public string SubmitTabBadgeText => SubmitReportsCount > 0 ? $"+{SubmitReportsCount} mới" : "";
    public bool HasSubmitTabBadge => SubmitReportsCount > 0;

    public string TrackingTabBadgeText => TrackingReportsCount > 0 ? $"+{TrackingReportsCount} mới" : "";
    public bool HasTrackingTabBadge => TrackingReportsCount > 0;

    public string ApprovalTabBadgeText => ApprovalReportsCount > 0 ? $"+{ApprovalReportsCount} mới" : "";
    public bool HasApprovalTabBadge => ApprovalReportsCount > 0;

    public string AggregateTabBadgeText => AggregateReportsCount > 0 ? $"+{AggregateReportsCount} mới" : "";
    public bool HasAggregateTabBadge => AggregateReportsCount > 0;

    public int CurrentTabTotalCount => SelectedNavIndex switch
    {
        0 => InputReportsCount,
        1 => SubmitReportsCount,
        2 => TrackingReportsCount,
        5 => ExpiredReportsCount,
        3 => ApprovalReportsCount,
        _ => AggregateReportsCount
    };

    private int _batchAggregateEntered;
    private int _batchAggregateVersion;

    /// <summary>Tổng hợp các báo cáo được chọn, hoặc toàn bộ danh sách Tổng hợp nếu không chọn.</summary>
    public async Task<(int SuccessCount, int FailCount, List<string> ErrorMessages)> BatchAggregateSelectedReportsAsync(bool onlyApproved = false)
    {
        if (Session == null || !Session.IsAuthenticated)
            return (0, 1, new List<string> { "Chưa xác thực phiên đăng nhập" });

        if (Interlocked.CompareExchange(ref _batchAggregateEntered, 1, 0) != 0)
            return (0, 1, new List<string> { "Đang tổng hợp. Hãy chờ lượt hiện tại hoàn tất." });
        var session = Session;
        var version = Interlocked.Increment(ref _batchAggregateVersion);
        try
        {
            var selected = ReportList.GetAllSelectedReports().Where(r => !r.IsGroupHeader).ToList();
            if (selected.Any(r => !r.IsAggregateCategory))
                return (0, 1, new List<string> { "Danh sách chọn có báo cáo không thuộc mục Tổng hợp. Chưa xử lý báo cáo nào." });
            var targetReports = selected.Count > 0 ? selected
                : ReportList.GetAllActualFilteredReports().Where(r => !r.IsGroupHeader && r.IsAggregateCategory).ToList();
            if (targetReports.Count == 0)
                return (0, 1, new List<string> { "Không tìm thấy báo cáo nào phù hợp để tổng hợp" });

            IsBatchAggregating = true;
            BatchProgress = 0;
            var modeName = onlyApproved ? "đã duyệt" : "tất cả";
            BatchProgressText = $"Bắt đầu tổng hợp ({modeName}) 0/{targetReports.Count}...";
            var progress = new Progress<(int Current, int Total, string ReportName, bool Success, string Message)>(p =>
            {
                if (version != _batchAggregateVersion || !IsBatchAggregating || !ReferenceEquals(session, Session)) return;
                BatchProgress = (double)p.Current / p.Total * 100.0;
                BatchProgressText = $"Đang tổng hợp {p.Current}/{p.Total}: {p.ReportName} {(p.Success ? "✓" : "❌")}";
            });

            var successfulReports = new List<ReportItem>();
            var result = await _reportAggregationService.BatchAggregateReportsAsync(session, targetReports, ThreadCount, progress, onlyApproved: onlyApproved, successfulReports: successfulReports);
            if (ReferenceEquals(session, Session)) _ = NotificationCenter.MarkNotificationsAsReadForReportsAsync(successfulReports);
            Interlocked.Increment(ref _batchAggregateVersion); // Ignore progress callbacks queued before completion.
            BatchProgress = 100;
            BatchProgressText = $"Hoàn tất ({modeName}): Thành công {result.SuccessCount}/{targetReports.Count}, Thất bại {result.FailCount}";

            // Refresh report list
            if (ReferenceEquals(session, Session)) await LoadReportsAsync();
            return result;
        }
        finally
        {
            IsBatchAggregating = false;
            Interlocked.Increment(ref _batchAggregateVersion);
            Interlocked.Exchange(ref _batchAggregateEntered, 0);
        }
    }

    public MainViewModel() : this(new NotificationService()) { }

    internal MainViewModel(NotificationService notifications)
    {
        ReportList = new ReportListViewModel();
        _authService = new AuthService();
        NotificationCenter = new NotificationCenterViewModel(notifications, () => Session);
        NotificationCenter.Changed += OnNotificationsChanged;

        LoginVM = new LoginViewModel(_authService);
        LoginVM.LoginSuccess += OnLoginSuccess;

        InitializePeriodFilters();
        UpdateStatusFilterOptions();
    }

    private void InitializePeriodFilters()
    {
        PeriodFilters.Clear();
        PeriodFilters.Add("Tất cả kỳ");
        PeriodFilters.Add("Tháng");
        PeriodFilters.Add("Quý");
        PeriodFilters.Add("Tuần");
        PeriodFilters.Add("6 Tháng");
        PeriodFilters.Add("Năm");
        PeriodFilters.Add("Ngày");
        SelectedPeriodFilter = "Tất cả kỳ";
    }

    private void UpdateStatusFilterOptions()
    {
        _isUpdatingStatusOptions = true;
        try
        {
            StatusFilters.Clear();

            if (SelectedNavIndex == 0)
            {
                // Tab 1: Nhập báo cáo số liệu
                StatusFilters.Add("Tất cả trạng thái");
                StatusFilters.Add("Đang nhập liệu, tổng hợp");
                StatusFilters.Add("Báo cáo bị từ chối cấp đơn vị");
                StatusFilters.Add("Báo cáo cần đính chính");
                StatusFilters.Add("Đã giao");
                SelectedStatusFilter = "Tất cả trạng thái";
            }
            else if (SelectedNavIndex == 1)
            {
                // Tab 2: Gửi báo cáo
                StatusFilters.Add("Tất cả trạng thái");
                StatusFilters.Add("Đã trình lãnh đạo");
                SelectedStatusFilter = "Tất cả trạng thái";
            }
            else if (SelectedNavIndex == 2)
            {
                // Tab 3: Trạng thái báo cáo đã gửi (Đã gửi, Đã duyệt và Báo cáo đã hết hạn)
                StatusFilters.Add("Tất cả trạng thái");
                StatusFilters.Add("Báo cáo đã được gửi");
                StatusFilters.Add("Báo cáo đã được duyệt");
                SelectedStatusFilter = "Tất cả trạng thái";
            }
            else if (SelectedNavIndex == 5)
            {
                StatusFilters.Add("Tất cả trạng thái");
                StatusFilters.Add("Báo cáo đã hết hạn");
                SelectedStatusFilter = "Tất cả trạng thái";
            }
            else if (SelectedNavIndex == 3)
            {
                // Tab 4: Duyệt báo cáo (Chỉ có 2 phần tử theo yêu cầu, Mặc định là Báo cáo đã gửi & Yêu cầu đính chính)
                StatusFilters.Add("Báo cáo đã gửi & Yêu cầu đính chính");
                StatusFilters.Add("Báo cáo đã được duyệt");
                SelectedStatusFilter = "Báo cáo đã gửi & Yêu cầu đính chính";
            }
            else
            {
                // Tab 5: Tổng hợp báo cáo
                StatusFilters.Add("Tất cả trạng thái");
                StatusFilters.Add("Đang nhập liệu, tổng hợp");
                StatusFilters.Add("Đã giao");
                StatusFilters.Add("Báo cáo bị từ chối");
                SelectedStatusFilter = "Tất cả trạng thái";
            }
        }
        finally
        {
            _isUpdatingStatusOptions = false;
        }
    }

    public async Task InitializeAsync()
    {
        await LoginVM.InitializeAsync();
        await CheckForAppUpdatesAsync();
    }

    public async Task CheckForAppUpdatesAsync()
    {
        try
        {
            var updateInfo = await _updateService.CheckForUpdatesAsync();
            if (updateInfo.HasUpdate)
            {
                HasUpdate = true;
                UpdateMessage = $"Đã có phiên bản mới v{updateInfo.LatestVersion}!";
                UpdateDownloadUrl = updateInfo.DownloadUrl;
                LoginVM.IsLoginBlocked = true;
            }
        }
        catch { }
    }

    public Task<(bool Success, string Message)> DownloadAndInstallUpdateAsync() =>
        _updateService.DownloadAndInstallAsync(UpdateDownloadUrl);

    internal async Task<(List<ReportItem> Reports, string Error)> LoadNotificationReportSnapshotAsync(AuthSession currentSession, int category)
    {
        if (!IsNotificationCategoryAllowed(currentSession, category)) return (new List<ReportItem>(), "Không có quyền xem mục này");
        // Notification reconciliation needs pending work, independent of the UI's status filter.
        return await _reportCatalogService.GetReportsForTabAsync(currentSession, category, includeApproved: false);
    }

    private static bool IsNotificationCategoryAllowed(AuthSession session, int category) => category switch
    {
        0 => session.IsInputTabAllowed, 1 => session.IsSubmitTabAllowed,
        2 => session.IsTrackingTabAllowed, 3 => session.IsApprovalTabAllowed,
        4 => session.IsAggregateTabAllowed, _ => false
    };

    private async void OnLoginSuccess(AuthSession session)
    {
        Session = session;
        SetExpiredCount(0);
        _ = RefreshExpiredCountAsync();
        NotificationCenter.ReportSnapshotLoader = LoadNotificationReportSnapshotAsync;
        IsLoggedIn = true;

        ReportList.ExpandedGroups.Clear();
        ReportList.CollapsedGroups.Clear();
        _allReports.Clear();
        ReportList.Clear();

        // Cập nhật hiển thị các mục (Tab) theo phân quyền
        OnPropertyChanged(nameof(IsInputTabVisible));
        OnPropertyChanged(nameof(IsSubmitTabVisible));
        OnPropertyChanged(nameof(IsTrackingTabVisible));
        OnPropertyChanged(nameof(IsApprovalTabVisible));
        OnPropertyChanged(nameof(IsAggregateTabVisible));
        OnPropertyChanged(nameof(IsAssignmentMenuVisible));

        // Phân hệ mặc định khi mới đăng nhập:
        // - Tài khoản nhập số liệu: Mặc định bật tab Nhập báo cáo số liệu (0)
        // - Tài khoản gửi báo cáo: Mặc định bật tab Gửi báo cáo (1)
        // - Tài khoản tổng hợp: Mặc định bật tab Tổng hợp (4)
        // - Tài khoản Admin: Mặc định bật tab Nhập báo cáo số liệu (0)
        if (session.Role == UserRole.InputOnly)
        {
            SelectedNavIndex = 0;
        }
        else if (session.Role == UserRole.SubmitOnly)
        {
            SelectedNavIndex = 1;
        }
        else if (session.Role == UserRole.Aggregate)
        {
            SelectedNavIndex = 4;
        }
        else if (session.Role == UserRole.Admin)
        {
            SelectedNavIndex = 0;
        }
        else
        {
            SelectedNavIndex = session.IsInputTabAllowed ? 0 : (session.IsSubmitTabAllowed ? 1 : 4);
        }

        var reportLoad = LoadTabReportsAsync(SelectedNavIndex);
        NotificationCenter.RefreshInBackground(initializeForLogin: true, reportSnapshotLoader: _reloadNotificationSnapshotLoader);
        await reportLoad;
    }

    public async Task LoadTabReportsAsync(int tabIndex, CancellationToken cancellationToken = default)
    {
        var session = Session;
        if (session == null || !session.IsAuthenticated) return;
        var version = _reportLoads.Begin();
        _reportRequestCts?.Cancel();
        using var requestCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _reportRequestCts = requestCts;
        var requestToken = requestCts.Token;
        var reportLoaded = new TaskCompletionSource();
        bool OwnsLoad() => ReferenceEquals(session, Session) && _reportLoads.IsCurrent(version);
        NotificationCenter.SetReportLoadTask(reportLoaded.Task);
        try
        {
            requestToken.ThrowIfCancellationRequested();
            // Lưu snapshot các thông báo chưa đọc của mục 2 trước khi chuyển sang đã đọc
            if (tabIndex == 2)
            {
                var currentUnreadTracking = NotificationCenter.UnreadNotifications
                    .Where(n => n.IsUnread && n.GetTargetCategoryIndex(Session) == 2)
                    .ToList();
                if (currentUnreadTracking.Count > 0)
                {
                    _trackingNewNotifsSnapshot.Clear();
                    _trackingNewNotifsSnapshot.AddRange(currentUnreadTracking);
                }
            }
            else
            {
                _trackingNewNotifsSnapshot.Clear();
            }

            IsLoadingReports = true;
            SetReportLoadError(string.Empty);
            SetReportSessionExpired(false);
            StatusMessage = $"Đang tải danh sách cho {Navigation.CurrentTabTitle}...";

            bool includeApproved = tabIndex == 3 && SelectedStatusFilter == "Báo cáo đã được duyệt";
            var reportQuery = _reportCatalogService.GetReportsForTabAsync(session, tabIndex, includeApproved, requestToken)
                .WaitAsync(TimeSpan.FromSeconds(30), requestToken);
            _reloadNotificationSnapshotLoader = async (notificationSession, category) =>
            {
                // Reuse only this reload's complete API result, before UI filters/grouping.
                // Admin expired results also contain managed units; notifications
                // still require the current unit's ordinary tracking snapshot.
                if (ReferenceEquals(notificationSession, session) && ReferenceEquals(Session, session)
                    && _reportLoads.IsCurrent(version) && !requestToken.IsCancellationRequested
                    && category == (tabIndex == 5 ? 2 : tabIndex)
                    && !(tabIndex == 5 && notificationSession.Role == UserRole.Admin)
                    && IsNotificationCategoryAllowed(notificationSession, category))
                    return await reportQuery;
                return await LoadNotificationReportSnapshotAsync(notificationSession, category);
            };
            var (reports, error) = await reportQuery;

            // Nếu người dùng đã chuyển sang tab khác trong khi request đang chạy -> Hủy cập nhật UI của tab cũ
            if (!ReferenceEquals(session, Session) || !_reportLoads.IsCurrent(version)
                || requestToken.IsCancellationRequested || tabIndex != SelectedNavIndex)
            {
                return;
            }

            if (string.IsNullOrEmpty(error))
            {
                if (tabIndex is 2 or 5)
                {
                    if (tabIndex == 5 || session.Role != UserRole.Admin)
                        SetExpiredCount(reports.Count(r => r.IsExpiredReport));
                    else _ = RefreshExpiredCountAsync();
                    reports = reports.Where(r => tabIndex == 5 ? r.IsExpiredReport : !r.IsExpiredReport).ToList();
                }
                _allReports = reports;
                _loadedReportTab = tabIndex;
                StatusMessage = $"Đã tải thành công {reports.Count} báo cáo cho {Navigation.CurrentTabTitle}.";

                UpdateAvailableReportNames();
                UpdateAvailableOrgNames();
                ApplyFilter();

                // Nếu người dùng vào mục "Trạng thái báo cáo đã gửi" (tabIndex == 2), sau khi load danh sách xong và đánh dấu Mới, tự động chuyển thông báo tương ứng sang đã đọc
                if (tabIndex == 2)
                {
                    _ = MarkTrackingNotificationsAsReadAsync();
                }
            }
            else
            {
                StatusMessage = $"Lỗi tải {Navigation.CurrentTabTitle}: {error}";
                SetReportSessionExpired(error == IocResponse.SessionExpiredMessage);
                SetReportLoadError(error);
                ClearReportsFromOtherTab(tabIndex);
            }
        }
        catch (OperationCanceledException) when (requestToken.IsCancellationRequested)
        {
            if (OwnsLoad()) StatusMessage = "Đã hủy tải danh sách báo cáo. Có thể nhấn Làm mới để tải lại.";
        }
        catch (Exception ex)
        {
            if (OwnsLoad() && tabIndex == SelectedNavIndex)
            {
                var error = ex is TimeoutException
                    ? "Quá thời gian chờ tải báo cáo. Hãy nhấn Làm mới để thử lại."
                    : IocResponse.FormatExceptionError(ex);
                StatusMessage = $"Lỗi tải {Navigation.CurrentTabTitle}: {error}";
                SetReportSessionExpired(error == IocResponse.SessionExpiredMessage);
                SetReportLoadError(error);
                ClearReportsFromOtherTab(tabIndex);
            }
        }
        finally
        {
            // Only the latest request may release the current loading indicator.
            try { if (OwnsLoad()) IsLoadingReports = false; }
            finally
            {
                if (ReferenceEquals(_reportRequestCts, requestCts)) _reportRequestCts = null;
                reportLoaded.TrySetResult();
            }
        }
    }

    private void ClearReportsFromOtherTab(int tabIndex)
    {
        if (_loadedReportTab == tabIndex) return;
        _allReports = new List<ReportItem>();
        ReportList.Clear();
        _lastFilteredActualReportsCount = 0;
        AvailableReportNames.Clear();
        UpdateAvailableOrgNames();
        NotifyCountersChanged();
        ReportList.NotifySelectionChanged();
    }

    /// <summary>
    /// Chuyển tất cả thông báo thuộc mục "Trạng thái báo cáo đã gửi" (mục 3) sang đã đọc khi người dùng nhấn vào tab
    /// </summary>
    public async Task MarkTrackingNotificationsAsReadAsync()
    {
        if (Session == null || !Session.IsAuthenticated) return;
        var notificationSession = Session;
        try
        {
            var trackingNotifs = NotificationCenter.UnreadNotifications
                .Where(n => n.IsUnread && n.GetTargetCategoryIndex(Session) == 2)
                .Select(n => n.MsgIdString)
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct()
                .ToList();

            if (_trackingNewNotifsSnapshot.Count > 0)
            {
                var snapIds = _trackingNewNotifsSnapshot
                    .Select(n => n.MsgIdString)
                    .Where(id => !string.IsNullOrWhiteSpace(id));
                trackingNotifs = trackingNotifs.Concat(snapIds).Distinct().ToList();
            }

            if (trackingNotifs.Count > 0)
            {
                await NotificationCenter.MarkReadAsync(trackingNotifs);
            }
        }
        catch { }
    }

    /// <summary>
    /// Chuyển các thông báo liên quan đến danh sách báo cáo sang ĐÃ ĐỌC khi người dùng thực hiện thao tác (đơn lẻ hoặc hàng loạt)
    /// </summary>

    public async Task LoadReportsAsync()
    {
        await RefreshCurrentTabAsync();
    }

    /// <summary>
    /// Làm mới dữ liệu cho mục (Tab) hiện tại và đồng bộ lại danh sách thông báo
    /// (Bảo toàn 100% trạng thái mở rộng hoặc thu gọn của các báo cáo)
    /// </summary>
    public async Task RefreshCurrentTabAsync()
    {
        var session = Session;
        if (session == null || !session.IsAuthenticated) return;

        // Lưu lại trạng thái mở rộng/thu gọn của tất cả các nhóm hiện tại trước khi làm mới
        foreach (var gh in ReportList.FilteredReports.Where(r => r.IsGroupHeader && !string.IsNullOrEmpty(r.ObjName)))
        {
            if (gh.IsExpanded)
            {
                ReportList.ExpandedGroups.Add(gh.ObjName);
                ReportList.CollapsedGroups.Remove(gh.ObjName);
            }
            else
            {
                ReportList.CollapsedGroups.Add(gh.ObjName);
                ReportList.ExpandedGroups.Remove(gh.ObjName);
            }
        }

        _trackingNewNotifsSnapshot.Clear();
        var reportLoad = LoadTabReportsAsync(SelectedNavIndex);
        NotificationCenter.RefreshInBackground(forceReload: true, reportSnapshotLoader: _reloadNotificationSnapshotLoader);
        await reportLoad;
        if (!ReferenceEquals(Session, session)) return;
        if (SelectedNavIndex is not (2 or 5)) _ = RefreshExpiredCountAsync();
    }

    public async Task SwitchTabAndReloadAsync(int tabIndex)
    {
        ReportList.ExpandedGroups.Clear();
        ReportList.CollapsedGroups.Clear();
        // 1. Hủy bất kỳ request tải dữ liệu tab cũ nào đang chạy dở
        _tabCts?.Cancel();
        _tabCts?.Dispose();
        _tabCts = new CancellationTokenSource();
        var token = _tabCts.Token;

        try
        {
            var reportLoad = LoadTabReportsAsync(tabIndex, token);
            NotificationCenter.RefreshInBackground(reportSnapshotLoader: _reloadNotificationSnapshotLoader);
            await reportLoad;
        }
        catch (OperationCanceledException)
        {
            // Bỏ qua khi request bị hủy do người dùng chuyển tab nhanh
        }
    }

    private void UpdateAvailableReportNames()
    {
        AvailableReportNames.Clear();
        AvailableReportNames.Add("Tất cả biểu mẫu báo cáo");

        var distinctNames = _allReports
            .Select(r => r.ObjName)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct()
            .OrderBy(name => name);

        foreach (var name in distinctNames)
        {
            AvailableReportNames.Add(name);
        }

        _selectedReportFilter = "Tất cả biểu mẫu báo cáo";
        OnPropertyChanged(nameof(SelectedReportFilter));
        OnPropertyChanged(nameof(SelectedReportDisplay));
        UpdateFilteredReportNames();
    }

    public void UpdateAvailableOrgNames()
    {
        OrgFilters.Clear();
        OrgFilters.Add("Tất cả đơn vị báo cáo");

        var query = _allReports.AsEnumerable();
        if (SelectedNavIndex == 0) query = query.Where(r => r.IsInputCategory);
        else if (SelectedNavIndex == 1) query = query.Where(r => r.IsSubmitCategory);
        else if (SelectedNavIndex is 2 or 5) query = query.Where(r => r.IsTrackingCategory);
        else if (SelectedNavIndex == 3) query = query.Where(r => r.IsApprovalCategory);
        else query = query.Where(r => r.IsAggregateCategory);

        var distinctOrgs = query
            .Select(r => !string.IsNullOrWhiteSpace(r.ReportOrgName) ? r.ReportOrgName : r.OrgName)
            .Where(org => !string.IsNullOrWhiteSpace(org))
            .Distinct()
            .OrderBy(org => org);

        foreach (var org in distinctOrgs)
        {
            OrgFilters.Add(org);
        }

        _selectedOrgFilter = "Tất cả đơn vị báo cáo";
        OnPropertyChanged(nameof(SelectedOrgFilter));
    }

    public void UpdateFilteredReportNames()
    {
        FilteredReportNames.Clear();
        var term = _searchKeyword?.Trim().ToLower() ?? "";
        if (string.IsNullOrEmpty(term))
        {
            foreach (var name in AvailableReportNames)
            {
                FilteredReportNames.Add(name);
            }
        }
        else
        {
            foreach (var name in AvailableReportNames)
            {
                if (name.ToLower().Contains(term))
                {
                    FilteredReportNames.Add(name);
                }
            }
        }
    }

    public void SelectInputTab()
    {
        if (LeaveAssignmentView() && SelectedNavIndex == 0) return;
        if (SelectedNavIndex == 0 && !_isLoadingReports) return; // Debounce / Chặn click lại tab đang chọn
        SelectedNavIndex = 0;
        _ = SwitchTabAndReloadAsync(0);
    }

    public void SelectSubmitTab()
    {
        if (LeaveAssignmentView() && SelectedNavIndex == 1) return;
        if (SelectedNavIndex == 1 && !_isLoadingReports) return; // Debounce / Chặn click lại tab đang chọn
        SelectedNavIndex = 1;
        _ = SwitchTabAndReloadAsync(1);
    }

    public void SelectTrackingTab()
    {
        if (LeaveAssignmentView() && SelectedNavIndex == 2) return;
        if (SelectedNavIndex == 2 && !_isLoadingReports) return; // Debounce / Chặn click lại tab đang chọn
        SelectedNavIndex = 2;
        _ = SwitchTabAndReloadAsync(2);
    }

    public void SelectApprovalTab()
    {
        if (LeaveAssignmentView() && SelectedNavIndex == 3) return;
        if (SelectedNavIndex == 3 && !_isLoadingReports) return; // Debounce / Chặn click lại tab đang chọn
        SelectedNavIndex = 3;
        _ = SwitchTabAndReloadAsync(3);
    }

    public void SelectAggregateTab()
    {
        if (LeaveAssignmentView() && SelectedNavIndex == 4) return;
        if (SelectedNavIndex == 4 && !_isLoadingReports) return; // Debounce / Chặn click lại tab đang chọn
        SelectedNavIndex = 4;
        _ = SwitchTabAndReloadAsync(4);
    }

    public void ApplyFilter()
    {
        LearnNotificationCategories();
        var filter = new ReportListFilter(SelectedNavIndex, SelectedReportFilter, SelectedOrgFilter,
            SelectedPeriodFilter, SelectedStatusFilter, SearchKeyword);
        var result = ReportListBuilder.Build(_allReports, filter, NotificationCenter.UnreadNotifications, Session,
            _trackingNewNotifsSnapshot, ReportList.ExpandedGroups, ReportList.CollapsedGroups);
        _lastFilteredActualReportsCount = result.ActualCount;
        ReportList.ReplaceRows(result.Rows);
        NotifyCountersChanged();
    }

    // Báo cáo đã biết thuộc Nhập liệu (0) hay Tổng hợp (4), học từ các danh sách đã tải: thông báo giao việc không nói rõ loại.
    private readonly Dictionary<string, int> _knownReportCategories = new(StringComparer.Ordinal);

    private void LearnNotificationCategories()
    {
        foreach (var report in _allReports)
        {
            var category = report.Category switch { ReportCategoryType.Input => 0, ReportCategoryType.Aggregate => 4, _ => -1 };
            if (category < 0) continue;
            if (!string.IsNullOrWhiteSpace(report.InputGrantId)) _knownReportCategories["G" + report.InputGrantId.Trim()] = category;
            else if (!string.IsNullOrWhiteSpace(report.ObjId)) _knownReportCategories["O" + report.ObjId.Trim()] = category;
        }
        if (_knownReportCategories.Count == 0) return;
        foreach (var n in NotificationCenter.UnreadNotifications)
            n.CategoryHint = _knownReportCategories.TryGetValue(n.ReportMatchKey(), out var c) ? c : null;
    }

    public void NotifyCountersChanged()
    {
        OnPropertyChanged(nameof(TotalCount));
        OnPropertyChanged(nameof(FilteredCount));
        OnPropertyChanged(nameof(InputReportsCount));
        OnPropertyChanged(nameof(SubmitReportsCount));
        OnPropertyChanged(nameof(TrackingReportsCount));
        OnPropertyChanged(nameof(ApprovalReportsCount));
        OnPropertyChanged(nameof(AggregateReportsCount));
        OnPropertyChanged(nameof(InputTabBadgeText));
        OnPropertyChanged(nameof(HasInputTabBadge));
        OnPropertyChanged(nameof(SubmitTabBadgeText));
        OnPropertyChanged(nameof(HasSubmitTabBadge));
        OnPropertyChanged(nameof(TrackingTabBadgeText));
        OnPropertyChanged(nameof(HasTrackingTabBadge));
        OnPropertyChanged(nameof(ApprovalTabBadgeText));
        OnPropertyChanged(nameof(HasApprovalTabBadge));
        OnPropertyChanged(nameof(AggregateTabBadgeText));
        OnPropertyChanged(nameof(HasAggregateTabBadge));
        OnPropertyChanged(nameof(CurrentTabTotalCount));
        OnPropertyChanged(nameof(IsEmptyStateVisible));
    }

    public void Logout()
    {
        NotificationCenter.Reset();
        SetReportSessionExpired(false);
        var currentUsername = Session?.Username ?? LoginVM.Username;
        Session = null;
        SetExpiredCount(0);
        IsLoggedIn = false;
        ReportList.ExpandedGroups.Clear();
        ReportList.CollapsedGroups.Clear();
        _allReports.Clear();
        ReportList.Clear();
        AvailableReportNames.Clear();
        ReportList.NotifySelectionChanged();
        StatusMessage = string.Empty;
        LoginVM.StatusMessage = string.Empty;
        LoginVM.HasError = false;

        _tabCts?.Cancel();
        _tabCts?.Dispose();
        _tabCts = null;

        // Tải lại danh sách tài khoản và tự động điền sẵn mật khẩu cho tài khoản hiện tại
        _ = LoginVM.ReloadSavedAccountsAsync(currentUsername);

        // Check for updates when returning to the login screen
        _ = CheckForAppUpdatesAsync();
    }

}

