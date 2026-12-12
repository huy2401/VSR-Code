using System.Text.Json;
using System.Text.Json.Nodes;
using VSRtool.Models;
using VSRtool.Services;
using VSRtool.ViewModels;

static class ScopedAssigneeTests
{
    private const string ScopedConfig = """
        {
          "default_assignees": {
            "CTKTXH_THANG": {
              "Tỉnh Hà Tĩnh": ["Sở Tài Chính", "Công an tỉnh"],
              "Sở Tài Chính": ["Phòng Ngân sách", "Phòng Tổng hợp"]
            },
            "CTKTXH_QUY": {"Sở Tài Chính": ["Phòng Đăng ký kinh doanh"]},
            "CTKTXH_TUAN": {"Sở Tài Chính": [
              "Phòng Ngân sách", "Phòng Giá và Công sản", "Phòng Tổng hợp", "Phòng Doanh nghiệp và Đầu tư"
            ]}
          }
        }
        """;

    public static async Task RunAsync()
    {
        CheckConfig();
        await CheckExecutionApiScopeAsync();
        var configPath = Path.Combine(AppContext.BaseDirectory, "config.json");
        var dbPath = Path.Combine(AppContext.BaseDirectory, "saved_db_config.json");
        var originalConfig = File.ReadAllText(configPath);
        var originalDbConfig = File.Exists(dbPath) ? File.ReadAllText(dbPath) : null;
        try
        {
            File.WriteAllText(configPath, ScopedConfig);
            // Instantiating the save tab retains its automatic DB test, directed at loopback only.
            File.WriteAllText(dbPath, """{"Host":"127.0.0.1","Port":1,"Database":"test","Username":"test","Password":"test","Schema":"test"}""");
            foreach (var tab in new[] { "assign", "save", "write" })
                await CheckTabAsync(tab);
        }
        finally
        {
            File.WriteAllText(configPath, originalConfig);
            if (originalDbConfig == null) File.Delete(dbPath);
            else File.WriteAllText(dbPath, originalDbConfig);
        }
    }

