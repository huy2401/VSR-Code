using System.Globalization;
using System.Text.Json;
using VSR.Models;
using VSR.Services;
using VSR.ViewModels;
using LocalRestServer = OrganizationServiceTests.LocalRestServer;

internal static class AdminExpiredReportsTests
{
    private static void Check(bool passed, string message)
    { if (!passed) throw new InvalidOperationException(message); }

    public static async Task RunAsync()
    {
        await AdminIncludesManagedUnits();
        await NonAdminKeepsOwnExpiredScope();
        await FinanceAssignedRecipients();
        await BatchedFormsAndPartialFailure();
        await OrdinaryAccountsKeepOwnScope();
        await ExpiredUiAndCounter();
        await ExpiredEditButtonPermissions();
        await SubmitTabIncludesExpiredSubmittedReports();
        await FailedManagedQueryDoesNotHideFailure();
        await CancellationPropagates();
        Console.WriteLine("PASS: Admin-only subordinate expired scope and expired submission viewing/sending verified");
    }

    private static AuthSession Session(string url, string username = "fixture.admin") => new()
    {
        Username = username, ApiUrl = url, CookieString = "session=synthetic-expired", Uuid = "synthetic-expired",
        OrgId = "123", UserId = "321", TenantId = "85", OrgType = "7"
    };
    private static string Procedure(string body)
    {
        using var doc = JsonDocument.Parse(body);
        return doc.RootElement.GetProperty("params")[1].GetString()!;
    }
    private static Dictionary<string, string> Options(string body)
    {
        using var doc = JsonDocument.Parse(body);
        return doc.RootElement.GetProperty("options").EnumerateArray().ToDictionary(o => o.GetProperty("name").GetString()!, o => o.GetProperty("value").ToString());
    }
    private static Dictionary<string, string> Row(string org, string grant = "501", int state = 7, bool expired = true)
    {
        var now = DateTime.Today;
        return new()
        {
            ["ID"] = grant, ["OBJ_ID"] = "456", ["OBJ_NAME"] = "Synthetic report", ["ORG_ID"] = org,
            ["TIME_ID"] = now.ToString("yyyyMM", CultureInfo.InvariantCulture), ["TIME_NAME"] = now.ToString("MM/yyyy", CultureInfo.InvariantCulture),
            ["STATE_ID"] = state.ToString(), ["STATE_NAME"] = state == 3 ? "Báo cáo đã được gửi" : state == 4 ? "Báo cáo đã được duyệt" : "Đang nhập liệu/Tổng hợp",
            ["START_DATE"] = now.AddDays(-10).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
            ["END_DATE"] = now.AddDays(expired ? -1 : 10).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
            ["ORG_NAME"] = "Unit " + org, ["TENANT_ID"] = "85", ["ASSIGN_ORG_ID"] = "123"
        };
    }
    private static (int, string) Rows(params Dictionary<string, string>[] rows) => (200, JsonSerializer.Serialize(new { result = rows }));
    private static (int, string) Response(string body)
    {
        if (Procedure(body) == "FNC010_S24") return Rows(Row("123"), Row("123", "502", 3, expired: false));
        if (Procedure(body) == "ASSIGN027") return Rows(new() { ["KEY"] = "456", ["IS_GROUP"] = "0" },
            new() { ["KEY"] = "456", ["IS_GROUP"] = "0" }, new() { ["KEY"] = "800", ["IS_GROUP"] = "1" });
        if (Procedure(body) != "FNC019_S12_V3") return Rows();
        // Match the frontend contract: without a concrete form list, no rows.
        if (Options(body)["[1]"] != ",456,") return Rows();
        var child = Row("201"); // Same grant/report/period as own row: must not merge different organizations.
        child["FROM_DATE"] = child["START_DATE"]; child.Remove("START_DATE");
        child["TO_DATE"] = child["END_DATE"]; child.Remove("END_DATE");
        var foreignTenant = Row("998"); foreignTenant["TENANT_ID"] = "999";
        var foreignManager = Row("999"); foreignManager["ASSIGN_ORG_ID"] = "777";
        var missingOrg = Row("");
        return Rows(Row("123"), child, new(child), Row("202", "503"), Row("203", "504", expired: false),
            Row("204", "505", state: 4), foreignTenant, foreignManager, missingOrg);
    }

