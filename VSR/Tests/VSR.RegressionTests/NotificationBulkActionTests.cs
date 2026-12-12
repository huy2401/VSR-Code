using VSR.Models;
using VSR.Services;
using VSR.ViewModels;

internal static class NotificationBulkActionTests
{
    private static void Check(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }

    private static AuthSession Session() => new() { CookieString = "fixture", Uuid = "fixture", OrgId = "123", UserId = "321", TenantId = "85" };
    private static NotificationItem Item(int id, bool read) => new()
    {
        MsgId = id.ToString(), MsgStatus = read ? "2" : "1", ObjName = "Report " + id,
        TimeName = "Quý 1/2026", SndDt = read ? "01/01/2000" : "10/10/2026"
    };

    public static async Task RunAsync()
    {
        var service = new Fake();
        service.Items.Add(Item(1, false)); service.Items.Add(Item(2, true));
        var session = Session();
        var center = new NotificationCenterViewModel(service, () => session);
        await center.InitializeForLoginAsync();
        await center.LoadNotificationsListAsync(forceReload: true);
        Check(service.Fetches.All(q => q.Type == "1") && service.Batches.Count == 0 && center.NotificationBulkActionText == "Đọc tất cả",
            "Default/login refresh fetched or deleted read history");
        center.SelectedNotificationFilterIndex = 1;
        Check(center.NotificationBulkActionText == "Xóa đã đọc" && service.Fetches.Last(q => q.Type == "2").From == "01/01/1990",
            "Read tab did not change action or load all read history on demand");
        center.Reset();
        Check(center.SelectedNotificationFilterIndex == 0 && center.NotificationBulkActionText == "Đọc tất cả", "New session did not restore unread default");

        foreach (var mode in new[] { "success", "partial", "unpersisted", "fetch-error", "session-change" })
        {
            service = new Fake();
            service.Items.AddRange(Enumerable.Range(1, 205).Select(id => Item(id, true)));
            service.Items.Add(Item(300, false));
            // An unexpected unread row in a read response must never become a delete target.
            service.IncludeUnreadInReadResponse = true;
            session = Session();
            center = new NotificationCenterViewModel(service, () => session) { UnreadNotificationCount = 1 };
            center.SelectedNotificationFilterIndex = 1;
            center.NotificationSearchKeyword = "Report 205";
            Check(center.FilteredNotifications.Count == 1, "Search fixture did not isolate one visible read notice");
            service.Mode = mode;
            if (mode == "session-change") service.AfterDelete = () => { session = Session(); center.Reset(); };
            await center.MarkAllNotificationsAsReadAsync();
            Check(service.Items.Single(n => n.MsgIdString == "300").IsUnread && service.Batches.All(b => !b.Contains("300")),
                "Delete-all-read targeted an unread notice");
            Check(service.Batches.All(b => b.Length <= 100) && center.CanBulkNotificationAction, "Read deletion did not bound batches or release busy state");
            if (mode == "success")
                Check(service.Batches.SelectMany(b => b).Distinct().Count() == 205 && service.Items.Count == 1
                    && center.Notifications.Count == 0 && center.UnreadNotificationCount == 1 && center.NotificationStatusMessage.Contains("205"),
                    "Delete-all-read was limited by search/history age or modified unread badge");
            if (mode == "partial")
                Check(service.Batches.Count == 2 && center.Notifications.Count == 105 && center.NotificationStatusMessage.Contains("100/205"),
                    "Partial deletion lost remaining notices or reported full success");
            if (mode == "unpersisted")
                Check(center.Notifications.Count == 205 && center.NotificationStatusMessage.Contains("0/205"),
                    "Unpersisted delete was hidden locally without server verification");
            if (mode == "fetch-error")
                Check(service.Batches.Count == 0 && center.NotificationStatusMessage.Contains("offline"), "Failed read fetch issued deletions");
            if (mode == "session-change")
                Check(service.Batches.Count == 1 && center.Notifications.Count == 0 && center.NotificationStatusMessage == "", "Old-account deletion continued or published into new account");
        }
        Console.WriteLine("PASS: Default notifications fetch only unread; read action deletes all verified read history in bounded batches without touching unread, search scoping or new sessions");
    }

    private sealed class Fake : NotificationService
    {
        public List<NotificationItem> Items { get; } = new();
        public List<(string Type, string From)> Fetches { get; } = new();
        public List<string[]> Batches { get; } = new();
        public string Mode = "success";
        public bool IncludeUnreadInReadResponse;
        public Action? AfterDelete;
        public override Task<(bool Success, string ErrorMessage)> SyncNotificationsAsync(AuthSession session) => Task.FromResult((true, ""));
        public override Task<int> FetchUnreadNotificationCountAsync(AuthSession session) => Task.FromResult(Items.Count(n => n.IsUnread));
        public override Task<(List<NotificationItem> Items, int UnreadCount, string ErrorMessage)> FetchNotificationsAsync(
            AuthSession session, string readType = "1", string dateFrom = "", string dateTo = "", string orgFilter = "-1", string userFilter = "-1")
        {
            Fetches.Add((readType, dateFrom));
            return Task.FromResult((Items.Where(n => readType == "1" ? n.IsUnread : !n.IsUnread || IncludeUnreadInReadResponse).ToList(),
                Items.Count(n => n.IsUnread), Mode == "fetch-error" ? "offline" : ""));
        }
        public override Task<(int DeletedCount, string ErrorMessage)> DeleteNotificationsAsync(AuthSession session, IEnumerable<string> ids)
        {
            var batch = ids.ToArray(); Batches.Add(batch);
            if (Mode == "partial" && Batches.Count == 2) return Task.FromResult((0, "Synthetic delete failure"));
            if (Mode != "unpersisted") Items.RemoveAll(n => batch.Contains(n.MsgIdString));
            AfterDelete?.Invoke();
            return Task.FromResult((batch.Length, ""));
        }
    }
}
