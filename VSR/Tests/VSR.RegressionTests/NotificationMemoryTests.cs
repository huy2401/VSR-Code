using VSR.Models;
using VSR.Services;
using VSR.ViewModels;

internal static class NotificationMemoryTests
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    private static NotificationItem Notice(string id, bool read = false) => new()
    {
        MsgId = id, ObjId = "10", InputGrantId = "20", ObjName = "Report A", TimeName = "Quý 1/2026",
        MsgStatus = read ? "2" : "1", ActionName = "đã gửi báo cáo", StateId = 3, OrgName = "Đơn vị A"
    };

    public static async Task RunAsync()
    {
        var service = new Fake();
        service.Unread.Add(Notice("1")); service.Read.Add(Notice("2", true));
        var main = new MainViewModel(service)
        {
            Session = new AuthSession { Username = "hatinh.adm1", CookieString = "fixture", Uuid = "fixture" },
            SelectedNavIndex = 3
        };
        var reports = new List<ReportItem> { new() { ObjId = "10", InputGrantId = "20", ObjName = "Report A", TimeName = "Quý 1/2026", Category = ReportCategoryType.Approval, StateId = 3, Status = "3" } };
        typeof(MainViewModel).GetField("_allReports", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(main, reports);
        var center = main.NotificationCenter;
        await center.LoadNotificationsListAsync();
        Check(main.ApprovalNotificationCount == 1 && main.ReportList.FilteredReports.Any(r => r.IsChildNew), "Unread fixture did not create sidebar/row badges");
        var unreadReference = center.UnreadNotifications[0];
        center.SelectedNotificationFilterIndex = 1;
        Check(center.ReadNotifications.Single().MsgIdString == "2" && ReferenceEquals(center.Notifications, center.ReadNotifications)
            && ReferenceEquals(center.UnreadNotifications.Single(), unreadReference) && center.UnreadNotificationCount == 1,
            "Opening read history replaced unread memory/count");
        main.ApplyFilter();
        Check(main.ApprovalNotificationCount == 1 && main.ReportList.FilteredReports.Any(r => r.IsChildNew), "Read view removed badges from the report list");
        service.ReadError = "offline";
        await center.LoadNotificationsListAsync();
        Check(center.ReadNotifications.Count == 1 && center.UnreadNotifications.Count == 1 && main.ApprovalNotificationCount == 1,
            "Read-load failure damaged either memory region or badge");
        service.ReadError = "";

        center.SelectedNotificationFilterIndex = 0;
        Check(center.ReadNotifications.Count == 0 && ReferenceEquals(center.Notifications, center.UnreadNotifications), "Returning to unread did not free read history immediately");
        var late = new TaskCompletionSource<(List<NotificationItem>, int, string)>();
        service.PendingRead = late.Task;
        center.SelectedNotificationFilterIndex = 1;
        var staleRead = center.LoadNotificationsListAsync();
        center.SelectedNotificationFilterIndex = 0;
        Check(center.ReadNotifications.Count == 0 && !center.IsLoadingNotifications, "Leaving a pending read query retained history/loading");
        late.SetResult((new List<NotificationItem> { Notice("stale", true) }, 999, ""));
        await staleRead;
        Check(center.ReadNotifications.Count == 0 && center.UnreadNotificationCount == 1, "Late read response restored freed history or overwrote the unread badge");
        service.PendingRead = null;
        service.Read.Clear(); service.Read.Add(Notice("3", true));
        var readQueries = service.ReadQueries;
        center.SelectedNotificationFilterIndex = 1;
        Check(service.ReadQueries == readQueries + 1 && center.ReadNotifications.Single().MsgIdString == "3", "Reopening read history reused old memory instead of fetching again");

        service.Unread.Add(new NotificationItem { MsgId = "4", MsgStatus = "1", ObjName = "Report B", TimeName = "Quý 1/2026", ActionName = "đã gửi báo cáo", StateId = 3 });
        await center.LoadNotificationsListAsync(filterOverride: 0);
        Check(center.ReadNotifications.Single().MsgIdString == "3" && center.FilteredNotifications.Single().MsgIdString == "3"
            && center.UnreadNotifications.Count == 2 && center.UnreadNotificationCount == 2 && main.ApprovalNotificationCount == 2,
            "Background unread refresh overwrote the read view or failed to update badges");
        await center.MarkAllNotificationsAsReadAsync();
        Check(center.ReadNotifications.Count == 0 && center.UnreadNotifications.Count == 2 && center.UnreadNotificationCount == 2,
            "Deleting read history erased unread memory/badges");
        Check(service.CountQueries == 0, "Reading history made a separate unread-count request");
        center.Reset();
        Check(center.UnreadNotifications.Count == 0 && center.ReadNotifications.Count == 0 && center.UnreadNotificationCount == 0,
            "Reset did not isolate both memories from the next session");
        Console.WriteLine("PASS: Separate notification memories retain unread sidebar/row badges, free read history immediately and reject late responses; reopening fetches fresh history");
    }

    /// <summary>Thông báo về SAU khi danh sách báo cáo đã có dòng: huy hiệu "+n mới" của tab phải cập nhật ngay, không cần Làm mới.</summary>
    public static async Task TabBadgeAppearsWithoutReloadAsync()
    {
        var service = new Fake();
        var main = new MainViewModel(service)
        {
            Session = new AuthSession { Username = "hatinh.adm1", CookieString = "fixture", Uuid = "fixture" },
            SelectedNavIndex = 3
        };
        var reports = new List<ReportItem> { new() { ObjId = "10", InputGrantId = "20", ObjName = "Report A", TimeName = "Quý 1/2026", Category = ReportCategoryType.Approval, StateId = 3, Status = "3" } };
        typeof(MainViewModel).GetField("_allReports", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(main, reports);
        main.ApplyFilter(); // danh sách đã có dòng, chưa có thông báo
        Check(main.ReportList.FilteredReports.Count > 0 && !main.HasApprovalTabBadge, "Fixture should start with rows and no badge");
        var changed = new List<string>();
        main.PropertyChanged += (_, e) => { if (e.PropertyName != null) changed.Add(e.PropertyName); };
        service.Unread.Add(Notice("1"));
        await main.NotificationCenter.LoadNotificationsListAsync();
        Check(main.HasApprovalTabBadge && main.ApprovalTabBadgeText == "+1 mới", "Tab badge did not show after notifications arrived");
        Check(changed.Contains(nameof(MainViewModel.ApprovalTabBadgeText)) && changed.Contains(nameof(MainViewModel.HasApprovalTabBadge)),
            "Tab badge change was not announced to the UI until a reload");
        Console.WriteLine("PASS: Tab badge appears as soon as notifications arrive, without pressing Làm mới");
    }

    private sealed class Fake : NotificationService
    {
        public List<NotificationItem> Unread { get; } = new();
        public List<NotificationItem> Read { get; } = new();
        public Task<(List<NotificationItem>, int, string)>? PendingRead;
        public string ReadError = "";
        public int ReadQueries;
        public int CountQueries;
        public override Task<(List<NotificationItem> Items, int UnreadCount, string ErrorMessage)> FetchNotificationsAsync(
            AuthSession session, string readType = "1", string dateFrom = "", string dateTo = "", string orgFilter = "-1", string userFilter = "-1")
        {
            if (readType == "1") return Task.FromResult((Unread.ToList(), Unread.Count, ""));
            ReadQueries++;
            return PendingRead ?? Task.FromResult((Read.ToList(), 999, ReadError));
        }
        public override Task<int> FetchUnreadNotificationCountAsync(AuthSession session) { CountQueries++; return Task.FromResult(999); }
        public override Task<(int DeletedCount, string ErrorMessage)> DeleteNotificationsAsync(AuthSession session, IEnumerable<string> ids)
        {
            var keys = ids.ToHashSet();
            var count = Read.RemoveAll(n => keys.Contains(n.MsgIdString));
            return Task.FromResult((count, ""));
        }
    }
}
