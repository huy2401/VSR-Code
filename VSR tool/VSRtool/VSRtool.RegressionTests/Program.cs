using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using VSRtool.Models;
using VSRtool.Services;
using VSRtool.ViewModels;

ConfigReloadTests.Run();
await CheckViewModelAsync();
await CheckAssignmentGroupsAsync();
await RevokeRecipientTests.RunAsync();
await CheckApiAsync();
await ScopedAssigneeTests.RunAsync();
Console.WriteLine("PASS: All assignment, revoke, save/write DB, and scoped configuration regression checks.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static AuthSession Session(string? apiUrl = null) => new()
{
    OrgId = "100", UserId = "200", TenantId = "85", Uuid = "test-session",
    CookieString = "session=test", ApiUrl = apiUrl ?? "http://127.0.0.1:1/"
};

static OrgItem Org(string id, string name, bool selected = false) => new()
{
    OrgId = id, OrgName = name, IsSelected = selected
};

static async Task CheckViewModelAsync()
{
    var api = new DeferredApi();
    var vm = new AssignReportViewModel(api);
    var session = Session();
    var firstReport = new ReportItem { ObjId = "501", ObjCode = "CTKTXH_NGAY", SubmitType = "5" };
    var secondReport = new ReportItem { ObjId = "502", ObjCode = "OTHER", SubmitType = "2" };
    var sharedOrgs = new List<OrgItem>
    {
        Org("300", "Sở Nông nghiệp và Môi trường"), Org("100", "Tỉnh Hà Tĩnh"), Org("101", "Đơn vị B")
    };
    vm.SetSharedData(session, [firstReport, secondReport], sharedOrgs);
    Check(api.Requests.Count == 1 && api.Requests[0].AssignOrgId == "100", "Initialize must request the account's assigning unit once.");
    Check(vm.IsLoadingOrganizations && !vm.CanStartAssign && vm.Organizations.Count == 0, "Recipients must be empty and assignment disabled during loading.");
    api.Requests[0].Complete([Org("11", "/Tỉnh Hà Tĩnh/Văn phòng UBND tỉnh"), Org("12", "Đơn vị đã giao", true)]);
    await vm.RecipientOrganizationsLoadTask;
    Check(vm.Organizations.Count == 2 && vm.Organizations.All(o => o.IsSelected), "Apply config defaults and API selections only to returned recipients.");
    Check(vm.AssignOrganizations.Count == 3 && sharedOrgs.All(o => !o.IsSelected), "Recipient state must not modify the shared or assigning-unit lists.");
    Check(vm.CanStartAssign, "Enable assignment after loading succeeds.");
    Console.WriteLine("PASS: Initial scope, default assignees, and shared-data isolation.");

    var oldRecipient = vm.Organizations[0];
    vm.SelectedAssignOrg = vm.AssignOrganizations.Single(o => o.OrgId == "101");
    var switchTask = vm.RecipientOrganizationsLoadTask;
    Check(api.Requests[1].AssignOrgId == "101" && ReferenceEquals(api.Requests[1].Session, session), "Switching units must use the chosen OrgId with the existing session.");
    Check(vm.Organizations.Count == 0 && !vm.CanStartAssign, "Clear previous recipients immediately when changing units.");
    api.Requests[1].Complete([Org("21", "Đơn vị nhận B"), Org("21", "Đơn vị nhận B", true)]);
    await switchTask;
    Check(vm.Organizations.Count == 1 && vm.Organizations[0].IsSelected, "Deduplicate recipients and preserve API selection.");
    var selectedText = vm.SelectedOrgsText;
    oldRecipient.IsSelected = false;
    Check(vm.SelectedOrgsText == selectedText, "Detached recipients must not change the current selected-unit text.");
    Console.WriteLine("PASS: Switching assigning units replaces recipients without carrying old selections.");

    vm.SelectedAssignOrg = vm.AssignOrganizations.Single(o => o.OrgId == "100");
    var oldTask = vm.RecipientOrganizationsLoadTask;
    var oldRequest = api.Requests[^1];
    vm.SelectedAssignOrg = vm.AssignOrganizations.Single(o => o.OrgId == "101");
    var latestTask = vm.RecipientOrganizationsLoadTask;
    var latestRequest = api.Requests[^1];
    Check(oldRequest.Token.IsCancellationRequested, "A new unit selection must cancel the older request.");
    latestRequest.Complete([Org("22", "Kết quả mới nhất")]);
    await latestTask;
    oldRequest.Complete([Org("99", "Kết quả cũ", true)]); // Simulate a server ignoring cancellation.
    await oldTask;
    Check(vm.Organizations.Single().OrgId == "22" && vm.CanStartAssign, "A late response must not overwrite the latest list or loading state.");

    vm.SelectedReport = firstReport;
    vm.SelectedAssignOrg = vm.AssignOrganizations.Single(o => o.OrgId == "100");
    oldTask = vm.RecipientOrganizationsLoadTask;
    oldRequest = api.Requests[^1];
    vm.SelectedReport = secondReport;
    latestTask = vm.RecipientOrganizationsLoadTask;
    latestRequest = api.Requests[^1];
    Check(oldRequest.Token.IsCancellationRequested && latestRequest.ReportId == "502", "A report change must reload and cancel the previous report request.");
    latestRequest.Complete([Org("31", "Đơn vị biểu mẫu mới")]);
    await latestTask;
    oldRequest.Complete([Org("98", "Đơn vị biểu mẫu cũ", true)]);
    await oldTask;
    Check(vm.Organizations.Single().OrgId == "31" && !vm.Organizations[0].IsSelected, "Old report selections must not leak into the new report.");
    Console.WriteLine("PASS: Out-of-order responses for both unit and report changes.");

    vm.SelectedAssignOrg = vm.AssignOrganizations.Single(o => o.OrgId == "101");
    api.Requests[^1].Fail(new HttpRequestException("Simulated failure"));
    await vm.RecipientOrganizationsLoadTask;
    Check(!vm.IsLoadingOrganizations && !vm.CanStartAssign && vm.Organizations.Count == 0, "A failed load must keep assignment disabled and remove stale units.");
    Check(vm.LogText.Contains("Simulated failure"), "Load errors must be visible in the log.");
    vm.SelectedAssignOrg = vm.AssignOrganizations.Single(o => o.OrgId == "100");
    api.Requests[^1].Complete([]);
    await vm.RecipientOrganizationsLoadTask;
    Check(vm.Organizations.Count == 0 && !vm.CanStartAssign && vm.RecipientStatusText.Contains("Không có đơn vị nhận"), "An empty result must disable assignment and not fall back to provincial units.");
    vm.SelectedReport = null;
    await vm.RecipientOrganizationsLoadTask;
    Check(!vm.CanStartAssign && !vm.IsLoadingOrganizations, "Missing selection must disable assignment.");
    Console.WriteLine("PASS: Error, empty-result, and missing-selection states.");

    await using var server = new LocalRestServer(_ => (200, "{\"result\":\"[{\\\"MSG_CODE\\\":\\\"1\\\"}]\"}"));
    session.ApiUrl = server.Url;
    vm.SelectedReport = secondReport;
    api.Requests[^1].Complete([Org("41", "Alpha", true), Org("42", "Beta", true)]);
    await vm.RecipientOrganizationsLoadTask;
    vm.OrgSearchText = "Alpha";
    Check(vm.Organizations.Count == 1 && vm.SelectedOrgsText.Contains("Beta"), "Search must not discard hidden selections.");
    await vm.StartAssignAsync().WaitAsync(TimeSpan.FromSeconds(5));
    Check(server.Requests.Count == 1, $"Expected one local assignment request. Log:\n{vm.LogText}");
    var assignment = server.Requests.Single();
    Check(assignment.GetProperty("params")[0].GetString() == "FNC001_P15H", "Expected an assignment request to the local test server.");
    using var assignmentBody = JsonDocument.Parse(assignment.GetProperty("params")[1].GetString()!.Split('$')[0]);
    var body = assignmentBody.RootElement;
    Check(body.GetProperty("ASSIGN_ORG").GetString() == "100", "Assignment must use the selected assigning unit.");
    Check(body.GetProperty("ORG").EnumerateArray().Select(o => o.GetProperty("KEY").GetString()).Order().SequenceEqual(new[] { "41", "42" }), "Assignment must include all selected recipients even when search hides one.");
    Console.WriteLine("PASS: Search preserves selected recipients in the actual assignment payload (local server only).");
}

static async Task CheckAssignmentGroupsAsync()
{
    var api = new DeferredApi();
    var vm = new AssignReportViewModel(api) { MonthYear = 2026, MonthFrom = 1, MonthTo = 1 };
    var cancelNext = false;
    var failNext = false;
    await using var server = new LocalRestServer(_ =>
    {
        if (cancelNext)
        {
            cancelNext = false;
            vm.CancelAssign();
        }
        if (failNext)
        {
            failNext = false;
            return (403, "Denied");
        }
        return (200, "{\"result\":\"[{\\\"MSG_CODE\\\":\\\"1\\\"}]\"}");
    });
    vm.SetSharedData(Session(server.Url), [new ReportItem { ObjId = "503", ObjCode = "OTHER", SubmitType = "2" }], [Org("100", "Tỉnh Hà Tĩnh")]);
    api.Requests.Single().Complete([Org("41", "Alpha"), Org("42", "Beta"), Org("43", "Gamma"), Org("44", "Unchecked"), Org("45", "Delta")]);
    await vm.RecipientOrganizationsLoadTask;
    var units = vm.Organizations.ToDictionary(o => o.OrgId);
    Check(units.Values.All(o => o.AssignmentReportType == OrgItem.DataEntryReportType), "All new recipient rows must default to data entry.");
    Check(units["41"].AssignmentReportTypes.SequenceEqual(new[] { "Nhập liệu", "Tổng hợp cha con" }), "Each row must expose exactly the two requested report types.");
    units["42"].IsSelected = true;
    units["42"].AssignmentReportType = OrgItem.ParentChildReportType;
    units["42"].IsSelected = false;
    units["42"].IsSelected = true;
    Check(units["42"].AssignmentReportType == OrgItem.DataEntryReportType, "Rechecking a recipient must reset it to data entry.");
    units["42"].AssignmentReportType = OrgItem.ParentChildReportType;
    vm.SelectAllOrgs();
    Check(units["42"].AssignmentReportType == OrgItem.ParentChildReportType && units["43"].AssignmentReportType == OrgItem.DataEntryReportType, "Select all must preserve already selected types and default newly selected rows to data entry.");
    units["43"].AssignmentReportType = OrgItem.ParentChildReportType;
    units["44"].IsSelected = false;
    units["44"].AssignmentReportType = OrgItem.ParentChildReportType;
    vm.OrgSearchText = "Alpha";
    await vm.StartAssignAsync().WaitAsync(TimeSpan.FromSeconds(5));
    Check(server.Requests.Count == 2, "Mixed report types must send exactly two requests for one period.");
    CheckGroup(server.Requests[0], "1", ["41", "45"]);
    CheckGroup(server.Requests[1], "3", ["42", "43"]);
    Console.WriteLine("PASS: Row defaults, rechecking, select-all, and grouped payloads include hidden selected units and exclude unchecked units.");

    server.Requests.Clear();
    vm.MonthTo = 2;
    await vm.StartAssignAsync().WaitAsync(TimeSpan.FromSeconds(5));
    Check(server.Requests.Count == 4, "Two periods with both types must send one request per group per period.");
    foreach (var request in server.Requests.Take(2)) CheckGroup(request, "1", ["41", "45"]);
    foreach (var request in server.Requests.Skip(2)) CheckGroup(request, "3", ["42", "43"]);
    vm.MonthTo = 1;
    foreach (var type in new[] { OrgItem.DataEntryReportType, OrgItem.ParentChildReportType })
    {
        foreach (var unit in units.Values.Where(o => o.IsSelected)) unit.AssignmentReportType = type;
        server.Requests.Clear();
        await vm.StartAssignAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Check(server.Requests.Count == 1, "A single nonempty group must send one request and skip the empty group.");
        CheckGroup(server.Requests.Single(), type == OrgItem.DataEntryReportType ? "1" : "3", ["41", "42", "43", "45"]);
    }
    foreach (var unit in units.Values) unit.IsSelected = false;
    server.Requests.Clear();
    await vm.StartAssignAsync();
    Check(server.Requests.Count == 0 && !vm.IsRunning, "No selected recipients must not send any requests.");
    Console.WriteLine("PASS: Multiple periods, single-type groups, and no selected units.");

    units["41"].IsSelected = true;
    units["42"].IsSelected = true;
    units["42"].AssignmentReportType = OrgItem.ParentChildReportType;
    cancelNext = true;
    await vm.StartAssignAsync().WaitAsync(TimeSpan.FromSeconds(5));
    Check(server.Requests.Count == 1 && !vm.IsRunning, "Cancellation after the first group must prevent the second group from being sent.");
    server.Requests.Clear();
    vm.ClearLog();
    failNext = true;
    await vm.StartAssignAsync().WaitAsync(TimeSpan.FromSeconds(5));
    Check(server.Requests.Count == 2 && vm.LogText.Contains("Tổng các nhóm: Gửi 2, Thành công 1, Thất bại 1."), "A failed group must be counted and the other group must still run.");
    Console.WriteLine("PASS: Cancellation across groups and combined success/failure counts.");
}

static void CheckGroup(JsonElement request, string typeId, string[] expectedOrgIds)
{
    Check(request.GetProperty("params")[0].GetString() == "FNC001_P15H", "Expected the assignment API.");
    var parts = request.GetProperty("params")[1].GetString()!.Split('$');
    Check(parts.Length == 3 && parts[1] == "200" && parts[2] == typeId, "The group must use the correct report-type and user IDs.");
    using var doc = JsonDocument.Parse(parts[0]);
    var body = doc.RootElement;
    Check(body.GetProperty("ASSIGN_ORG").GetString() == "100" && body.GetProperty("OBJ_ID")[0].GetProperty("OBJ_ID").GetString() == "503", "Both groups must use the chosen assigning unit and report.");
    Check(body.GetProperty("ORG").EnumerateArray().Select(o => o.GetProperty("KEY").GetString()).Order().SequenceEqual(expectedOrgIds.Order()), "The group must contain all and only its selected recipients.");
}

static async Task CheckApiAsync()
{
    await using var server = new LocalRestServer(request =>
    {
        var type = request.GetProperty("options")[1].GetProperty("value").GetString();
        var rows = type == "-1"
            ? "[{\"KEY\":\"61.0\",\"TITLE\":\"Unit A\",\"IS_SEND\":1},{\"ORG_ID\":62,\"ORG_NAME\":\"Unit B\"}]"
            : "[{\"ORG_ID\":61,\"ORG_NAME\":\"Unit A\",\"IS_SEND\":0}]";
        return (200, JsonSerializer.Serialize(new { result = rows }));
    });
    var session = Session(server.Url);
    var api = new ApiService();
    var units = await api.FetchOrganizationsForReportAsync(session, "501", "101").WaitAsync(TimeSpan.FromSeconds(5));
    Check(units.Count == 2 && units.Single(o => o.OrgId == "61").IsSelected, "API must normalize and deduplicate IDs and merge IS_SEND across types.");
    Check(server.Requests.Count == 7 && server.Requests.All(r =>
        r.GetProperty("options")[0].GetProperty("value").GetString() == "101"
        && r.GetProperty("options")[3].GetProperty("value").GetString() == "501"
        && r.GetProperty("uuid").GetString() == session.Uuid), "Every recipient query must use the chosen unit, report, and current session.");
    Check(session.OrgId == "100", "Queries must not mutate the authenticated unit.");
    await api.FetchOrganizationsForReportAsync(session, "501");
    Check(server.Requests.Skip(7).All(r => r.GetProperty("options")[0].GetProperty("value").GetString() == "100"), "Other tabs must retain their account-based API behavior.");
    using var cancelled = new CancellationTokenSource();
    cancelled.Cancel();
    await ExpectFailureAsync<OperationCanceledException>(() => api.FetchOrganizationsForReportAsync(session, "501", "101", cancelled.Token));
    Check(server.Requests.Count == 14, "Cancelled loads must not send requests.");
    Console.WriteLine("PASS: Actual API payloads, all-type query, deduplication, cancellation, and legacy callers.");

    foreach (var response in new[] { (403, "Denied"), (200, "<html>Login</html>"), (200, "not-json"), (200, "{\"error\":\"Expired session\"}") })
    {
        await using var failingServer = new LocalRestServer(_ => response);
        var failed = false;
        try { await api.FetchOrganizationsForReportAsync(Session(failingServer.Url), "501", "101"); }
        catch (Exception) { failed = true; }
        Check(failed, "An invalid/failed API response must surface as a load error.");
    }
    Console.WriteLine("PASS: HTTP errors, expired-session HTML, malformed JSON, and error envelopes.");
}

static async Task ExpectFailureAsync<T>(Func<Task<List<OrgItem>>> action) where T : Exception
{
    try { await action(); }
    catch (T) { return; }
    throw new InvalidOperationException($"Expected {typeof(T).Name}.");
}

sealed class DeferredApi : ApiService
{
    public List<RecipientRequest> Requests { get; } = [];
    public override Task<List<OrgItem>> FetchOrganizationsForReportAsync(AuthSession session, string objId, string assignOrgId, CancellationToken cancellationToken = default)
    {
        var request = new RecipientRequest(session, objId, assignOrgId, cancellationToken);
        Requests.Add(request);
        return request.Completion.Task;
    }
}

sealed record RecipientRequest(AuthSession Session, string ReportId, string AssignOrgId, CancellationToken Token)
{
    public TaskCompletionSource<List<OrgItem>> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public void Complete(List<OrgItem> units) => Completion.SetResult(units);
    public void Fail(Exception error) => Completion.SetException(error);
}

// Only serves fake data on loopback; no production login, query, or assignment is performed.
sealed class LocalRestServer : IAsyncDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _worker;
    public List<JsonElement> Requests { get; } = [];
    public string Url { get; }

    public LocalRestServer(Func<JsonElement, (int Status, string Body)> respond)
    {
        _listener.Start();
        Url = $"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}/";
        _worker = ServeAsync(respond);
    }

    private async Task ServeAsync(Func<JsonElement, (int Status, string Body)> respond)
    {
        try
        {
            while (!_cts.IsCancellationRequested)
            {
                using var client = await _listener.AcceptTcpClientAsync(_cts.Token);
                using var stream = client.GetStream();
                using var reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);
                var contentLength = 0;
                while (await reader.ReadLineAsync(_cts.Token) is { Length: > 0 } line)
                    if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                        contentLength = int.Parse(line[15..].Trim());
                var content = new char[contentLength];
                await reader.ReadBlockAsync(content.AsMemory(), _cts.Token);
                using var request = JsonDocument.Parse(new string(content));
                var payload = request.RootElement.Clone();
                Requests.Add(payload);
                var response = respond(payload);
                var bytes = Encoding.UTF8.GetBytes(response.Body);
                var headers = Encoding.ASCII.GetBytes($"HTTP/1.1 {response.Status} Test\r\nContent-Type: application/json\r\nContent-Length: {bytes.Length}\r\nConnection: close\r\n\r\n");
                await stream.WriteAsync(headers, _cts.Token);
                await stream.WriteAsync(bytes, _cts.Token);
            }
        }
        catch (OperationCanceledException) when (_cts.IsCancellationRequested) { }
    }

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        await _worker;
        _listener.Stop();
        _cts.Dispose();
    }
}