    private static async Task AdminIncludesManagedUnits()
    {
        await using var server = new LocalRestServer(Response);
        var session = Session(server.Url);
        var result = await new ReportCatalogService().GetReportsForTabAsync(session, 5);
        Check(result.ErrorMessage == "", "Admin expired query failed: " + result.ErrorMessage);
        var expired = result.Reports.Where(r => r.IsExpiredReport).ToList();
        Check(expired.Select(r => r.TargetOrgId).Order().SequenceEqual(new[] { "123", "201", "202" }), "Missing managed unit, duplicate row or cross-scope result");
        Check(expired.Single(r => r.TargetOrgId == "201").ReportOrgName == "Unit 201", "Child report displayed as current organization");
        Check(server.Requests.Count == 3, "Unexpected extra catalog queries");
        var own = Options(server.Requests[0].Body); var forms = Options(server.Requests[1].Body); var managed = Options(server.Requests[2].Body);
        Check(own["[0]"] == "123" && own["[11]"] == "123" && own["[21]"] == "321", "Own tracking scope changed");
        Check(Procedure(server.Requests[1].Body) == "ASSIGN027" && forms.Count == 30
            && new[] { 0, 4, 8, 18, 20 }.All(i => forms[$"[{i}]"] == "85")
            && new[] { 1, 5, 9, 19, 21 }.All(i => forms[$"[{i}]"] == "123"), "Form discovery widened the login organization/tenant scope");
        Check(managed["[0]"] == "85" && managed["[2]"] == "123" && managed["[1]"] == ",456,"
            && Enumerable.Range(3, 6).All(i => managed["[" + i + "]"] == "-1"), "Managed assignments query widened the tenant/manager scope");
        Check(server.Requests.All(r => r.Cookie == session.CookieString && r.Body.Contains("ajaxExecuteQueryO")), "Catalog read issued a write or lost login identity");
        Console.WriteLine("PASS: Admin expired catalog merges own and managed assignments, preserves child identity and excludes duplicate/approved/active/cross-scope rows");
    }

    private static async Task NonAdminKeepsOwnExpiredScope()
    {
        foreach (var username in new[] { "fixture.tonghop", "fixture.nhap", "fixture.gui" })
        {
            await using var server = new LocalRestServer(Response);
            var session = Session(server.Url, username: username);
            Check(session.Role != UserRole.Admin, username + " unexpectedly resolved as Admin");
            Check(!session.CanAdjustReportSchedule, "Non-admin account should not have CanAdjustReportSchedule permission");
            var result = await new ReportCatalogService().GetReportsForTabAsync(session, 5);
            Check(result.ErrorMessage == "", "Non-admin expired query failed: " + result.ErrorMessage);
            var expired = result.Reports.Where(r => r.IsExpiredReport).ToList();
            Check(expired.Select(r => r.TargetOrgId).SequenceEqual(new[] { "123" }),
                $"Non-admin account {username} must only see its own expired reports");
            Check(server.Requests.Count == 1 && Procedure(server.Requests[0].Body) == "FNC010_S24",
                $"Non-admin account {username} must not query managed subordinate forms");
        }
        Console.WriteLine("PASS: Non-admin roles (including Aggregate) only see their own unit's expired reports");
    }

