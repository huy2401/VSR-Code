using VSR.Models;
using VSR.Services;
using VSR.ViewModels;

internal static class NotificationInteractionTests
{
    public static async Task RunAsync()
    {
        var session = new AuthSession { CookieString = "fake", Uuid = "fake" };
        var service = new Fake();
        var center = new NotificationCenterViewModel(service, () => session);
        var notice = Notice("1", "đã giao", "R");
        center.Notifications.Add(notice);
        center.UnreadNotificationCount = 2;
        await center.MarkNotificationAsReadAsync(notice);
        Check(service.Fetches == 0 && center.Notifications.Count == 0 && center.UnreadNotificationCount == 1,
            "Dismiss reloaded notifications or failed to update local badge");
        service.Error = "offline";
        center.Notifications.Add(Notice("2", "đã giao", "R"));
        await center.MarkNotificationAsReadAsync(center.Notifications[0]);
        Check(center.Notifications.Count == 1, "Failed dismiss removed local notification");
        Console.WriteLine("PASS: Dismiss updates cache without fetching and preserves notices on failure");

        service = new Fake();
        center = new NotificationCenterViewModel(service, () => session);
        service.Items.Add(Notice("3", "đã giao", "old"));
        service.Items.Add(Notice("4", "đã trình", "current"));
        center.ReportSnapshotLoader = (_, tab) => Task.FromResult((
            tab == 1 ? new List<ReportItem> { new() { ObjId = "current", TimeName = "Quý 1/2026", Category = ReportCategoryType.Submit } }
                     : new List<ReportItem>(), ""));
        await center.LoadNotificationsListAsync();
        Check(service.Marked.Contains("3") && !service.Marked.Contains("4"), "Obsolete assignment retained or current submission removed");
        Console.WriteLine("PASS: Report reconciliation reads obsolete assignment and retains current submission");

        // Giao -> thu hồi -> giao lại: tải danh sách chưa đọc phải đánh dấu đã đọc thông báo cũ trên máy chủ.
        service = new Fake();
        center = new NotificationCenterViewModel(service, () => session);
        var firstAssignment = Notice("50", "đã giao", "form-9"); firstAssignment.SndHour = "09:00:00";
        var secondAssignment = Notice("51", "đã giao", "form-9"); secondAssignment.SndHour = "10:00:00";
        service.Items.Add(firstAssignment);
        service.Items.Add(secondAssignment);
        await center.LoadNotificationsListAsync();
        Check(service.Marked.SetEquals(new[] { "50" }), "Older repeated assignment was not marked read on the server: " + string.Join(",", service.Marked));
        Check(center.Notifications.Count == 1 && center.Notifications[0].MsgIdString == "51", "Only the newest repeated assignment may remain in the unread list");
        Console.WriteLine("PASS: Loading unread notices marks the older repeated assignment read on the server and keeps only the newest");

        await WebSubmissionCleanupAsync(session);

        service = new Fake();
        center = new NotificationCenterViewModel(service, () => session);
        service.Items.Add(Notice("5", "đã giao", "R"));
        center.ReportSnapshotLoader = (_, _) => Task.FromResult((new List<ReportItem>(), "HTTP 500"));
        await center.LoadNotificationsListAsync();
        Check(service.Marked.Count == 0, "Failed report load marked notification read");
        Console.WriteLine("PASS: Failed report query cannot classify a notification as obsolete");

        // Report interactions find unread notices even while the visible list is empty/read.
        await center.MarkNotificationsAsReadForReportsAsync(new[] { new ReportItem { ObjId = "R", TimeName = "Quý 1/2026" } });
        Check(service.Marked.Contains("5"), "Report interaction depended on visible notification filter");
        Console.WriteLine("PASS: Report interactions mark related unread notices independently of visible list");

        service = new Fake();
        center = new NotificationCenterViewModel(service, () => session);
        var submitted = Notice("20", "đã trình", "quarterly");
        submitted.TimeName = "Quý 3/2026";
        submitted.OrgName = "Sở Tài Chính";
        submitted.SndHour = "09:10:43";
        var approved = Notice("21", "đã được duyệt", "quarterly");
        approved.TimeName = submitted.TimeName;
        approved.OrgName = "Tỉnh Hà Tĩnh";
        approved.SndHour = "17:08:58";
        service.Items.AddRange(new[] { submitted, approved });
        await center.LoadNotificationsListAsync();
        Check(center.Notifications.Count == 2,
            "Without report reconciliation, both distinct unread notifications should be retained");
        var main = new MainViewModel { Session = session };
        main.NotificationCenter.Notifications.Add(submitted);
        submitted.MsgStatus = "1";
        main.NotificationCenter.Notifications.Add(approved);
        Check(main.TrackingNotificationCount == 1 && main.SubmitNotificationCount == 1,
            "Badges should count each distinct unread notification");
        var incomingA = Notice("30", "đã gửi", "quarterly");
        var incomingB = Notice("31", "đã gửi", "quarterly");
        incomingB.OrgName = "Đơn vị B";
        incomingA.InputGrantId = "100";
        incomingB.InputGrantId = "200";
        incomingB.ObjId = "different-object-id";
        Check(VSR.Helpers.NotificationIdentity.OlderUnreadIds(new[] { incomingA, incomingB }).Count == 0
            && VSR.Helpers.NotificationIdentity.LatestUnread(new[] { incomingA, incomingB }).Count == 2,
            "Multiple unread notifications for the same report name/period must all be retained");
        incomingB.TimeName = "Quý 2/2026";
        Check(VSR.Helpers.NotificationIdentity.OlderUnreadIds(new[] { incomingA, incomingB }).Count == 0,
            "Different report periods were merged");
        Console.WriteLine("PASS: All distinct unread report notifications are retained regardless of name/period grouping");

        // Giao -> thu hồi để sửa -> giao lại: thông báo "đã giao" mới thay thế thông báo cũ cùng sự kiện.
        var assignedOld = Notice("40", "đã giao", "form-1"); assignedOld.SndHour = "09:00:00";
        var assignedNew = Notice("41", "đã giao", "form-1"); assignedNew.SndHour = "10:30:00";
        var otherEvent = Notice("42", "đã trình", "form-1"); otherEvent.SndHour = "11:00:00";
        var otherPeriod = Notice("43", "đã giao", "form-1"); otherPeriod.TimeName = "Quý 2/2026"; otherPeriod.SndHour = "11:30:00";
        var batch = new[] { assignedOld, assignedNew, otherEvent, otherPeriod };
        var superseded = VSR.Helpers.NotificationIdentity.OlderUnreadIds(batch);
        Check(superseded.SetEquals(new[] { "40" }), "Only the older repeat of the same event may be superseded, got: " + string.Join(",", superseded));
        Check(VSR.Helpers.NotificationIdentity.LatestUnread(batch).Select(n => n.MsgIdString).OrderBy(x => x).SequenceEqual(new[] { "41", "42", "43" }),
            "Badges and lists must show only the newest repeat plus the other events/periods");
        assignedOld.SndHour = "12:00:00"; // gửi lại muộn hơn thì bản này mới là bản hiện hành
        Check(VSR.Helpers.NotificationIdentity.OlderUnreadIds(batch).SetEquals(new[] { "41" }), "Supersession must follow send time, not list order");
        assignedOld.MsgStatus = "2";
        Check(VSR.Helpers.NotificationIdentity.OlderUnreadIds(batch).Count == 0, "Read notices must never be touched by supersession");
        Console.WriteLine("PASS: A re-sent assignment supersedes the older notice of the same report/period/event only");
    }

