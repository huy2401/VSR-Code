using System.Text.Json;
using VSRtool.Models;
using VSRtool.ViewModels;

internal static class RevokeRecipientTests
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static OrgItem Unit(string id, string name, bool selected = false)
        => new() { OrgId = id, OrgName = name, IsSelected = selected };

    public static async Task RunAsync()
    {
        await using var server = new LocalRestServer(_ => (200, "[]"));
        var session = new AuthSession
        {
            OrgId = "100", UserId = "200", TenantId = "85", Uuid = "test-session",
            CookieString = "session=test", ApiUrl = server.Url
        };
        var reports = new List<ReportItem>
        {
            new() { ObjId = "501", SubmitType = "6", Category = "A" },
            new() { ObjId = "502", SubmitType = "2", Category = "B" }
        };
        var assigningUnits = new List<OrgItem> { Unit("100", "Tỉnh Hà Tĩnh"), Unit("101", "Sở Tài Chính") };
        var api = new DeferredApi();
        var vm = new RevokeReportViewModel(api);
        vm.SetSharedData(session, reports, assigningUnits);
        Check(api.Requests.Count == 1 && api.Requests[0].AssignOrgId == "100", "Initial revoke list must load once for the account's assigning unit.");
        Check(vm.IsLoadingOrganizations && !vm.CanStartRevoke && vm.Organizations.Count == 0, "Revoke must be blocked while recipients are loading.");
        await vm.StartRevokeAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Check(server.Requests.Count == 0, "Loading recipients must never start a revoke query.");
        api.Requests[0].Complete([Unit("11", "Alpha", true), Unit("11", "Alpha"), Unit("12", "Beta")]);
        await vm.RecipientOrganizationsLoadTask;
        Check(vm.Organizations.Count == 2 && vm.Organizations.All(o => !o.IsSelected) && vm.CanStartRevoke,
            "Revoke must replace/deduplicate recipients without automatically checking units from IS_SEND.");
        Check(vm.AssignOrganizations.Count == 2 && assigningUnits.All(o => !o.IsSelected), "Revoke selections must not modify assigning/shared units.");
        var detached = vm.Organizations[0];
        detached.IsSelected = true;

        vm.SelectedAssignOrg = vm.AssignOrganizations[1];
        Check(api.Requests[^1].AssignOrgId == "101" && ReferenceEquals(api.Requests[^1].Session, session), "Changing assigning unit must query its OrgId with the current session.");
        Check(vm.Organizations.Count == 0 && !vm.CanStartRevoke, "Old units and selections must clear immediately.");
        api.Requests[^1].Complete([Unit("21", "Finance recipient")]);
        await vm.RecipientOrganizationsLoadTask;
        var selectionText = vm.SelectedOrgsText;
        detached.IsSelected = false;
        Check(vm.Organizations.Single().OrgId == "21" && vm.SelectedOrgsText == selectionText, "Detached recipient events must not alter the new list.");

        vm.SelectedAssignOrg = vm.AssignOrganizations[0];
        var staleUnit = api.Requests[^1];
        var staleTask = vm.RecipientOrganizationsLoadTask;
        vm.SelectedAssignOrg = vm.AssignOrganizations[1];
        Check(staleUnit.Token.IsCancellationRequested, "Changing unit must cancel the older request.");
        api.Requests[^1].Complete([Unit("22", "Latest unit")]);
        await vm.RecipientOrganizationsLoadTask;
        staleUnit.Complete([Unit("99", "Stale unit")]);
        await staleTask;
        Check(vm.Organizations.Single().OrgId == "22" && vm.CanStartRevoke, "Late unit response must not overwrite the newest list/loading state.");

        vm.SelectedReport = reports[1];
        var staleReport = api.Requests[^1];
        staleTask = vm.RecipientOrganizationsLoadTask;
        vm.SelectedReport = reports[0];
        Check(staleReport.Token.IsCancellationRequested && api.Requests[^1].ReportId == "501", "Changing report must reload its recipients and cancel the older report request.");
        api.Requests[^1].Complete([Unit("23", "Latest report")]);
        await vm.RecipientOrganizationsLoadTask;
        staleReport.Fail(new HttpRequestException("Stale failure"));
        await staleTask;
        Check(vm.Organizations.Single().OrgId == "23" && !vm.LogText.Contains("Stale failure"), "A stale report failure must not affect the current scope.");

        vm.SelectedAssignOrg = vm.AssignOrganizations[0];
        api.Requests[^1].Fail(new HttpRequestException("Recipient load failed"));
        await vm.RecipientOrganizationsLoadTask;
        Check(!vm.IsLoadingOrganizations && !vm.CanStartRevoke && vm.Organizations.Count == 0 && vm.LogText.Contains("Recipient load failed"), "Load failures must block revoke and show an error without stale recipients.");
        await vm.StartRevokeAsync();
        vm.SelectedAssignOrg = vm.AssignOrganizations[1];
        api.Requests[^1].Complete([]);
        await vm.RecipientOrganizationsLoadTask;
        await vm.StartRevokeAsync();
        Check(!vm.CanStartRevoke && vm.RecipientStatusText.Contains("Không có đơn vị thu hồi") && server.Requests.Count == 0, "An empty/error response must never mean revoke all.");

        vm.SelectedAssignOrg = vm.AssignOrganizations[0];
        var staleSession = api.Requests[^1];
        staleTask = vm.RecipientOrganizationsLoadTask;
        var nextSession = new AuthSession { OrgId = "101", UserId = "201", TenantId = "85", Uuid = "next", CookieString = "session=next", ApiUrl = server.Url };
        vm.SetSharedData(nextSession, reports, assigningUnits);
        Check(staleSession.Token.IsCancellationRequested && ReferenceEquals(api.Requests[^1].Session, nextSession) && api.Requests[^1].AssignOrgId == "101", "Replacing shared data must cancel the old session and query the new scope once.");
        api.Requests[^1].Complete([Unit("24", "New session")]);
        await vm.RecipientOrganizationsLoadTask;
        staleSession.Complete([Unit("98", "Old session")]);
        await staleTask;
        Check(vm.Organizations.Single().OrgId == "24", "Old session response must not restore old recipients.");
        var requestCount = api.Requests.Count;
        vm.SelectedCategory = "No reports";
        await vm.RecipientOrganizationsLoadTask;
        Check(vm.SelectedReport == null && vm.Organizations.Count == 0 && !vm.CanStartRevoke && api.Requests.Count == requestCount, "Empty report filters must clear stale recipients without sending an invalid query.");
        Console.WriteLine("PASS: Revoke recipient scope follows assigning unit/report, rejects stale responses and blocks loading/error/empty scopes.");
        await CheckHiddenSelectionsAsync();
    }

    private static async Task CheckHiddenSelectionsAsync()
    {
        var revoked = false;
        await using var server = new LocalRestServer(payload =>
        {
            var code = payload.GetProperty("params")[0].GetString();
            if (code == "FNC019_P01") { revoked = true; return (200, "{\"error_code\":0}"); }
            code = payload.GetProperty("params")[1].GetString();
            if (code == "FNC001_S13" && !revoked)
                return (200, JsonSerializer.Serialize(new[] { "41", "42", "43" }.Select(id => new { ORG_ID = id, INPUT_GRANT_ID = "9" + id, OBJ_ID = "501", TIME_ID = "202601" })));
            return (200, "[]");
        });
        var api = new DeferredApi();
        var vm = new RevokeReportViewModel(api) { MonthYear = 2026, MonthFrom = 1, MonthTo = 1 };
        vm.SetSharedData(new AuthSession { OrgId = "101", UserId = "200", TenantId = "85", Uuid = "test", CookieString = "session=test", ApiUrl = server.Url },
            [new ReportItem { ObjId = "501", SubmitType = "2" }], [Unit("101", "Sở Tài Chính")]);
        api.Requests[^1].Complete([Unit("41", "Alpha"), Unit("42", "Beta"), Unit("43", "Unselected")]);
        await vm.RecipientOrganizationsLoadTask;
        vm.Organizations[0].IsSelected = vm.Organizations[1].IsSelected = true;
        vm.OrgSearchText = "Alpha";
        Check(vm.Organizations.Count == 1 && vm.SelectedOrgsText.Contains("Beta"), "Searching revoke units must preserve hidden selections.");
        await vm.StartRevokeAsync().WaitAsync(TimeSpan.FromSeconds(5));
        var query = server.Requests.First(p => p.GetProperty("params")[1].GetString() == "FNC001_S13");
        Check(query.GetProperty("options")[0].GetProperty("value").GetString() == "101", "Revoke query must use the selected assigning unit.");
        var write = server.Requests.Single(p => p.GetProperty("params")[0].GetString() == "FNC019_P01");
        var parts = write.GetProperty("params")[1].GetString()!.Split('$');
        using var data = JsonDocument.Parse(parts[1]);
        Check(data.RootElement.GetProperty("selecteds").EnumerateArray().Select(r => r.GetProperty("org_id").GetString()).Order().SequenceEqual(new[] { "41", "42" }),
            "Revoke must include hidden selected units and exclude unchecked units.");
        Console.WriteLine("PASS: Revoke payload keeps hidden selections and uses the current assigning unit.");
    }
}
