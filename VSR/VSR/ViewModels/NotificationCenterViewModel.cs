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

public sealed class NotificationCenterViewModel : ViewModelBase
{
    private readonly NotificationService _notifications;
    private readonly Func<AuthSession?> _session;
    private AuthSession? Session => _session();
    private readonly LatestRequest _unreadLoads = new();
    private readonly LatestRequest _readLoads = new();
    private readonly LatestRequest _backgroundRefreshes = new();
    private Task _reportLoad = Task.CompletedTask;
    private Task _backgroundRefresh = Task.CompletedTask;
    private bool _refreshRequested;
    private bool _forceReloadRequested;
    private bool _loginInitializationRequested;
    private Func<AuthSession, int, Task<(List<ReportItem> Reports, string Error)>>? _requestedReportSnapshotLoader;
    internal Task BackgroundRefreshTask => _backgroundRefresh;
    public event Action? Changed;
    public Func<AuthSession, int, Task<(List<ReportItem> Reports, string Error)>>? ReportSnapshotLoader { get; set; }
    private readonly HashSet<string> _locallyRead = new();
    private readonly HashSet<string> _locallyDeleted = new();

    public NotificationCenterViewModel(NotificationService notifications, Func<AuthSession?> session)
    {
        _notifications = notifications;
        _session = session;
    }

    public void Reset()
    {
        _backgroundRefreshes.Invalidate();
        _backgroundRefresh = Task.CompletedTask;
        _reportLoad = Task.CompletedTask;
        _refreshRequested = _forceReloadRequested = _loginInitializationRequested = false;
        _requestedReportSnapshotLoader = null;
        _unreadLoads.Invalidate();
        _readLoads.Invalidate();
        _selectedNotificationFilterIndex = 0;
        OnPropertyChanged(nameof(SelectedNotificationFilterIndex));
        OnPropertyChanged(nameof(IsNotificationUnreadFilterSelected));
        OnPropertyChanged(nameof(IsNotificationReadFilterSelected));
        OnPropertyChanged(nameof(NotificationUnreadFilterBg));
        OnPropertyChanged(nameof(NotificationUnreadFilterFg));
        OnPropertyChanged(nameof(NotificationReadFilterBg));
        OnPropertyChanged(nameof(NotificationReadFilterFg));
        NotifyBulkActionChanged();
        SetLoading(0, false);
        SetLoading(1, false);
        UnreadNotificationCount = 0;
        UnreadNotifications.Clear();
        ReadNotifications.Clear();
        OnPropertyChanged(nameof(Notifications));
        _locallyRead.Clear();
        _locallyDeleted.Clear();
        FilteredNotifications.Clear();
        SetStatus(0, string.Empty);
        SetStatus(1, string.Empty);
    }

    internal void SetReportLoadTask(Task reportLoad)
    {
        _reportLoad = reportLoad;
    }

    // Await the latest report load, including a reload started while we were waiting.
    // Keep fetched notifications in this flow; no second fetch is needed for the wait.
    private async Task WaitForReportsAsync()
    {
        Task reportLoad;
        do
        {
            reportLoad = _reportLoad;
            await reportLoad;
        }
        while (!ReferenceEquals(reportLoad, _reportLoad));
    }

    public void RefreshInBackground(bool forceReload = false, bool initializeForLogin = false,
        Func<AuthSession, int, Task<(List<ReportItem> Reports, string Error)>>? reportSnapshotLoader = null)
    {
        var session = Session;
        if (session == null || !session.IsAuthenticated) return;
        _refreshRequested = true;
        _forceReloadRequested |= forceReload;
        _loginInitializationRequested |= initializeForLogin;
        _requestedReportSnapshotLoader = reportSnapshotLoader;
        if (!_backgroundRefresh.IsCompleted) return;
        var version = _backgroundRefreshes.Begin();
        _backgroundRefresh = RunBackgroundRefreshAsync(session, version);
    }

    private async Task RunBackgroundRefreshAsync(AuthSession session, long version)
    {
        // Yield on the UI context so repeated reloads can share one notification request.
        // Network awaits run independently; observable collections stay on the UI context.
        await Task.Yield();
        bool Current() => ReferenceEquals(session, Session) && _backgroundRefreshes.IsCurrent(version);
        while (Current() && _refreshRequested)
        {
            var forceReload = _forceReloadRequested;
            var initialize = _loginInitializationRequested;
            var snapshotLoader = _requestedReportSnapshotLoader;
            _refreshRequested = _forceReloadRequested = _loginInitializationRequested = false;
            _requestedReportSnapshotLoader = null;
            if (initialize) await InitializeForLoginAsync(snapshotLoader);
            else await LoadNotificationsListAsync(forceReload, snapshotLoader, filterOverride: 0);
        }
    }