    private static async Task WebSubmissionCleanupAsync(AuthSession session)
    {
        var service = new Fake { ReturnedMarkCount = 0 };
        var reports = new List<ReportItem>();
        for (var i = 1; i <= 10; i++)
        {
            // IOC exposes the original event alongside the report's current state.
            // A user has sent these reports through the web without reading the notices.
            var notice = System.Text.Json.JsonSerializer.Deserialize<NotificationItem>(
                $$"""{"MSG_ID":{{100 + i}},"OBJ_ID":{{i}},"INPUT_GRANT_ID":{{1000 + i}},"OBJ_NAME":"Báo cáo {{i}}","TIME_NAME":"Quý 3/2026","ACTION_NAME":"đã được trình","ACTION":2,"STATE_ID":{{(i % 2 == 0 ? 4 : 3)}},"MSG_STATUS":1}""")!;
            service.Items.Add(notice);
            reports.Add(new ReportItem { ObjId = i.ToString(), InputGrantId = (1000 + i).ToString(),
                ObjName = notice.ObjName!, TimeName = notice.TimeName!, Category = ReportCategoryType.Tracking });
            Check(notice.GetTargetCategoryIndex(session) == 1, "Current report state redirected an old submission notice away from Submit");
        }
        var numericOnly = new NotificationItem { Action = 2, StateId = 4 };
        Check(numericOnly.GetTargetCategoryIndex(session) == 1, "ACTION fallback was overridden by current STATE_ID");
        var current = Notice("200", "đã trình", "still-waiting");
        current.StateId = 2;
        current.Action = 2;
        service.Items.Add(current);
        var center = new NotificationCenterViewModel(service, () => session)
        {
            ReportSnapshotLoader = (_, tab) => Task.FromResult((tab == 1
                ? new List<ReportItem> { new() { ObjId = "still-waiting", TimeName = current.TimeName!, Category = ReportCategoryType.Submit } }
                : reports, ""))
        };
        await center.InitializeForLoginAsync();
        Check(service.Marked.SetEquals(Enumerable.Range(101, 10).Select(i => i.ToString()))
            && center.UnreadNotificationCount == 1 && center.Notifications.Single().MsgIdString == "200",
            "Login failed to clear ten old web-submitted notices or removed the current submission");
        await center.LoadNotificationsListAsync();
        Check(center.UnreadNotificationCount == 1 && await service.FetchUnreadNotificationCountAsync(session) == 1,
            "Server badge restored obsolete notices after cleanup");
        Console.WriteLine("PASS: Login clears ten web-submitted notices despite newer STATE_ID and ambiguous update count");

        service.PersistMark = false;
        service.Items[0].MsgStatus = "1";
        await center.LoadNotificationsListAsync();
        Check(center.UnreadNotificationCount == 2 && center.Notifications.Any(n => n.MsgIdString == "101")
            && center.NotificationStatusMessage.Contains("Chưa dọn"), "An unpersisted server write was silently hidden locally");
        service.Error = "offline";
        await center.LoadNotificationsListAsync();
        Check(center.UnreadNotificationCount == 2 && center.NotificationStatusMessage.Contains("offline"),
            "Cleanup write errors were hidden by the successful load message");
        Console.WriteLine("PASS: Cleanup verifies server persistence and preserves notices with a visible error on failure");

        var countFetches = service.CountFetches;
        center.SelectedNotificationFilterIndex = 1;
        await center.LoadNotificationsListAsync();
        Check(center.UnreadNotifications.Count == 2 && center.UnreadNotificationCount == 2,
            "Viewing read history discarded unread memory or its badge");
        service.Error = "";
        service.PersistMark = true;
        center.SelectedNotificationFilterIndex = 0;
        Check(center.UnreadNotificationCount == 1 && center.ReadNotifications.Count == 0
            && service.CountFetches == countFetches, "Read history or count queries changed the verified unread badge");
        Console.WriteLine("PASS: Read history preserves unread memory; returning unread releases history and refreshes verified badges without count queries");

        foreach (var response in new[] { "{\"error_code\":2}", "<html>login.jsp</html>", "null", "{\"result\":-1}" })
        {
            await using var server = new OrganizationServiceTests.LocalRestServer(200, response);
            var httpSession = new AuthSession { CookieString = "fake", Uuid = "fake", ApiUrl = server.Url };
            var (_, error) = await new NotificationService().MarkNotificationsAsReadAsync(httpSession, new[] { "101" });
            Check(error.Length > 0, "HTTP 200 error/invalid response was accepted as a successful notification update");
        }
        Console.WriteLine("PASS: Real notification write rejects HTTP 200 session errors and invalid update responses");
    }
    private static NotificationItem Notice(string id, string action, string obj) => new()
    {
        MsgId = id, ObjId = obj, ObjName = obj, MsgStatus = "1", ActionName = action,
        TimeName = "Quý 1/2026", OrgName = "Đơn vị A", SndDt = "30/09/2026"
    };
    private static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
    private sealed class Fake : NotificationService
    {
        public List<NotificationItem> Items = new();
        public HashSet<string> Marked = new();
        public int Fetches;
        public string Error = "";
        public int? ReturnedMarkCount;
        public bool PersistMark = true;
        public int CountFetches;
        public override Task<(List<NotificationItem> Items, int UnreadCount, string ErrorMessage)> FetchNotificationsAsync(
            AuthSession session, string readType = "1", string dateFrom = "", string dateTo = "", string orgFilter = "-1", string userFilter = "-1")
        {
            Fetches++;
            return Task.FromResult((Items.Where(n => readType == "1" ? n.IsUnread : !n.IsUnread).ToList(), Items.Count(n => n.IsUnread), ""));
        }
        public override Task<(int UpdatedCount, string ErrorMessage)> MarkNotificationsAsReadAsync(AuthSession session, IEnumerable<string> ids)
        {
            var list = ids.ToList();
            if (Error != "") return Task.FromResult((0, Error));
            Marked.UnionWith(list);
            if (PersistMark)
                foreach (var n in Items.Where(n => list.Contains(n.MsgIdString))) n.MsgStatus = "2";
            return Task.FromResult((ReturnedMarkCount ?? list.Count, ""));
        }
        public override Task<int> FetchUnreadNotificationCountAsync(AuthSession session)
        {
            CountFetches++;
            return Task.FromResult(Items.Count(n => n.IsUnread));
        }
        public override Task<(bool Success, string ErrorMessage)> SyncNotificationsAsync(AuthSession session) => Task.FromResult((true, ""));
    }
}