    private static void CheckConfig()
    {
        var config = ReportAssigneeConfig.Parse(ScopedConfig);
        var finance = Org("101", "/Tỉnh Hà Tĩnh/Sở Tài Chính");
        Check(config.GetUnits("CTKTXH_THANG", finance).Count == 2, "Match assigning units by their full clean name.");
        Check(config.GetUnits("CTKTXH_THANG", Org("102", "Sở Tài Chính và Kế hoạch")).Count == 0,
            "A similar assigning-unit name must never match.");
        Check(config.GetUnits("CTKTXH_THANG_EXTRA", finance).Count == 0, "Report code must match the whole configured code.");
        Check(config.GetUnits("CTKTXH_QUY", finance).Single() == "Phòng Đăng ký kinh doanh", "Report code determines the recipients within one assigning unit.");
        var recipients = new[]
        {
            Org("21", "/Tỉnh Hà Tĩnh/Sở Tài Chính/Phòng Ngân sách"),
            Org("22", "Phòng Ngân sách và Đầu tư", selected: true),
            Org("23", "Phòng Tổng hợp"), Org("24", "Không có cấu hình", selected: true)
        };
        config.Apply(recipients, "CTKTXH_THANG", finance, preserveApiSelection: true);
        Check(recipients.Where(org => org.IsSelected).Select(org => org.OrgId).SequenceEqual(new[] { "21", "23" }),
            "Scoped defaults must be exact and authoritative over API IS_SEND selections.");
        var codeConfig = ReportAssigneeConfig.Parse("""{"default_assignees":{"REPORT":{"101":["CODE","52"]}}}""");
        var byCode = new[] { Org("51", "Unit", "CODE"), Org("52", "Other"), Org("53", "CODE extension") };
        codeConfig.Apply(byCode, "REPORT", finance);
        Check(byCode.Count(org => org.IsSelected) == 2, "Exact organization IDs and codes are supported.");
        Check(config.GetReportWideDefaults()["CTKTXH_THANG"].Count == 4, "The notifications tab can read all report defaults from scoped config.");
        foreach (var invalid in new[] { "{", "[]", "{}", """{"default_assignees":{"REPORT":{"unit":"wrong"}}}""" })
        {
            var rejected = false;
            try { ReportAssigneeConfig.Parse(invalid); }
            catch (JsonException) { rejected = true; }
            Check(rejected, "Malformed config must produce a descriptive configuration error.");
        }

        // Validate the user's editable config without freezing its recipient lists in test code.
        // Exact monthly/weekly behavior is exercised using controlled fixtures above and below.
        _ = ReportAssigneeConfig.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "application_config.json")));
        Console.WriteLine("PASS: Actual config, exact report/assigner/recipient matching, ID/code support, invalid config, and notification compatibility.");
    }

    private static async Task CheckExecutionApiScopeAsync()
    {
        await using var server = new LocalRestServer(request =>
        {
            var procedure = request.GetProperty("params")[1].GetString();
            var rows = procedure == "FNC001_S13"
                ? """[{"ORG_ID":"21","ORG_NAME":"Phòng Ngân sách","INPUT_GRANT_ID":"900"}]"""
                : "[]";
            return (200, JsonSerializer.Serialize(new { result = rows }));
        });
        var session = new AuthSession
        {
            OrgId = "100", UserId = "200", TenantId = "85", Uuid = "test-scope", CookieString = "test", ApiUrl = server.Url
        };
        var api = new ApiService();
        foreach (var selectedScope in new string?[] { "101", null })
        {
            var offset = server.Requests.Count;
            var expectedScope = selectedScope ?? "100";
            await api.GetUnitsReportStatusInfoMapAsync(session, "501", "202610", selectedScope);
            await api.GetReportUpdateDateFromFNC002Async(session, "501", "202610", selectedScope);
            var grant = await api.GetInputGrantIdAsync(session, "501", "21", "202610", assigningOrgId: selectedScope);
            Check(grant == "900", "Scoped grant lookup must support the FNC001_S13 fallback.");
            var requests = server.Requests.Skip(offset).ToArray();
            Check(requests.Length == 4, "Expected status, update date, primary grant lookup and fallback grant lookup queries.");
            static string? Option(JsonElement request, int index) => request.GetProperty("options")[index].GetProperty("value").GetString();
            Check(Option(requests[0], 4) == expectedScope, "FNC006_S200 must use the selected assigning unit for saved report status.");
            Check(Option(requests[1], 7) == expectedScope && Option(requests[1], 12) == expectedScope,
                "FNC002_S08 must use the selected assigning unit for report update dates.");
            Check(Option(requests[2], 2) == expectedScope && Option(requests[3], 0) == expectedScope,
                "Primary and fallback grant lookups must both use the selected assigning unit.");
        }
        Check(session.OrgId == "100" && server.Requests.All(request => request.GetProperty("uuid").GetString() == session.Uuid),
            "Scoped execution queries must retain the current login session and authenticated organization.");
        Console.WriteLine("PASS: Save/write API payloads use the selected assigning unit for status, dates, and grant lookups; omitted scope retains compatibility.");
    }

    private static async Task CheckTabAsync(string tab)
    {
        var api = new DeferredApi();
        var session = new AuthSession { OrgId = "100", UserId = "200", TenantId = "85", Uuid = "fake", CookieString = "test", ApiUrl = "http://127.0.0.1:1/" };
        var monthly = new ReportItem { ObjId = "501", ObjCode = "CTKTXH_THANG", SubmitType = "2" };
        var quarterly = new ReportItem { ObjId = "502", ObjCode = "CTKTXH_QUY", SubmitType = "3" };
        var weekly = new ReportItem { ObjId = "504", ObjCode = "CTKTXH_TUAN", SubmitType = "6" };
        var unknown = new ReportItem { ObjId = "503", ObjCode = "CTKTXH_THANG_EXTRA", ObjName = "CTKTXH_THANG", SubmitType = "2" };
        var reports = new List<ReportItem> { monthly, quarterly, unknown, weekly };
        var shared = new List<OrgItem>
        {
            Org("101", "/Tỉnh Hà Tĩnh/Sở Tài Chính", "STC"), Org("100", "Tỉnh Hà Tĩnh"), Org("102", "Sở Tài Chính và Kế hoạch")
        };
        var harness = Create(tab, api, session, reports, shared);
        Check(api.Requests.Count == 1 && api.Requests[0].AssignOrgId == "100", $"{tab}: Initial scope must load once using the account's assigning unit.");
        Check(harness.Loading() && !harness.CanStart() && harness.Units().Count == 0, $"{tab}: Clear the list and disable execution during loading.");
        if (harness.Start != null) await harness.Start(); // Guard must not start any IOC/DB work while loading.
        api.Requests[0].Complete(new List<OrgItem>
        {
            Org("101", "", ""), Org("12", "Công an tỉnh"), Org("13", "Công an tỉnh phía Nam", selected: true),
            Org("14", "Sở Tài Chính - Phòng", selected: true)
        });
        await harness.LoadTask();
        Check(Selected(harness).SequenceEqual(new[] { "101", "12" }), $"{tab}: Select only exact configured recipients, including fallback shared metadata.");
        Check(harness.CanStart() && shared.All(org => !org.IsSelected) && harness.Assigners().All(org => !org.IsSelected), $"{tab}: Keep selection state isolated from shared and assigning-unit lists.");
        var detached = harness.Units()[0];
        harness.Search("Tài Chính");
        Check(harness.Units().Count == 2 && harness.SelectedCount() == 2, $"{tab}: Search must retain hidden selected units.");
        harness.Search("");

        harness.SelectAssigner(harness.Assigners().Single(org => org.OrgId == "101"));
        Check(api.Requests[^1].AssignOrgId == "101" && ReferenceEquals(api.Requests[^1].Session, session), $"{tab}: Query the chosen assigning unit using the current session.");
        Check(harness.Units().Count == 0 && !harness.CanStart(), $"{tab}: Clear previous scope immediately.");
        api.Requests[^1].Complete(new List<OrgItem>
        {
            Org("21", "/Tỉnh Hà Tĩnh/Sở Tài Chính/Phòng Ngân sách"), Org("22", "Phòng Tổng hợp"),
            Org("23", "Phòng Ngân sách và Đầu tư", selected: true), Org("22", "Phòng Tổng hợp")
        });
        await harness.LoadTask();
        Check(harness.Units().Count == 3 && Selected(harness).SequenceEqual(new[] { "21", "22" }), $"{tab}: Replace/deduplicate the list and select departments for the finance assigning unit.");
        detached.IsSelected = !detached.IsSelected;
        Check(harness.SelectedCount() == 2 && session.OrgId == "100", $"{tab}: Detached rows and scope changes must not modify current selection or authenticated organization.");

        await CheckWeeklyReloadAsync(tab, harness, api, weekly, monthly);

        harness.SelectAssigner(harness.Assigners().Single(org => org.OrgId == "100"));
        var oldTask = harness.LoadTask();
        var old = api.Requests[^1];
        harness.SelectAssigner(harness.Assigners().Single(org => org.OrgId == "101"));
        var latestTask = harness.LoadTask();
        Check(old.Token.IsCancellationRequested, $"{tab}: Cancel the previous scope load.");
        api.Requests[^1].Complete(new List<OrgItem> { Org("22", "Phòng Tổng hợp") });
        await latestTask;
        old.Complete(new List<OrgItem> { Org("99", "Kết quả cũ", selected: true) });
        await oldTask;
        Check(harness.Units().Single().OrgId == "22" && harness.CanStart(), $"{tab}: A late response must not overwrite the latest scope.");

        harness.SelectReport(quarterly);
        Check(api.Requests[^1].ReportId == "502", $"{tab}: Report change must reload the chosen assigning unit.");
        api.Requests[^1].Complete(new List<OrgItem> { Org("31", "Phòng Đăng ký kinh doanh"), Org("22", "Phòng Tổng hợp", selected: true) });
        await harness.LoadTask();
        Check(Selected(harness).Single() == "31", $"{tab}: Reapply defaults based on the new report code.");
        harness.SelectReport(monthly);
        oldTask = harness.LoadTask();
        old = api.Requests[^1];
        harness.SelectReport(unknown);
        latestTask = harness.LoadTask();
        api.Requests[^1].Complete(new List<OrgItem> { Org("21", "Phòng Ngân sách", selected: true) });
        await latestTask;
        old.Complete(new List<OrgItem> { Org("98", "Phòng Tổng hợp") });
        await oldTask;
        Check(harness.Units().Single().OrgId == "21" && harness.SelectedCount() == 0, $"{tab}: Unknown exact code must clear defaults; report name and late responses must not select units.");

        harness.SelectReport(monthly);
        oldTask = harness.LoadTask();
        old = api.Requests[^1];
        harness.SelectAssigner(harness.Assigners().Single(org => org.OrgId == "102"));
        latestTask = harness.LoadTask();
        api.Requests[^1].Complete(new List<OrgItem> { Org("21", "Phòng Ngân sách", selected: true) });
        await latestTask;
        old.Complete(new List<OrgItem>());
        await oldTask;
        Check(harness.SelectedCount() == 0, $"{tab}: Similar assigning-unit names must not inherit finance defaults.");

        harness.SelectAssigner(harness.Assigners().Single(org => org.OrgId == "101"));
        api.Requests[^1].Fail(new HttpRequestException("Simulated load failure"));
        await harness.LoadTask();
        Check(!harness.Loading() && !harness.CanStart() && harness.Units().Count == 0, $"{tab}: Load failures must not leave stale recipients available for execution.");
        harness.SelectAssigner(harness.Assigners().Single(org => org.OrgId == "100"));
        api.Requests[^1].Complete(new List<OrgItem>());
        await harness.LoadTask();
        Check(!harness.CanStart() && harness.Units().Count == 0, $"{tab}: Empty scopes must not fall back to shared organizations.");
        harness.SelectReport(null);
        await harness.LoadTask();
        Check(!harness.CanStart() && !harness.Loading(), $"{tab}: Clearing the report must clear and disable the scope.");
        Console.WriteLine($"PASS: {tab} — exact scoped defaults, loading guard, cloning, hidden selections, unit/report changes, cancellation, late responses, failures, and empty scopes.");
    }

    private static async Task CheckWeeklyReloadAsync(string tab, Harness harness, DeferredApi api, ReportItem weekly, ReportItem monthly)
    {
        static List<OrgItem> WeeklyUnits() => new()
        {
            Org("21", "Phòng Ngân sách"), Org("22", "Phòng Tổng hợp"),
            Org("24", "Phòng Giá và Công sản"), Org("25", "Phòng Doanh nghiệp và Đầu tư"),
            Org("26", "Phòng mới")
        };
        harness.SelectReport(weekly);
        api.Requests[^1].Complete(WeeklyUnits());
        await harness.LoadTask();
        Check(Selected(harness).SequenceEqual(new[] { "21", "22", "24", "25" }),
            $"{tab}: CTKTXH_TUAN / Sở Tài Chính must check all four configured departments.");

        var path = Path.Combine(AppContext.BaseDirectory, "config.json");
        var original = File.ReadAllText(path);
        try
        {
            var edited = JsonNode.Parse(original)!;
            edited["default_assignees"]!["CTKTXH_TUAN"]!["Sở Tài Chính"] = new JsonArray("Phòng mới");
            File.WriteAllText(path, edited.ToJsonString());
            harness.SelectReport(monthly);
            api.Requests[^1].Complete(WeeklyUnits());
            await harness.LoadTask();
            harness.SelectReport(weekly);
            api.Requests[^1].Complete(WeeklyUnits());
            await harness.LoadTask();
            Check(Selected(harness).SequenceEqual(new[] { "26" }),
                $"{tab}: Editing config while the tab is alive must change weekly defaults on the next load without rebuilding or recreating the tab.");
        }
        finally { File.WriteAllText(path, original); }

        harness.SelectReport(monthly);
        api.Requests[^1].Complete(WeeklyUnits());
        await harness.LoadTask();
        Console.WriteLine($"PASS: {tab} — weekly finance defaults and live config edits reload without a build or application restart.");
    }

    private static Harness Create(string tab, DeferredApi api, AuthSession session, List<ReportItem> reports, List<OrgItem> shared)
    {
        if (tab == "assign")
        {
            var vm = new AssignReportViewModel(api);
            vm.SetSharedData(session, reports, shared);
            return new(() => vm.Organizations.ToList(), () => vm.AssignOrganizations.ToList(),
                org => vm.SelectedAssignOrg = org, report => vm.SelectedReport = report,
                () => vm.RecipientOrganizationsLoadTask, () => vm.IsLoadingOrganizations, () => vm.CanStartAssign,
                () => vm.SelectedUnitsCount, text => vm.OrgSearchText = text, null);
        }
        if (tab == "save")
        {
            var vm = new SaveDataToDbViewModel(api);
            vm.SetSharedData(session, reports, shared);
            return new(() => vm.Organizations.ToList(), () => vm.Recipients.AssignOrganizations.ToList(),
                org => vm.Recipients.SelectedAssignOrg = org, report => vm.SelectedReport = report,
                () => vm.Recipients.LoadTask, () => vm.Recipients.IsLoading, () => vm.CanStartExecution,
                () => vm.SelectedUnitsCount, text => vm.SearchOrgText = text, vm.StartBackupAsync);
        }
        else
        {
            var vm = new WriteDataFromDbViewModel(api);
            vm.SetSharedData(session, reports, shared);
            return new(() => vm.Organizations.ToList(), () => vm.Recipients.AssignOrganizations.ToList(),
                org => vm.Recipients.SelectedAssignOrg = org, report => vm.SelectedReport = report,
                () => vm.Recipients.LoadTask, () => vm.Recipients.IsLoading, () => vm.CanStartExecution,
                () => vm.SelectedUnitsCount, text => vm.SearchOrgText = text, vm.StartWriteDbAsync);
        }
    }

    private static string[] Selected(Harness harness) => harness.Units().Where(org => org.IsSelected).Select(org => org.OrgId).Order().ToArray();
    private static OrgItem Org(string id, string name, string code = "", bool selected = false)
        => new() { OrgId = id, OrgName = name, OrgCode = code, IsSelected = selected };
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed record Harness(Func<List<OrgItem>> Units, Func<List<OrgItem>> Assigners,
        Action<OrgItem?> SelectAssigner, Action<ReportItem?> SelectReport, Func<Task> LoadTask,
        Func<bool> Loading, Func<bool> CanStart, Func<int> SelectedCount, Action<string> Search, Func<Task>? Start);
}