    public async Task InitializeForLoginAsync(
        Func<AuthSession, int, Task<(List<ReportItem> Reports, string Error)>>? reportSnapshotLoader = null)
    {
        var session = Session;
        if (session == null || !session.IsAuthenticated) return;
        bool Current() => ReferenceEquals(session, Session);
        try
        {
            var (synced, syncError) = await _notifications.SyncNotificationsAsync(session);
            if (!Current()) return;
            if (!synced) { SetStatus(0, syncError); return; }
            await LoadNotificationsListAsync(reportSnapshotLoader: reportSnapshotLoader, filterOverride: 0);
        }
        catch (Exception ex)
        {
            if (Current()) SetStatus(0, IocResponse.FormatExceptionError(ex, "Lỗi khởi tạo thông báo"));
        }
    }

    public async Task MarkReadAsync(IEnumerable<string> ids)
    {
        var session = Session;
        if (session == null || !session.IsAuthenticated) return;
        var (_, error) = await _notifications.MarkNotificationsAsReadAsync(session, ids);
        if (!ReferenceEquals(session, Session) || !string.IsNullOrEmpty(error)) return;
        if (ReferenceEquals(session, Session)) await LoadNotificationsListAsync(forceReload: true, filterOverride: 0);
    }

    public async Task MarkNotificationsAsReadForReportAsync(ReportItem report)
    {
        if (Session == null || !Session.IsAuthenticated || report == null) return;
        await MarkNotificationsAsReadForReportsAsync(new[] { report });
    }

    public Task MarkNotificationsAsReadForReportsAsync(IEnumerable<ReportItem> reports)
        => MarkNotificationsAsReadForReportsCoreAsync(reports, _ => true);

    public Task MarkCorrectionRequestNotificationsAsReadForReportAsync(ReportItem report)
        => MarkCorrectionRequestNotificationsAsReadForReportsAsync(new[] { report });

    public Task MarkCorrectionRequestNotificationsAsReadForReportsAsync(IEnumerable<ReportItem> reports)
        => MarkNotificationsAsReadForReportsCoreAsync(reports, n => n.IsCorrectionRequestNotification);

    private async Task MarkNotificationsAsReadForReportsCoreAsync(
        IEnumerable<ReportItem> reports,
        Func<NotificationItem, bool> notificationFilter)
    {
        if (Session == null || !Session.IsAuthenticated || reports == null) return;
        var notificationSession = Session;
        try
        {
            var reportList = reports.Where(r => r != null).ToList();
            if (reportList.Count == 0) return;

            var (unreadItems, _, fetchError) = await _notifications.FetchNotificationsAsync(notificationSession, readType: "1");
            if (!ReferenceEquals(notificationSession, Session) || !string.IsNullOrEmpty(fetchError)) return;
            var targetMsgIds = unreadItems
                .Where(n => n.IsUnread)
                .Where(notificationFilter)
                .Where(n => reportList.Any(r => NotificationReportMatcher.Matches(n, r)))
                .Select(n => n.MsgIdString)
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct()
                .ToList();

            if (targetMsgIds.Count > 0)
            {
                var (_, markError) = await _notifications.MarkNotificationsAsReadAsync(notificationSession, targetMsgIds);
                if (!ReferenceEquals(notificationSession, Session) || !string.IsNullOrEmpty(markError)) return;
                if (ReferenceEquals(notificationSession, Session)) RefreshInBackground(forceReload: true);
            }
        }
        catch { }
    }


    private int _unreadNotificationCount;
    public int UnreadNotificationCount
    {
        get => _unreadNotificationCount;
        set
        {
            if (SetProperty(ref _unreadNotificationCount, value))
            {
                OnPropertyChanged(nameof(HasUnreadNotifications));
                OnPropertyChanged(nameof(UnreadNotificationBadgeText));
                OnPropertyChanged(nameof(UnreadNotificationFilterTitle));
            }
        }
    }

    public bool HasUnreadNotifications => UnreadNotificationCount > 0;