    private static async Task FinanceAssignedRecipients()
    {
        foreach (var dateMode in new[] { "raw", "date1", "to-date" })
        {
            var sessionOrg = "23299491";
            var close = DateTime.Now.AddMinutes(-2);
            var child = Row("201", state: 1);
            child["ASSIGN_ORG_ID"] = sessionOrg;
            child["ORG_NAME"] = "Phòng Giá và Công sản";
            child["PARENT_ORG_ID"] = "999"; // Assignment scope is independent of the unit hierarchy.
            child["OBJ_ID"] = "10634856"; child["TIME_ID"] = "2026044"; child["TIME_NAME"] = "Tuần 44 năm 2026";
            child["OBJ_NAME"] = "Chỉ tiêu phát triển KTXH trọng tâm_Tuần";
            child["END_DATE"] = close.ToString("yyyy/MM/dd/HH/mm/ss", CultureInfo.InvariantCulture);
            child["INPUT_TO"] = DateTime.Today.AddDays(5).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture); // Period boundary is not the close time.
            if (dateMode != "raw")
            {
                child[dateMode == "date1" ? "END_DATE1" : "TO_DATE"] = child["END_DATE"];
                child.Remove("END_DATE");
            }
            var extended = new Dictionary<string, string>(child) { ["ID"] = "502", ["ORG_ID"] = "202", ["ORG_NAME"] = "Phòng Ngân sách" };
            extended.Remove("END_DATE1"); extended.Remove("TO_DATE");
            extended["END_DATE"] = DateTime.Today.AddDays(5).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            var otherAssigner = new Dictionary<string, string>(child) { ["ID"] = "503", ["ASSIGN_ORG_ID"] = "3105323", ["PARENT_ORG_ID"] = sessionOrg };
            await using var server = new LocalRestServer(body => Procedure(body) switch
            {
                "FNC010_S24" => Rows(),
                "ASSIGN027" => Rows(new Dictionary<string, string> { ["KEY"] = "10634856", ["IS_GROUP"] = "0" }),
                "FNC019_S12_V3" when Options(body)["[1]"] == ",10634856," && Options(body)["[2]"] == sessionOrg => Rows(child, extended, otherAssigner),
                _ => Rows()
            });
            var session = Session(server.Url, "hatinh.stc.adm"); session.OrgId = sessionOrg;
            var vm = new MainViewModel { Session = session, SelectedNavIndex = 5 };
            await vm.LoadTabReportsAsync(5);
            var shown = vm.ReportList.GetAllActualFilteredReports();
            Check(!vm.HasReportLoadError && vm.ExpiredReportsCount == 1 && shown.Count == 1 && shown[0].TargetOrgId == "201"
                && shown[0].ReportOrgName == "Phòng Giá và Công sản" && shown[0].TimeId == "2026044"
                && shown[0].EndDate == close.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture),
                "Finance Admin missed its overdue assigned recipient or used period end date: " + dateMode);
            Check(server.Requests.Count == 3 && server.Requests.All(r => r.Cookie == session.CookieString)
                && server.Requests.All(r => r.Body.Contains("ajaxExecuteQueryO")), "Recipient load changed authentication or issued a write");
        }
        Console.WriteLine("PASS: Finance Admin sees its assigned recipient's Week 44 report expired today, including a recipient outside its hierarchy; extended and other-assigner reports stay excluded");
    }

    private static async Task BatchedFormsAndPartialFailure()
    {
        foreach (var failLastBatch in new[] { false, true })
        {
            var ids = Enumerable.Range(1000, 121).Select(i => i.ToString()).ToList();
            await using var server = new LocalRestServer(body =>
            {
                if (Procedure(body) == "FNC010_S24") return Rows();
                if (Procedure(body) == "ASSIGN027") return Rows(ids.Select(id => new Dictionary<string, string> { ["KEY"] = id, ["IS_GROUP"] = "0" }).ToArray());
                if (Procedure(body) != "FNC019_S12_V3") return Rows();
                var selected = Options(body)["[1]"].Split(',', StringSplitOptions.RemoveEmptyEntries);
                if (failLastBatch && selected.Contains(ids[^1])) return (503, "unavailable");
                return Rows(selected.Select(id => { var row = Row("201", grant: id); row["OBJ_ID"] = id; return row; }).ToArray());
            });
            var result = await new ReportCatalogService().GetReportsForTabAsync(Session(server.Url), 5);
            Check(server.Requests.Count(r => Procedure(r.Body) == "FNC019_S12_V3") == 3, "Did not query every batch of concrete forms");
            if (failLastBatch) Check(result.ErrorMessage.Contains("được giao"), "Partial assignment results were reported as complete");
            else Check(result.ErrorMessage == "" && result.Reports.Count == ids.Count, "Some assigned forms were omitted");
        }
        Console.WriteLine("PASS: Assigned form batches are complete and a failed batch cannot become a successful partial expired list");
    }

    private static async Task OrdinaryAccountsKeepOwnScope()
    {
        foreach (var username in new[] { "fixture.nhap", "fixture.gui", "fixture.tonghop" })
        {
            await using var server = new LocalRestServer(Response);
            var result = await new ReportCatalogService().GetReportsForTabAsync(Session(server.Url, username), 5);
            Check(result.ErrorMessage == "" && result.Reports.All(r => r.TargetOrgId == "123")
                && server.Requests.Count == 1 && Procedure(server.Requests[0].Body) == "FNC010_S24", "Non-admin account fetched managed reports");
        }
        await using var adminServer = new LocalRestServer(Response);
        var tracking = await new ReportCatalogService().GetReportsForTabAsync(Session(adminServer.Url), 2);
        Check(tracking.ErrorMessage == "" && tracking.Reports.All(r => r.TargetOrgId == "123") && adminServer.Requests.Count == 1,
            "Admin normal tracking unexpectedly included child reports");
        foreach (var tab in new[] { 0, 1, 3, 4 })
        {
            await using var server = new LocalRestServer(Response);
            await new ReportCatalogService().GetReportsForTabAsync(Session(server.Url), tab);
            Check(server.Requests.All(r => Procedure(r.Body) is not ("ASSIGN027" or "FNC019_S12_V3")), "Assignment discovery leaked outside the expired tab");
        }
        Console.WriteLine("PASS: Managed expired visibility applies only to Admin expired tab; non-admin and ordinary tracking stay local");
    }

    private static async Task ExpiredUiAndCounter()
    {
        await using var server = new LocalRestServer(Response);
        var vm = new MainViewModel { Session = Session(server.Url), SelectedNavIndex = 5 };
        await vm.LoadTabReportsAsync(5);
        Check(!vm.HasReportLoadError && vm.ExpiredReportsCount == 3
            && vm.ReportList.GetAllActualFilteredReports().Select(r => r.TargetOrgId).Order().SequenceEqual(new[] { "123", "201", "202" }), "Expired UI/counter missed child reports");
        vm.SelectedOrgFilter = "Unit 201";
        Check(vm.ReportList.GetAllActualFilteredReports().Count == 1
            && vm.ReportList.GetAllActualFilteredReports()[0].TargetOrgId == "201" && vm.ExpiredReportsCount == 3,
            "Unit filter changed global expired counter or failed to select a child");
        vm.SelectedOrgFilter = "Tất cả đơn vị báo cáo";
        vm.SelectedNavIndex = 2;
        await vm.LoadTabReportsAsync(2);
        var countTask = (Task)typeof(MainViewModel).GetField("_expiredCountLoad", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(vm)!;
        await countTask;
        Check(vm.ExpiredReportsCount == 3 && vm.ReportList.GetAllActualFilteredReports().All(r => r.TargetOrgId == "123"), "Opening tracking reset Admin expired count to only current unit");
        Console.WriteLine("PASS: Admin expired UI and badge include managed units, support unit filtering and stay correct after switching to ordinary tracking");
    }

    private static async Task ExpiredEditButtonPermissions()
    {
        await using var server = new LocalRestServer(Response);

        // 1. Tài khoản Nhập liệu (InputOnly)
        var inputSession = Session(server.Url, username: "fixture.nhap");
        Check(inputSession.Role == UserRole.InputOnly, "fixture.nhap did not resolve as InputOnly role");
        var inputVm = new MainViewModel { Session = inputSession, SelectedNavIndex = 5 };
        Check(inputVm.CanEditExpiredReport, "InputOnly account should have CanEditExpiredReport enabled on Tab 5");

        // 2. Tài khoản Tổng hợp (Aggregate)
        var aggSession = Session(server.Url, username: "fixture.tonghop");
        Check(aggSession.Role == UserRole.Aggregate, "fixture.tonghop did not resolve as Aggregate role");
        var aggVm = new MainViewModel { Session = aggSession, SelectedNavIndex = 5 };
        Check(aggVm.CanEditExpiredReport, "Aggregate account should have CanEditExpiredReport enabled on Tab 5");

        // 3. Tài khoản Gửi báo cáo (SubmitOnly) - không được sửa
        var submitSession = Session(server.Url, username: "fixture.guibaocao");
        Check(submitSession.Role == UserRole.SubmitOnly, "fixture.guibaocao did not resolve as SubmitOnly role");
        var submitVm = new MainViewModel { Session = submitSession, SelectedNavIndex = 5 };
        Check(!submitVm.CanEditExpiredReport, "SubmitOnly account should NOT have CanEditExpiredReport enabled on Tab 5");

        // 4. Tài khoản Admin - được sửa/tổng hợp báo cáo hết hạn của chính đơn vị mình, không sửa được đơn vị con
        var adminSession = Session(server.Url, username: "fixture.admin");
        Check(adminSession.Role == UserRole.Admin, "fixture.admin did not resolve as Admin role");
        var adminVm = new MainViewModel { Session = adminSession, SelectedNavIndex = 5 };
        Check(adminVm.CanEditExpiredReport, "Admin account should have CanEditExpiredReport enabled on Tab 5");
        Check(adminVm.CanAdjustExpiredReports, "Admin account must have CanAdjustExpiredReports enabled on Tab 5");

        var ownExpired = new ReportItem
        {
            ObjId = "10634856",
            ObjName = "Báo cáo mẫu",
            TimeId = "2026044",
            TimeName = "Tuần 44",
            TargetOrgId = "123",
            Category = ReportCategoryType.Tracking,
            EndDate = DateTime.Today.AddDays(-1).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
            StatusName = "Báo cáo đã hết hạn"
        };
        var childExpired = ownExpired.CloneWithCategory(ReportCategoryType.Tracking);
        childExpired.TargetOrgId = "201";
        childExpired.TimeName = "Tuần 45";

        VSR.Helpers.ReportListBuilder.Build(
            new[] { ownExpired, childExpired },
            new VSR.Helpers.ReportListFilter(5, "Tất cả biểu mẫu báo cáo", "Tất cả đơn vị báo cáo", "Tất cả kỳ", "Tất cả trạng thái", ""),
            Array.Empty<NotificationItem>(),
            adminSession,
            Array.Empty<NotificationItem>(),
            new HashSet<string>(),
            new HashSet<string>());
        Check(ownExpired.CanEditExpired, "Admin must be able to edit own unit's expired report");
        Check(!childExpired.CanEditExpired, "Admin must NOT be able to edit subordinate unit's expired report");

        // 5. Kiểm tra CloneWithCategory khi mở ReportEditViewModel:
        // Đảm bảo với Aggregate account, report được clone sang Category Aggregate, hiển thị đúng giao diện Tổng hợp
        var sampleExpiredReport = new ReportItem
        {
            ObjId = "10634856",
            ObjName = "Báo cáo mẫu",
            TimeId = "2026044",
            TimeName = "Tuần 44",
            Category = ReportCategoryType.Tracking,
            StatusName = "Báo cáo đã hết hạn"
        };
        var aggClone = sampleExpiredReport.CloneWithCategory(ReportCategoryType.Aggregate);
        Check(aggClone.IsAggregateCategory, "Aggregated clone must have IsAggregateCategory = true");
        Check(!aggClone.IsInputCategory, "Aggregated clone must have IsInputCategory = false");

        var aggEditVm = new ReportEditViewModel(aggClone, aggSession);
        Check(aggEditVm.IsAggregateCategory, "ReportEditViewModel for Aggregate must have IsAggregateCategory = true");
        Check(!aggEditVm.IsInputCategory, "ReportEditViewModel for Aggregate must have IsInputCategory = false");
        Check(aggEditVm.WindowTitle.StartsWith("Tổng Hợp Báo Cáo"), "ReportEditViewModel for Aggregate must show aggregation title");

        // Đảm bảo với Input account, report được clone sang Category Input, hiển thị đúng giao diện Nhập liệu
        var inputClone = sampleExpiredReport.CloneWithCategory(ReportCategoryType.Input);
        Check(inputClone.IsInputCategory, "Input clone must have IsInputCategory = true");
        Check(!inputClone.IsAggregateCategory, "Input clone must have IsAggregateCategory = false");

        var inputEditVm = new ReportEditViewModel(inputClone, inputSession);
        Check(inputEditVm.IsInputCategory, "ReportEditViewModel for Input must have IsInputCategory = true");
        Check(!inputEditVm.IsAggregateCategory, "ReportEditViewModel for Input must have IsAggregateCategory = false");
        Check(inputEditVm.WindowTitle.StartsWith("Nhập Liệu Báo Cáo"), "ReportEditViewModel for Input must show input title");

        Console.WriteLine("PASS: Expired edit pencil is restricted to Input and Aggregate roles, and renders Aggregate UI for Aggregate accounts");
    }

    private static async Task SubmitTabIncludesExpiredSubmittedReports()
    {
        var activeRow = Row("123", grant: "601", state: 2, expired: false);
        var expiredSubmittedRow = Row("123", grant: "602", state: 2, expired: true);
        expiredSubmittedRow["NOTE"] = "Trình lãnh đạo dù quá hạn";
        var expiredUnsubmittedRow = Row("123", grant: "603", state: 7, expired: true);

        await using var server = new LocalRestServer(body => Procedure(body) switch
        {
            "FNC010_S22_2" => Rows(activeRow),
            "FNC010_S24" => Rows(activeRow, expiredSubmittedRow, expiredUnsubmittedRow),
            _ => Rows()
        });

        var session = Session(server.Url, username: "fixture.guibaocao");
        var submitCatalog = await new ReportCatalogService().GetReportsForTabAsync(session, 1);
        Check(submitCatalog.ErrorMessage == "", "Submit catalog failed: " + submitCatalog.ErrorMessage);
        Check(submitCatalog.Reports.Count == 2, $"Expected 2 submitted reports (1 active + 1 expired), got {submitCatalog.Reports.Count}");
        var expiredInSubmit = submitCatalog.Reports.Single(r => r.InputGrantId == "602");
        Check(expiredInSubmit.IsSubmitCategory && expiredInSubmit.CanSubmitView && expiredInSubmit.CanSendReport && expiredInSubmit.CanSubmitReject,
            "Expired submitted report on Tab 1 must allow view, send, and reject");
        Check(expiredInSubmit.IsExpired && expiredInSubmit.Note == "Trình lãnh đạo dù quá hạn",
            "Expired submitted report lost expiry metadata or opinion note");

        var trackingExpired = new ReportItem
        {
            InputGrantId = "602",
            ObjId = "456",
            StateId = 2,
            Status = "2",
            Category = ReportCategoryType.Tracking,
            EndDate = DateTime.Today.AddDays(-1).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
            StatusName = "Báo cáo đã hết hạn"
        };
        Check(trackingExpired.IsExpiredReport && trackingExpired.CanTrackingView && trackingExpired.CanSendReport,
            "Expired report in StateId=2 on Tab 5 must also allow view and send");

        Console.WriteLine("PASS: Submit tab includes expired leadership-submitted reports for viewing and sending");
    }

    private static async Task FailedManagedQueryDoesNotHideFailure()
    {
        var fail = false;
        await using var server = new LocalRestServer(body => Procedure(body) == "FNC019_S12_V3" && fail ? (503, "unavailable") : Response(body));
        var vm = new MainViewModel { Session = Session(server.Url), SelectedNavIndex = 5 };
        await vm.LoadTabReportsAsync(5);
        fail = true;
        await vm.LoadTabReportsAsync(5);
        Check(vm.HasReportLoadError && vm.EmptyStateDescription.Contains("được giao") && vm.ExpiredReportsCount == 3
            && vm.ReportList.GetAllActualFilteredReports().Count == 3, "Managed failure silently replaced complete results with only own unit");
        await using var expiredServer = new LocalRestServer(body => Procedure(body) == "FNC019_S12_V3" ? (401, "expired") : Response(body));
        var expired = await new ReportCatalogService().GetReportsForTabAsync(Session(expiredServer.Url), 5);
        Check(expired.ErrorMessage == IocResponse.SessionExpiredMessage, "Managed query hid expired session behind generic error");
    }

    private static async Task CancellationPropagates()
    {
        using var cancel = new CancellationTokenSource();
        await using var server = new LocalRestServer(body =>
        {
            if (Procedure(body) == "FNC019_S12_V3") cancel.Cancel();
            return Response(body);
        });
        bool canceled = false;
        try { await new ReportCatalogService().GetReportsForTabAsync(Session(server.Url), 5, cancellationToken: cancel.Token); }
        catch (OperationCanceledException) { canceled = true; }
        Check(canceled, "Canceled managed query was returned as a successful own-only list");
    }
}
