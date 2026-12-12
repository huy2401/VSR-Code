using System.Text.Json;
using VSR.Models;
using VSR.Services;
using VSR.ViewModels;

internal static class NotificationReloadTests
{
    private static void Check(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }

    private static AuthSession Session(string? url = null) => new()
    {
        CookieString = "fake", Uuid = "fake", Username = "hatinh.adm1",
        OrgId = "123", UserId = "321", ApiUrl = url ?? "http://127.0.0.1:1/ioc/RestService"
    };

    private static NotificationItem Notice(string id, string action = "đã gửi báo cáo") => new()
    {
        MsgId = id, ObjId = id, InputGrantId = id, ObjName = "Báo cáo " + id,
        TimeName = "Quý 3/2026", MsgStatus = "1", ActionName = action,
        StateId = 4, OrgName = "Đơn vị A"
    };

    private static ReportItem Report(string id, int state, int correction = 0) => new()
    {
        ObjId = id, InputGrantId = id, ObjName = "Báo cáo " + id, TimeName = "Quý 3/2026",
        Category = ReportCategoryType.Approval, StateId = state, Status = state.ToString(), CorrectionReq = correction
    };

    public static async Task RunAsync()
    {
        await ApprovedReportsAreReadAsync();
        await NotificationsWaitForReportsAsync();
        await BackgroundRefreshesAreCoalescedAsync();
        await OldSessionCannotPublishAsync();
        await ReloadRunsInParallelAsync();
        await SlowNotificationsDoNotBlockReportsAsync();
        await ReportSnapshotReuseAsync();
        await SupersededSnapshotIsNotReusedAsync();
        await MarkReadDoesNotCountTwiceAsync();
        await ReportLoadingAlwaysFinishesAsync();
    }