    public string UnreadNotificationBadgeText => UnreadNotificationCount > 999
        ? "999+"
        : UnreadNotificationCount.ToString();

    public string UnreadNotificationFilterTitle => UnreadNotificationCount > 0
        ? $"Chưa đọc ({UnreadNotificationCount})"
        : "Chưa đọc";

    public ObservableCollection<NotificationItem> UnreadNotifications { get; } = new();
    public ObservableCollection<NotificationItem> ReadNotifications { get; } = new();
    public ObservableCollection<NotificationItem> Notifications => IsNotificationReadFilterSelected ? ReadNotifications : UnreadNotifications;
    public ObservableCollection<NotificationItem> FilteredNotifications { get; } = new();

    private bool _isLoadingUnread;
    private bool _isLoadingRead;
    public bool IsLoadingNotifications => IsNotificationReadFilterSelected ? _isLoadingRead : _isLoadingUnread;

    private void SetLoading(int filter, bool value)
    {
        if (filter == 0) _isLoadingUnread = value;
        else _isLoadingRead = value;
        if (filter != SelectedNotificationFilterIndex) return;
        OnPropertyChanged(nameof(IsLoadingNotifications));
        OnPropertyChanged(nameof(IsNotificationListEmpty));
        OnPropertyChanged(nameof(CanBulkNotificationAction));
    }

    private string _unreadStatus = string.Empty;
    private string _readStatus = string.Empty;
    public string NotificationStatusMessage
    {
        get => IsNotificationReadFilterSelected ? _readStatus : _unreadStatus;
        set => SetStatus(SelectedNotificationFilterIndex, value);
    }

    private void SetStatus(int filter, string value)
    {
        if (filter == 0) _unreadStatus = value;
        else _readStatus = value;
        if (filter == SelectedNotificationFilterIndex) OnPropertyChanged(nameof(NotificationStatusMessage));
    }

    private int _selectedNotificationFilterIndex = 0; // 0 = Chưa đọc, 1 = Đã đọc
    public int SelectedNotificationFilterIndex
    {
        get => _selectedNotificationFilterIndex;
        set
        {
            if (SetProperty(ref _selectedNotificationFilterIndex, value))
            {
                if (value == 0)
                {
                    // Drop read history immediately; a late response cannot restore it.
                    _readLoads.Invalidate();
                    ReadNotifications.Clear();
                    SetLoading(1, false);
                    SetStatus(1, string.Empty);
                }
                OnPropertyChanged(nameof(Notifications));
                OnPropertyChanged(nameof(IsLoadingNotifications));
                OnPropertyChanged(nameof(NotificationStatusMessage));
                ApplyNotificationFilter();
                OnPropertyChanged(nameof(IsNotificationUnreadFilterSelected));
                OnPropertyChanged(nameof(IsNotificationReadFilterSelected));
                OnPropertyChanged(nameof(NotificationUnreadFilterBg));
                OnPropertyChanged(nameof(NotificationReadFilterBg));
                OnPropertyChanged(nameof(NotificationUnreadFilterFg));
                OnPropertyChanged(nameof(NotificationReadFilterFg));
                NotifyBulkActionChanged();
                _ = LoadNotificationsListAsync();
            }
        }
    }

    public bool IsNotificationUnreadFilterSelected => SelectedNotificationFilterIndex == 0;
    public bool IsNotificationReadFilterSelected => SelectedNotificationFilterIndex == 1;

    public string NotificationBulkActionText => IsNotificationReadFilterSelected ? "Xóa đã đọc" : "Đọc tất cả";
    public string NotificationBulkActionIcon => IsNotificationReadFilterSelected ? "🗑️" : "👁️";
    public string NotificationBulkActionTooltip => IsNotificationReadFilterSelected
        ? "Xóa toàn bộ thông báo đã đọc, kể cả ngoài kết quả tìm kiếm" : "Đánh dấu tất cả là đã đọc";
    public bool CanBulkNotificationAction => !IsLoadingNotifications && !_isUpdatingNotifications;

    private void NotifyBulkActionChanged()
    {
        OnPropertyChanged(nameof(NotificationBulkActionText));
        OnPropertyChanged(nameof(NotificationBulkActionIcon));
        OnPropertyChanged(nameof(NotificationBulkActionTooltip));
        OnPropertyChanged(nameof(CanBulkNotificationAction));
    }

    public string NotificationUnreadFilterBg => IsNotificationUnreadFilterSelected ? "#EA580C" : "#F1F5F9";
    public string NotificationUnreadFilterFg => IsNotificationUnreadFilterSelected ? "#FFFFFF" : "#475569";
    public string NotificationReadFilterBg => IsNotificationReadFilterSelected ? "#64748B" : "#F1F5F9";
    public string NotificationReadFilterFg => IsNotificationReadFilterSelected ? "#FFFFFF" : "#475569";

    private string _notificationSearchKeyword = string.Empty;
    public string NotificationSearchKeyword
    {
        get => _notificationSearchKeyword;
        set
        {
            if (SetProperty(ref _notificationSearchKeyword, value))
            {
                ApplyNotificationFilter();
            }
        }
    }

    public bool IsNotificationListEmpty => FilteredNotifications.Count == 0 && !IsLoadingNotifications;

    public async Task LoadNotificationsListAsync(bool forceReload = false,
        Func<AuthSession, int, Task<(List<ReportItem> Reports, string Error)>>? reportSnapshotLoader = null,
        int? filterOverride = null)
    {
        var session = Session;
        if (session == null || !session.IsAuthenticated) return;
        int filter = filterOverride ?? SelectedNotificationFilterIndex;
        var loads = filter == 0 ? _unreadLoads : _readLoads;
        long version = loads.Begin();
        bool Current() => ReferenceEquals(session, Session) && loads.IsCurrent(version)
            && (filter == 0 || IsNotificationReadFilterSelected);
        SetLoading(filter, true);
        SetStatus(filter, "Đang tải danh sách thông báo...");
        var reconciliationError = string.Empty;
        var snapshotLoader = reportSnapshotLoader ?? ReportSnapshotLoader;
        try
        {
            if (forceReload)
            {
                var (synced, syncError) = await _notifications.SyncNotificationsAsync(session);
                if (!Current()) return;
                if (!synced) { SetStatus(filter, syncError); return; }
            }
            var (items, _, error) = await _notifications.FetchNotificationsAsync(session,
                readType: filter == 0 ? "1" : "2", dateFrom: filter == 0 ? "" : "01/01/1990");
            if (!Current()) return;
            if (!string.IsNullOrEmpty(error))
            {
                SetStatus(filter, error);
                return; // Preserve the last successful list on network errors.
            }
            items.RemoveAll(n => _locallyDeleted.Contains(n.MsgIdString));
            foreach (var item in items.Where(n => _locallyRead.Contains(n.MsgIdString))) item.MsgStatus = "2";
            await WaitForReportsAsync();
            if (!Current()) return;
            if (filter == 0 && items.Count > 0)
            {
                var olderIds = NotificationIdentity.OlderUnreadIds(items);
                olderIds.UnionWith(items.Where(n => n.IsUnread && n.IsCancelledAssignment)
                    .Select(n => n.MsgIdString).Where(id => !string.IsNullOrWhiteSpace(id)));
                if (snapshotLoader != null)
                {
                    foreach (var category in items.Where(n => n.IsUnread)
                        .Select(n => n.GetTargetCategoryIndex(session)).Where(c => c >= 0 && c <= 4).Distinct())
                    {
                        var (reports, reportError) = await snapshotLoader(session, category);
                        if (!Current()) return;
                        if (!string.IsNullOrEmpty(reportError))
                        {
                            reconciliationError = reportError;
                            continue;
                        }
                        olderIds.UnionWith(items.Where(n => n.IsUnread && n.GetTargetCategoryIndex(session) == category
                            && !reports.Any(r => NotificationReportMatcher.MatchesCurrentEvent(n, r, category)))
                            .Select(n => n.MsgIdString).Where(id => !string.IsNullOrWhiteSpace(id)));
                    }
                }
                if (olderIds.Count > 0)
                {
                    await WaitForReportsAsync();
                    if (!Current()) return;
                    var (_, markError) = await _notifications.MarkNotificationsAsReadAsync(session, olderIds);
                    if (!ReferenceEquals(session, Session)) return;
                    if (!Current()) return;
                    if (string.IsNullOrEmpty(markError))
                    {
                        // Verify the write against IOC, rather than treating an HTTP 200
                        // or an ambiguous affected-row count as a successful cleanup.
                        var (remaining, _, verifyError) = await _notifications.FetchNotificationsAsync(session, readType: "1");
                        if (!Current()) return;
                        if (string.IsNullOrEmpty(verifyError))
                        {
                            items = remaining;
                            if (items.Any(n => n.IsUnread && olderIds.Contains(n.MsgIdString)))
                                reconciliationError = "Máy chủ chưa cập nhật hết thông báo cũ. Hãy làm mới để thử lại.";
                        }
                        else reconciliationError = verifyError;
                    }
                    else reconciliationError = markError;
                }
            }
            await WaitForReportsAsync();
            if (!Current()) return;
            var target = filter == 0 ? UnreadNotifications : ReadNotifications;
            target.Clear();
            foreach (var item in items.Where(n => filter == 0 ? n.IsUnread : n.MsgStatus?.ToString() == "2")) target.Add(item);
            if (filter == 0)
            {
                UnreadNotificationCount = target.Count;
                Changed?.Invoke();
            }
            if (filter == SelectedNotificationFilterIndex) ApplyNotificationFilter();
            SetStatus(filter, string.IsNullOrEmpty(reconciliationError)
                ? $"Đã tải {target.Count} thông báo (Cập nhật lúc {DateTime.Now:HH:mm:ss})"
                : "Chưa dọn được thông báo cũ: " + reconciliationError);
        }
        catch (Exception ex)
        {
            if (Current()) SetStatus(filter, IocResponse.FormatExceptionError(ex, "Lỗi tải thông báo"));
        }
        finally
        {
            if (loads.IsCurrent(version)) SetLoading(filter, false);
        }
    }
    public void ApplyNotificationFilter()
    {
        FilteredNotifications.Clear();
        var kw = NotificationSearchKeyword?.Trim().ToLowerInvariant() ?? "";

        foreach (var item in Notifications)
        {
            if (!string.IsNullOrEmpty(kw))
            {
                var match = (item.ObjName?.ToLowerInvariant().Contains(kw) ?? false)
                    || (item.ActionName?.ToLowerInvariant().Contains(kw) ?? false)
                    || (item.OrgName?.ToLowerInvariant().Contains(kw) ?? false)
                    || (item.FullName?.ToLowerInvariant().Contains(kw) ?? false)
                    || (item.TimeName?.ToLowerInvariant().Contains(kw) ?? false);
                if (!match) continue;
            }
            FilteredNotifications.Add(item);
        }

        OnPropertyChanged(nameof(IsNotificationListEmpty));
    }