    private static async Task ReportLoadingAlwaysFinishesAsync()
    {
        foreach (var cancel in new[] { true, false })
        {
            var requested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            await using var server = new OrganizationServiceTests.LocalRestServer(200, _ =>
            {
                requested.TrySetResult();
                release.Task.WaitAsync(TimeSpan.FromSeconds(8)).GetAwaiter().GetResult();
                return "{\"result\":[]}";
            });
            var main = new MainViewModel(new Fake()) { Session = Session(server.Url), SelectedNavIndex = 3 };
            using var cancellation = new CancellationTokenSource();
            var load = main.LoadTabReportsAsync(3, cancellation.Token);
            try
            {
                await requested.Task.WaitAsync(TimeSpan.FromSeconds(5));
                Check(main.IsLoadingReports, "Delayed report query did not show loading");
                if (cancel) cancellation.Cancel();
                else { main.SelectedNavIndex = 4; release.TrySetResult(); }
                await load.WaitAsync(TimeSpan.FromSeconds(2));
                Check(!main.IsLoadingReports, "Cancellation/discarded response left report loading forever");
                if (cancel) Check(main.StatusMessage.Contains("hủy"), "Canceled report load has no visible completion message");
            }
            finally { release.TrySetResult(); }
        }

        var firstRequested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondRequested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFirst = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseSecond = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var count = 0;
        await using var overlapServer = new OrganizationServiceTests.LocalRestServer(200, _ =>
        {
            var first = Interlocked.Increment(ref count) == 1;
            (first ? firstRequested : secondRequested).TrySetResult();
            (first ? releaseFirst : releaseSecond).Task.WaitAsync(TimeSpan.FromSeconds(8)).GetAwaiter().GetResult();
            return "{\"result\":[]}";
        });
        var overlapping = new MainViewModel(new Fake()) { Session = Session(overlapServer.Url), SelectedNavIndex = 3 };
        var firstLoad = overlapping.LoadTabReportsAsync(3);
        try
        {
            await firstRequested.Task.WaitAsync(TimeSpan.FromSeconds(5));
            var secondLoad = overlapping.LoadTabReportsAsync(3);
            releaseFirst.TrySetResult();
            await firstLoad.WaitAsync(TimeSpan.FromSeconds(5));
            await secondRequested.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Check(overlapping.IsLoadingReports, "Old request cleared the new request's loading indicator");
            releaseSecond.TrySetResult();
            await secondLoad.WaitAsync(TimeSpan.FromSeconds(5));
            Check(!overlapping.IsLoadingReports, "Latest successful request did not finish loading");

            overlapping.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(MainViewModel.StatusMessage) && overlapping.StatusMessage.StartsWith("Đã tải thành công"))
                    throw new InvalidOperationException("Synthetic presentation error");
            };
            await overlapping.LoadTabReportsAsync(3).WaitAsync(TimeSpan.FromSeconds(5));
            Check(!overlapping.IsLoadingReports && overlapping.StatusMessage.Contains("Synthetic presentation error"), "Presentation exception left loading active or went unreported");
        }
        finally { releaseFirst.TrySetResult(); releaseSecond.TrySetResult(); }
        Console.WriteLine("PASS: Report cancellation, discarded responses and presentation errors release loading; old requests cannot clear a newer load");
    }

    private static async Task ApprovedReportsAreReadAsync()
    {
        var service = new Fake();
        var session = Session();
        var reports = new List<ReportItem>();
        for (var i = 1; i <= 14; i++)
        {
            service.Items.Add(Notice(i.ToString()));
            reports.Add(Report(i.ToString(), 4));
        }
        var center = new NotificationCenterViewModel(service, () => session)
        {
            ReportSnapshotLoader = (_, _) => Task.FromResult((reports, ""))
        };
        await center.LoadNotificationsListAsync();
        Check(service.Marked.Count == 14 && center.UnreadNotificationCount == 0 && center.Notifications.Count == 0,
            "Fourteen already-approved reports retained their submitted notifications");

        service.Items.Add(Notice("20")); reports.Add(Report("20", 3));
        service.Items.Add(Notice("21", "đã có yêu cầu đính chính")); reports.Add(Report("21", 4, 1));
        service.Items.Add(Notice("22", "đã có yêu cầu đính chính")); reports.Add(Report("22", 4));
        service.Items.Add(Notice("23")); reports.Add(Report("23", 4, 1));
        await center.LoadNotificationsListAsync();
        Check(center.Notifications.Select(n => n.MsgIdString).ToHashSet().SetEquals(new[] { "20", "21" })
            && service.Marked.Contains("22") && service.Marked.Contains("23"),
            "Pending approval/correction notifications were confused with resolved events");

        // The catalog snapshot must ignore the UI's approved-history filter.
        var json = JsonSerializer.Serialize(new { result = new[] {
            new { ID = "30", OBJ_ID = "30", OBJ_NAME = "Báo cáo 30", TIME_NAME = "Quý 3/2026", STATE_ID = 4, CORRECTION_REQ = 0 },
            new { ID = "31", OBJ_ID = "31", OBJ_NAME = "Báo cáo 31", TIME_NAME = "Quý 3/2026", STATE_ID = 3, CORRECTION_REQ = 0 },
            new { ID = "32", OBJ_ID = "32", OBJ_NAME = "Báo cáo 32", TIME_NAME = "Quý 3/2026", STATE_ID = 4, CORRECTION_REQ = 1 }
        }});
        await using var server = new OrganizationServiceTests.LocalRestServer(200, json);
        var main = new MainViewModel(new Fake()) { Session = Session(server.Url), SelectedNavIndex = 3 };
        main.SelectedStatusFilter = "Báo cáo đã được duyệt";
        var snapshot = await main.LoadNotificationReportSnapshotAsync(main.Session!, 3);
        Check(snapshot.Error == "" && snapshot.Reports.Select(r => r.InputGrantId).ToHashSet().SetEquals(new[] { "31", "32" }),
            "Notification snapshot included approved history or inherited the UI status filter");
        Console.WriteLine("PASS: Fourteen approved notices clear; pending approvals/corrections survive independently of UI filters");
    }

    private static async Task NotificationsWaitForReportsAsync()
    {
        var service = new Fake(); service.Items.Add(Notice("1"));
        var session = Session();
        var center = new NotificationCenterViewModel(service, () => session) { UnreadNotificationCount = 7 };
        var firstReport = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var latestReport = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        center.SetReportLoadTask(firstReport.Task);
        var load = center.LoadNotificationsListAsync();
        Check(service.UnreadFetches == 1 && !load.IsCompleted && center.Notifications.Count == 0
            && center.UnreadNotificationCount == 7, "Fast notifications published before report loading finished");
        center.SetReportLoadTask(latestReport.Task);
        firstReport.SetResult();
        await Task.WhenAny(load, Task.Delay(40));
        Check(!load.IsCompleted, "Notification flow waited only for a superseded report load");
        latestReport.SetResult();
        await load.WaitAsync(TimeSpan.FromSeconds(5));
        Check(service.UnreadFetches == 1 && center.Notifications.Count == 1 && center.UnreadNotificationCount == 1,
            "Notification results were re-fetched instead of reused after the report wait");
        Console.WriteLine("PASS: Notifications reuse fetched results and wait for the latest report load before publishing badges");
    }

    private static async Task BackgroundRefreshesAreCoalescedAsync()
    {
        var service = new Fake(); var session = Session();
        var fetched = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        service.BeforeUnreadFetch = async () => { fetched.TrySetResult(); await release.Task; };
        var center = new NotificationCenterViewModel(service, () => session);
        center.RefreshInBackground();
        await fetched.Task.WaitAsync(TimeSpan.FromSeconds(5));
        for (var i = 0; i < 20; i++) center.RefreshInBackground(forceReload: i == 5);
        release.SetResult();
        await center.BackgroundRefreshTask.WaitAsync(TimeSpan.FromSeconds(5));
        Check(service.UnreadFetches == 2 && service.MaxConcurrentFetches == 1 && service.Syncs == 1,
            "Repeated background refreshes overlapped or lost the requested IOC sync");
        Console.WriteLine("PASS: Twenty queued refreshes collapse to one follow-up without overlapping notification fetches");
    }

    private static async Task OldSessionCannotPublishAsync()
    {
        var service = new Fake(); var session = Session();
        var fetched = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        service.BeforeUnreadFetch = async () => { fetched.TrySetResult(); await release.Task; };
        var center = new NotificationCenterViewModel(service, () => session);
        center.RefreshInBackground();
        await fetched.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var oldWorker = center.BackgroundRefreshTask;
        session = Session(); center.Reset();
        service.BeforeUnreadFetch = null; service.Items.Add(Notice("new-session"));
        center.RefreshInBackground();
        await center.BackgroundRefreshTask.WaitAsync(TimeSpan.FromSeconds(5));
        release.SetResult(); await oldWorker.WaitAsync(TimeSpan.FromSeconds(5));
        Check(center.Notifications.Single().MsgIdString == "new-session" && center.UnreadNotificationCount == 1,
            "Old-session background work replaced the current account's badge/list");
        Console.WriteLine("PASS: Reset starts the new account's worker immediately and rejects old-session results");
    }

    private static async Task ReloadRunsInParallelAsync()
    {
        var reportRequested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseReport = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var noticeFetched = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var approvalQueries = 0;
        var json = "{\"result\":[{\"ID\":\"1\",\"OBJ_ID\":\"1\",\"OBJ_NAME\":\"Báo cáo 1\",\"TIME_NAME\":\"Quý 3/2026\",\"STATE_ID\":3}]}";
        await using var server = new OrganizationServiceTests.LocalRestServer(200, body =>
        {
            if (!body.Contains("FNC010_S20")) return "{\"result\":[]}";
            Interlocked.Increment(ref approvalQueries);
            reportRequested.TrySetResult();
            releaseReport.Task.WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
            return json;
        });
        var service = new Fake(); service.Items.Add(Notice("1"));
        service.BeforeUnreadFetch = () => { noticeFetched.TrySetResult(); return Task.CompletedTask; };
        var main = new MainViewModel(service) { Session = Session(server.Url), SelectedNavIndex = 3 };
        main.NotificationCenter.ReportSnapshotLoader = main.LoadNotificationReportSnapshotAsync;
        var changedWhileLoading = false;
        main.NotificationCenter.Changed += () => changedWhileLoading |= main.IsLoadingReports;
        var reload = main.RefreshCurrentTabAsync();
        try
        {
            await Task.WhenAll(reportRequested.Task, noticeFetched.Task).WaitAsync(TimeSpan.FromSeconds(5));
            Check(!reload.IsCompleted && main.IsLoadingReports && main.NotificationCenter.Notifications.Count == 0,
                "Reload did not fetch notifications concurrently with the report query");
        }
        finally { releaseReport.TrySetResult(); }
        await reload.WaitAsync(TimeSpan.FromSeconds(5));
        await main.NotificationCenter.BackgroundRefreshTask.WaitAsync(TimeSpan.FromSeconds(5));
        Check(!changedWhileLoading && service.UnreadFetches == 1 && main.ApprovalNotificationCount == 1
            && main.ReportList.FilteredReports.Any(r => r.IsChildRow && r.IsChildNew),
            "New badges were lost or applied before the report rows were loaded");
        Check(approvalQueries == 1, "Notification reconciliation repeated the current tab's report query");
        Console.WriteLine("PASS: Reload fetches reports/notifications concurrently and applies new row badges after reports complete");
    }

    private static async Task SlowNotificationsDoNotBlockReportsAsync()
    {
        await using var server = new OrganizationServiceTests.LocalRestServer(200, "{\"result\":[]}");
        var service = new Fake();
        var fetched = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        service.BeforeUnreadFetch = async () => { fetched.TrySetResult(); await release.Task; };
        var main = new MainViewModel(service) { Session = Session(server.Url), SelectedNavIndex = 5 };
        var reload = main.RefreshCurrentTabAsync();
        try
        {
            await fetched.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await reload.WaitAsync(TimeSpan.FromSeconds(5));
            Check(!main.IsLoadingReports && !main.NotificationCenter.BackgroundRefreshTask.IsCompleted,
                "Slow notifications kept report loading busy or delayed Reload completion");
        }
        finally { release.TrySetResult(); }
        await main.NotificationCenter.BackgroundRefreshTask.WaitAsync(TimeSpan.FromSeconds(5));
        Console.WriteLine("PASS: Slow notification APIs do not block report loading or Reload completion");
    }

    private static string ApprovalRows(int state) =>
        $$"""{"result":[{"ID":"1","OBJ_ID":"1","OBJ_NAME":"Báo cáo 1","TIME_NAME":"Quý 3/2026","STATE_ID":{{state}}}]}""";

    private static async Task ReportSnapshotReuseAsync()
    {
        foreach (var status in new[] { 200, 503 })
        {
            var approvalQueries = 0; var inputQueries = 0;
            await using var server = new OrganizationServiceTests.LocalRestServer(body =>
            {
                if (body.Contains("FNC010_S20"))
                {
                    Interlocked.Increment(ref approvalQueries);
                    return (status, status == 200 ? ApprovalRows(3) : "unavailable");
                }
                if (body.Contains("FNC002_S107_1")) Interlocked.Increment(ref inputQueries);
                return (200, "{\"result\":[]}");
            });
            var service = new Fake(); service.Items.Add(Notice("1"));
            if (status == 200) service.Items.Add(Notice("2", "đã giao báo cáo"));
            var main = new MainViewModel(service)
            {
                Session = Session(server.Url), SelectedNavIndex = 3, SearchKeyword = "no-matching-report"
            };
            main.NotificationCenter.ReportSnapshotLoader = main.LoadNotificationReportSnapshotAsync;
            var counterUpdates = 0;
            main.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(MainViewModel.FilteredCount)) counterUpdates++; };
            await main.SwitchTabAndReloadAsync(3).WaitAsync(TimeSpan.FromSeconds(5));
            await main.NotificationCenter.BackgroundRefreshTask.WaitAsync(TimeSpan.FromSeconds(5));
            Check(approvalQueries == 1 && main.NotificationCenter.UnreadNotificationCount == 1
                && main.ReportList.FilteredReports.Count == 0 && counterUpdates == 2,
                "Reload repeated its catalog query, used filtered UI rows or notified counters twice");
            Check(service.CountFetches == 0, "Unread-list refresh performed an extra badge-count query");
            if (status == 200)
            {
                Check(inputQueries == 1 && service.Marked.SetEquals(new[] { "2" }),
                    "Snapshot reuse skipped querying another category or removed the hidden pending report");
                await main.NotificationCenter.LoadNotificationsListAsync();
                Check(approvalQueries == 2, "Manual notification refresh reused an old Reload snapshot");
                await main.SwitchTabAndReloadAsync(3);
                await main.NotificationCenter.BackgroundRefreshTask.WaitAsync(TimeSpan.FromSeconds(5));
                Check(approvalQueries == 3, "A new Reload reused the previous reload's report query");
            }
            else Check(service.Marked.Count == 0 && main.NotificationCenter.NotificationStatusMessage.Contains("Chưa dọn"),
                "A reused failed query became successful empty data and marked notifications read");
        }
        Console.WriteLine("PASS: Snapshot reuse is scoped to the current Reload, preserves errors/full data and queries other categories freshly");
    }

    private static async Task SupersededSnapshotIsNotReusedAsync()
    {
        var state = 3; var queries = 0;
        await using var server = new OrganizationServiceTests.LocalRestServer(200, _ =>
        {
            Interlocked.Increment(ref queries);
            return ApprovalRows(Volatile.Read(ref state));
        });
        var service = new Fake(); service.Items.Add(Notice("1"));
        var fetched = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        service.BeforeUnreadFetch = async () => { fetched.TrySetResult(); await release.Task; };
        var main = new MainViewModel(service) { Session = Session(server.Url), SelectedNavIndex = 3 };
        main.NotificationCenter.ReportSnapshotLoader = main.LoadNotificationReportSnapshotAsync;
        try
        {
            await main.SwitchTabAndReloadAsync(3).WaitAsync(TimeSpan.FromSeconds(5));
            await fetched.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Volatile.Write(ref state, 4);
            await main.LoadTabReportsAsync(3).WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally { release.TrySetResult(); }
        await main.NotificationCenter.BackgroundRefreshTask.WaitAsync(TimeSpan.FromSeconds(5));
        Check(queries == 3 && service.Marked.Contains("1") && main.NotificationCenter.UnreadNotificationCount == 0,
            "A superseded Reload's pending snapshot retained a notification for an already-approved report");
        Console.WriteLine("PASS: A superseded report query cannot be reused to retain obsolete notifications");
    }

    private static async Task MarkReadDoesNotCountTwiceAsync()
    {
        var session = Session();
        var service = new Fake(); service.Items.Add(Notice("1"));
        var center = new NotificationCenterViewModel(service, () => session) { UnreadNotificationCount = 1 };
        await center.MarkReadAsync(new[] { "1" });
        Check(service.CountFetches == 0 && service.UnreadFetches == 1 && center.UnreadNotificationCount == 0,
            "MarkRead fetched unread data twice instead of deriving the badge from its list refresh");
        service = new Fake(); service.Items.Add(Notice("1"));
        center = new NotificationCenterViewModel(service, () => session) { UnreadNotificationCount = 1 };
        await center.MarkNotificationsAsReadForReportAsync(Report("1", 3));
        await center.BackgroundRefreshTask.WaitAsync(TimeSpan.FromSeconds(5));
        Check(service.CountFetches == 0 && service.UnreadFetches == 2 && center.UnreadNotificationCount == 0,
            "Report interaction fetched an extra badge count in addition to lookup and verified list refresh");
        Console.WriteLine("PASS: Reading notices refreshes verified badges without an extra count API request");
    }

    private sealed class Fake : NotificationService
    {
        public List<NotificationItem> Items = new();
        public HashSet<string> Marked = new();
        public Func<Task>? BeforeUnreadFetch;
        public int UnreadFetches, MaxConcurrentFetches, Syncs, CountFetches;
        private int _activeFetches;
        public override async Task<(List<NotificationItem> Items, int UnreadCount, string ErrorMessage)> FetchNotificationsAsync(
            AuthSession session, string readType = "1", string dateFrom = "", string dateTo = "", string orgFilter = "-1", string userFilter = "-1")
        {
            var active = Interlocked.Increment(ref _activeFetches);
            MaxConcurrentFetches = Math.Max(MaxConcurrentFetches, active);
            try
            {
                if (readType == "1")
                {
                    UnreadFetches++;
                    if (BeforeUnreadFetch is { } before) await before();
                }
                return (Items.Where(n => readType == "1" ? n.IsUnread : !n.IsUnread).ToList(), Items.Count(n => n.IsUnread), "");
            }
            finally { Interlocked.Decrement(ref _activeFetches); }
        }
        public override Task<(int UpdatedCount, string ErrorMessage)> MarkNotificationsAsReadAsync(AuthSession session, IEnumerable<string> ids)
        {
            var list = ids.ToList(); Marked.UnionWith(list);
            foreach (var item in Items.Where(n => Marked.Contains(n.MsgIdString))) item.MsgStatus = "2";
            return Task.FromResult((list.Count, ""));
        }
        public override Task<int> FetchUnreadNotificationCountAsync(AuthSession session)
        { CountFetches++; return Task.FromResult(Items.Count(n => n.IsUnread)); }
        public override Task<(bool Success, string ErrorMessage)> SyncNotificationsAsync(AuthSession session)
        { Syncs++; return Task.FromResult((true, "")); }
    }
}