    public async Task SyncNotificationsAsync()
    {
        var session = Session;
        if (session == null || !session.IsAuthenticated) return;
        var (synced, error) = await _notifications.SyncNotificationsAsync(session);
        if (!ReferenceEquals(session, Session)) return;
        if (!synced) { NotificationStatusMessage = error; return; }
        var unreadLoad = LoadNotificationsListAsync(filterOverride: 0);
        if (IsNotificationReadFilterSelected) await Task.WhenAll(unreadLoad, LoadNotificationsListAsync(filterOverride: 1));
        else await unreadLoad;
    }

    private bool _isUpdatingNotifications;

    private async Task UpdateNotificationsAsync(IEnumerable<string> messageIds, bool markRead, bool reload = true)
    {
        var session = Session;
        if (session == null || !session.IsAuthenticated || _isUpdatingNotifications) return;
        var ids = messageIds.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct().ToList();
        if (ids.Count == 0) return;
        _isUpdatingNotifications = true;
        OnPropertyChanged(nameof(CanBulkNotificationAction));
        var updateFilter = markRead ? 0 : 1;
        (markRead ? _unreadLoads : _readLoads).Invalidate();
        SetLoading(updateFilter, false);
        try
        {
            var (count, error) = markRead
                ? await _notifications.MarkNotificationsAsReadAsync(session, ids)
                : await _notifications.DeleteNotificationsAsync(session, ids);
            if (!ReferenceEquals(session, Session)) return;
            if (!string.IsNullOrEmpty(error))
            {
                SetStatus(updateFilter, error);
                return;
            }
            if (count != ids.Count)
            {
                SetStatus(updateFilter, "Chưa cập nhật được toàn bộ thông báo. Vui lòng thử lại.");
                return;
            }
            if (markRead) _locallyRead.UnionWith(ids);
            else _locallyDeleted.UnionWith(ids);
            var removedUnread = UnreadNotifications.Count(n => ids.Contains(n.MsgIdString) && n.IsUnread);
            foreach (var list in new[] { UnreadNotifications, ReadNotifications })
                foreach (var item in list.Where(n => ids.Contains(n.MsgIdString)).ToList()) list.Remove(item);
            UnreadNotificationCount = Math.Max(0, UnreadNotificationCount - removedUnread);
            ApplyNotificationFilter();
            Changed?.Invoke();
            SetStatus(updateFilter, $"Đã cập nhật {count} thông báo.");
            if (reload) await LoadNotificationsListAsync(filterOverride: updateFilter);
        }
        catch (Exception ex)
        {
            if (ReferenceEquals(session, Session)) SetStatus(updateFilter, IocResponse.FormatExceptionError(ex));
        }
        finally { _isUpdatingNotifications = false; OnPropertyChanged(nameof(CanBulkNotificationAction)); }
    }

    public Task MarkNotificationAsReadAsync(NotificationItem item) =>
        UpdateNotificationsAsync(new[] { item.MsgIdString }, item.IsUnread, reload: false);

    public Task MarkAllNotificationsAsReadAsync() =>
        IsNotificationReadFilterSelected ? DeleteAllReadNotificationsAsync()
            : UpdateNotificationsAsync(FilteredNotifications.Select(n => n.MsgIdString).ToList(), markRead: true);

    private async Task DeleteAllReadNotificationsAsync()
    {
        var session = Session;
        if (session == null || !session.IsAuthenticated || !CanBulkNotificationAction) return;
        bool Current() => ReferenceEquals(session, Session);
        _isUpdatingNotifications = true;
        OnPropertyChanged(nameof(CanBulkNotificationAction));
        _readLoads.Invalidate();
        try
        {
            SetStatus(1, "Đang xóa toàn bộ thông báo đã đọc...");
            var (items, _, fetchError) = await _notifications.FetchNotificationsAsync(session, readType: "2", dateFrom: "01/01/1990");
            if (!Current()) return;
            if (!string.IsNullOrEmpty(fetchError)) { SetStatus(1, fetchError); return; }
            var ids = items.Where(n => !string.IsNullOrWhiteSpace(n.MsgIdString)).GroupBy(n => n.MsgIdString)
                .Where(g => g.All(n => n.MsgStatus?.ToString() == "2")).Select(g => g.Key).ToArray();
            var deleteError = "";
            foreach (var batch in ids.Chunk(100))
            {
                if (!Current()) return;
                var (deleted, error) = await _notifications.DeleteNotificationsAsync(session, batch);
                if (!Current()) return;
                if (!string.IsNullOrEmpty(error) || deleted != batch.Length)
                {
                    deleteError = string.IsNullOrEmpty(error) ? "Máy chủ chưa xác nhận xóa đủ thông báo đã đọc." : error;
                    break;
                }
            }
            var (remaining, _, verifyError) = await _notifications.FetchNotificationsAsync(session, readType: "2", dateFrom: "01/01/1990");
            if (!Current()) return;
            if (!string.IsNullOrEmpty(verifyError)) { SetStatus(1, "Chưa xác minh được kết quả xóa: " + verifyError); return; }
            var remainingIds = remaining.Select(n => n.MsgIdString).ToHashSet();
            var confirmedIds = ids.Where(id => !remainingIds.Contains(id)).ToArray();
            _locallyDeleted.UnionWith(confirmedIds);
            await WaitForReportsAsync();
            if (!Current()) return;
            if (IsNotificationReadFilterSelected)
            {
                _readLoads.Invalidate();
                SetLoading(1, false);
                ReadNotifications.Clear();
                foreach (var item in remaining.Where(n => n.MsgStatus?.ToString() == "2")) ReadNotifications.Add(item);
                ApplyNotificationFilter();
            }
            if (!Current()) return;
            SetStatus(1, confirmedIds.Length == ids.Length && string.IsNullOrEmpty(deleteError)
                ? $"Đã xóa {confirmedIds.Length} thông báo đã đọc."
                : $"Đã xóa {confirmedIds.Length}/{ids.Length} thông báo đã đọc. " +
                    (string.IsNullOrEmpty(deleteError) ? "Một số thông báo vẫn còn trên máy chủ; hãy thử lại." : deleteError));
        }
        catch (Exception ex)
        {
            if (Current()) SetStatus(1, IocResponse.FormatExceptionError(ex, "Lỗi xóa thông báo đã đọc"));
        }
        finally { _isUpdatingNotifications = false; OnPropertyChanged(nameof(CanBulkNotificationAction)); }
    }
}
