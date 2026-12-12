using System.Text.Json;
using VSR.Models;
using VSR.Services;
using VSR.ViewModels;
using LocalRestServer = OrganizationServiceTests.LocalRestServer;

/// <summary>Giao / thu hồi báo cáo hàng loạt (chuyển từ VSR Tool).</summary>
internal static class ReportAssignmentTests
{
    public static async Task RunAsync()
    {
        WeekPeriodsFollowIocWeb();
        MonthQuarterYearInputDates();
        InvalidRangesAreRejected();
        ResponsesAreParsedStrictly();
        FormsKeepTreeGroups();
        PeriodConfigIsReadTolerantly();
        await NonAggregateAccountsCannotAssignAsync();
        await RecipientsMergeOrgTypesAsync();
        await AssignGroupsByReportTypeAsync();
        await AssignStopsWhenSessionExpiresAsync();
        await AssignOnlyAdjustsTimeWhenPeriodExistsAsync();
        await AssignSkipsPeriodWhenExistingCannotBeCheckedAsync();
        await RevokeOnlySelectedOrgsAsync();
        await RevokeSweepCountsLeftoverAsFailureAsync();
        await ViewModelPreselectsOnlyForAssignAsync();
    }

    private static void Check(bool passed, string message)
    {
        if (!passed) throw new InvalidOperationException(message);
        Console.WriteLine($"PASS: {message}");
    }

    private static AuthSession Session(string url, string username = "fixture.admin") => new()
    {
        ApiUrl = url, Username = username, OrgType = "7", CookieString = "session=synthetic-assign",
        Uuid = "synthetic-assign-uuid", OrgId = "123", TenantId = "85", UserId = "777", UnitName = "Đơn vị giao"
    };

    private static string Rows(params object[] rows) => JsonSerializer.Serialize(new { result = JsonSerializer.Serialize(rows) });
    private static string Msg(string code) => JsonSerializer.Serialize(new { result = JsonSerializer.Serialize(new { MSG_CODE = code, MSG_TEXT = "x" }) });
    private const string RevokeOk = "{\"result\":\"\",\"out_var\":\"[]\",\"error_code\":0,\"error_msg\":\"\"}";
    private const string RevokeFail = "{\"result\":\"\",\"error_code\":-1,\"error_msg\":\"ORA-00001\"}";

    private static (string Func, string Sql, string Param, Dictionary<string, string> Options) Parse(string body)
    {
        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;
        var ps = root.GetProperty("params");
        var options = new Dictionary<string, string>();
        if (root.TryGetProperty("options", out var opts) && opts.ValueKind == JsonValueKind.Array)
            foreach (var o in opts.EnumerateArray())
                options[o.GetProperty("name").GetString()!] = o.GetProperty("value").ToString();
        var sql = ps.GetArrayLength() > 1 ? ps[1].GetString() ?? "" : "";
        var first = ps[0].GetString() ?? "";
        return (root.GetProperty("func").GetString()!, first.Length > 0 ? first : sql, sql, options);
    }

    private static void WeekPeriodsFollowIocWeb()
    {
        var (weeks, error) = ReportAssignmentPeriods.Generate(AssignmentPeriodKind.Week, new AssignmentPeriodRange(2026, 49, 2026, 49));
        var w = weeks.Single();
        Check(error == "" && w.TimeId == "2026049" && w.TimeFr == "29/11/2026" && w.TimeTo == "05/12/2026"
            && w.InputFr == "30/11/2026" && w.InputTo == "06/12/2026" && w.TimeName.Contains("Tuần 49 năm 2026"),
            "Assignment week uses the IOC web Sunday week and Monday data range by default");

        var previous = ReportAssignmentPeriods.Build(AssignmentPeriodKind.Week, 2026, 49, new AssignmentPeriodConfig(1, 1, 1));
        Check(previous.InputFr == "23/11/2026" && previous.InputTo == "29/11/2026",
            "Assignment week with a previous-week period config shifts the data range back");

        var (cross, _) = ReportAssignmentPeriods.Generate(AssignmentPeriodKind.Week, new AssignmentPeriodRange(2026, 52, 2027, 1));
        Check(string.Join(",", cross.Select(p => p.TimeId)) == "2026052,2026053,2027001",
            "Assignment week range crosses into the next ISO year including week 53");
    }

    private static void MonthQuarterYearInputDates()
    {
        var march = ReportAssignmentPeriods.Build(AssignmentPeriodKind.Month, 2026, 3, new AssignmentPeriodConfig(1, 0, 1));
        Check(march.TimeId == "202603" && march.InputFr == "1/3/2026" && march.InputTo == "31/03/2026"
            && march.TimeFr == "01/03/2026" && march.TimeTo == "31/03/2026", "Assignment month uses the current-month data range");
        var shifted = ReportAssignmentPeriods.Build(AssignmentPeriodKind.Month, 2026, 3, new AssignmentPeriodConfig(15, 1, 1));
        Check(shifted.InputFr == "15/2/2026" && shifted.InputTo == "14/03/2026", "Assignment month honours a previous-month start day");
        var january = ReportAssignmentPeriods.Build(AssignmentPeriodKind.Month, 2027, 1, new AssignmentPeriodConfig(1, 1, 1));
        Check(january.InputFr == "1/12/2026" && january.InputTo == "31/12/2026", "Assignment January previous-month range wraps the year");

        var q3 = ReportAssignmentPeriods.Build(AssignmentPeriodKind.Quarter, 2026, 3, new AssignmentPeriodConfig(1, 1, 1));
        Check(q3.TimeId == "20263" && q3.InputFr == "01/07/2026" && q3.InputTo == "30/09/2026" && q3.TimeTo == "30/09/2026",
            "Assignment quarter adds three months per quarter from the period config");
        var h2 = ReportAssignmentPeriods.Build(AssignmentPeriodKind.HalfYear, 2026, 2, new AssignmentPeriodConfig(1, 1, 1));
        Check(h2.TimeId == "202612" && h2.InputFr == "01/07/2026" && h2.InputTo == "31/12/2026", "Assignment second half-year covers July to December");
        var year = ReportAssignmentPeriods.Build(AssignmentPeriodKind.Year, 2026, 1, new AssignmentPeriodConfig(1, 1, 2));
        Check(year.TimeId == "2026" && year.InputFr == "1/1/2025" && year.InputTo == "31/12/2025", "Assignment year honours a previous-year config");

        var (days, _) = ReportAssignmentPeriods.Generate(AssignmentPeriodKind.Day,
            new AssignmentPeriodRange(0, 0, 0, 0, new DateTime(2026, 12, 30), new DateTime(2027, 1, 1)));
        Check(string.Join(",", days.Select(d => d.TimeId)) == "20261230,20261231,20270101" && days[2].InputFr == "01/01/2027",
            "Assignment days produce one period per date");
    }

    private static void InvalidRangesAreRejected()
    {
        Check(ReportAssignmentPeriods.Generate(AssignmentPeriodKind.Week, new AssignmentPeriodRange(2025, 53, 2025, 53)).Error.Length > 0,
            "Assignment rejects week 53 in a 52-week year");
        Check(ReportAssignmentPeriods.Generate(AssignmentPeriodKind.Month, new AssignmentPeriodRange(2026, 5, 2026, 4)).Error.Length > 0,
            "Assignment rejects a reversed range");
        Check(ReportAssignmentPeriods.Generate(AssignmentPeriodKind.Week, new AssignmentPeriodRange(2018, 1, 2026, 1)).Error.Contains("Tối đa"),
            "Assignment caps the number of periods per run");
        Check(ReportAssignmentPeriods.FromSubmitType("1") == null && ReportAssignmentPeriods.FromSubmitType("10") == AssignmentPeriodKind.Year,
            "Assignment leaves ad-hoc reports to the IOC web");
    }

    private static void ResponsesAreParsedStrictly()
    {
        Check(ReportAssignmentService.ParseAssignResult(Msg("1")).Success
            && ReportAssignmentService.ParseAssignResult(Msg("2")).Success
            && ReportAssignmentService.ParseAssignResult(Rows(new { MSG_CODE = 1 })).Success
            && !ReportAssignmentService.ParseAssignResult(Msg("0")).Success
            && !ReportAssignmentService.ParseAssignResult("{\"result\":\"\"}").Success
            && !ReportAssignmentService.ParseAssignResult("<html>").Success,
            "Assignment success needs MSG_CODE 1 or 2");
        Check(ReportAssignmentService.IsValidRevokeResponse(RevokeOk)
            && ReportAssignmentService.IsValidRevokeResponse("{\"result\":\"1\"}")
            && !ReportAssignmentService.IsValidRevokeResponse(RevokeFail)
            && !ReportAssignmentService.IsValidRevokeResponse("{\"error_code\":0,\"error_msg\":\"ORA-01403\"}")
            && !ReportAssignmentService.IsValidRevokeResponse("{\"result\":\"0\"}")
            && !ReportAssignmentService.IsValidRevokeResponse(""),
            "Revoke success needs error_code 0 without an Oracle error");
    }

    private static void PeriodConfigIsReadTolerantly()
    {
        List<JsonElement> Parse(string json) { using var d = JsonDocument.Parse(json); return d.RootElement.EnumerateArray().Select(e => e.Clone()).ToList(); }
        var lower = ReportAssignmentService.ParsePeriodConfig(Parse("[{\"start_day\":\"15\",\"start_month\":1,\"start_year\":\"1\"}]"));
        var partial = ReportAssignmentService.ParsePeriodConfig(Parse("[{\"PERIOD_TYPE\":2,\"START_DAY\":1,\"START_MONTH\":null}]"));
        var none = ReportAssignmentService.ParsePeriodConfig(Parse("[{\"PERIOD_ID\":282}]"));
        var empty = ReportAssignmentService.ParsePeriodConfig(new List<JsonElement>());
        Check(lower.Config == new AssignmentPeriodConfig(15, 1, 1) && partial.Config == new AssignmentPeriodConfig(1, 0, 1)
            && none.Config == null && none.Problem.Contains("PERIOD_ID") && empty.Config == null && empty.Problem.Contains("0 dòng"),
            "Period config accepts any column casing and blanks, and explains why it could not be read");
    }

    private static void FormsKeepTreeGroups()
    {
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(new object[]
        {
            new { KEY = "10", PARENT = "0", TITLE = "Chỉ tiêu KTXH", IS_GROUP = "1" },
            new { KEY = "11", PARENT = "10", TITLE = "Tuần", IS_GROUP = "1" },
            new { KEY = "10634856", PARENT = "11", TITLE = "CTKTXH_TUAN - Báo cáo tuần", OBJ_CODE = "CTKTXH_TUAN", SUBMIT_TYPE = "6", IS_GROUP = "0" },
            new { KEY = "10634610", PARENT = "99", TITLE = "Báo cáo ngày", OBJ_CODE = "CTKTXH_NGAY", SUBMIT_TYPE = 5, IS_GROUP = "0" }
        }));
        var forms = ReportAssignmentService.BuildForms(doc.RootElement.EnumerateArray().Select(e => e.Clone()).ToList());
        var week = forms.Single(f => f.ObjId == "10634856");
        Check(forms.Count == 2 && week.Group == "Tuần" && week.Name == "Báo cáo tuần" && week.Kind == AssignmentPeriodKind.Week
            && forms.Single(f => f.ObjId == "10634610").Group == "Khác",
            "Assignment forms use the nearest tree group and strip the code prefix");
    }

    private static async Task NonAggregateAccountsCannotAssignAsync()
    {
        await using var server = new LocalRestServer(200, "{\"result\":[]}");
        var service = new ReportAssignmentService();
        var failed = false;
        try { await service.LoadFormsAsync(Session(server.Url, "donvi.nhapdulieu")); }
        catch (InvalidOperationException ex) { failed = ex.Message == ReportAssignmentService.PermissionMessage; }
        Check(failed && server.Requests.Count == 0 && !Session(server.Url, "donvi.guibaocao").IsAssignmentAllowed
            && Session(server.Url, "donvi.tonghop").IsAssignmentAllowed,
            "Only Admin and Aggregate accounts can assign or revoke reports");
    }

    private static async Task RecipientsMergeOrgTypesAsync()
    {
        await using var server = new LocalRestServer(200, body => Parse(body).Options["[1]"] switch
        {
            "0" => Rows(new { ORG_ID = "501", ORG_NAME = "/Tỉnh/Sở A", IS_SEND = "0" }, new { ORG_ID = "123", ORG_NAME = "Chính mình", IS_SEND = "0" }),
            "2" => Rows(new { ORG_ID = "501", ORG_NAME = "/Tỉnh/Sở A", IS_SEND = "1" }, new { ORG_ID = 502, ORG_NAME = "Sở B", ORG_CODE = "SB", IS_SEND = 0 }),
            _ => Rows()
        });
        var orgs = await new ReportAssignmentService().LoadRecipientsAsync(Session(server.Url), "10634856");
        Check(server.Requests.Count == 7 && orgs.Count == 2 && orgs[0].Name == "Sở A" && orgs[0].IsSent
            && orgs[1].OrgId == "502" && !orgs[1].IsSent && server.Requests.All(r => Parse(r.Body).Options["[3]"] == "10634856"),
            "Assignment recipients merge every org type, keep IS_SEND and skip the assigning unit");
    }

    private static AssignmentForm Form => new("10634856", "CTKTXH_TUAN", "Báo cáo tuần", "Tuần", "6");

    private static async Task AssignGroupsByReportTypeAsync()
    {
        await using var server = new LocalRestServer(200, body => Parse(body) is var call && call.Sql == "FNC019_S12_V3" ? Rows()
            : call.Param.EndsWith("$3") ? Msg("0") : Msg("1"));
        var (periods, _) = ReportAssignmentPeriods.Generate(AssignmentPeriodKind.Week, new AssignmentPeriodRange(2026, 49, 2026, 50));
        var request = new AssignmentRequest(Form, AssignmentPeriodKind.Week, "707", periods,
            new[] { new AssignmentTarget("501", "1"), new AssignmentTarget("502", "3"), new AssignmentTarget("503", "1") },
            new DateTime(2026, 12, 1), new DateTime(2026, 12, 31, 23, 59, 59), IsAuto: true, SendNotification: false);
        var logs = new List<string>();
        var result = await new ReportAssignmentService().AssignAsync(Session(server.Url), request, logs.Add);
        var calls = server.Requests.Select(r => Parse(r.Body)).Where(c => c.Sql != "FNC019_S12_V3").ToList();
        var first = calls[0];
        using var inner = JsonDocument.Parse(first.Param[..first.Param.IndexOf('$')]);
        var root = inner.RootElement;
        Check(result is { Total: 4, Success: 2, Failed: 2 } && calls.All(c => c.Func == "ajaxCALL_SP_S" && c.Sql == "FNC001_P15H")
            && first.Param.EndsWith("$777$1")
            && string.Join(",", root.GetProperty("ORG").EnumerateArray().Select(o => o.GetProperty("KEY").GetString())) == "501,503"
            && root.GetProperty("ORG")[0].GetProperty("IS_SEND").GetString() == "0"
            && root.GetProperty("ASSIGN_ORG").GetString() == "123" && root.GetProperty("PERIOD_ID").GetString() == "707"
            && root.GetProperty("IS_AUTO").GetString() == "1" && root.GetProperty("TIME_ID").GetString() == "2026049"
            && root.GetProperty("INPUT_FR").GetString() == "30/11/2026"
            && root.GetProperty("START_DATE").GetString() == "01/12/2026 00:00:00"
            && root.GetProperty("END_DATE").GetString() == "31/12/2026 23:59:59"
            && root.GetProperty("OBJ_ID")[0].GetProperty("OBJ_ID").GetString() == "10634856"
            && calls.Count(c => c.Param.EndsWith("$777$3")) == 2,
            "Assignment sends one FNC001_P15H per period and report type, as the IOC web does");
    }

    private static async Task AssignStopsWhenSessionExpiresAsync()
    {
        await using var server = new LocalRestServer(401, "{}");
        var (periods, _) = ReportAssignmentPeriods.Generate(AssignmentPeriodKind.Week, new AssignmentPeriodRange(2026, 40, 2026, 45));
        var request = new AssignmentRequest(Form, AssignmentPeriodKind.Week, "707", periods, new[] { new AssignmentTarget("501", "1") },
            new DateTime(2026, 12, 1), new DateTime(2026, 12, 2), false, false);
        var aborted = false;
        try { await new ReportAssignmentService().AssignAsync(Session(server.Url), request, _ => { }); }
        catch (AssignmentAbortException) { aborted = true; }
        Check(aborted && server.Requests.Count == 1, "Assignment stops at the first expired-session response");
    }

    private static async Task AssignOnlyAdjustsTimeWhenPeriodExistsAsync()
    {
        await using var server = new LocalRestServer(200, body => Parse(body).Sql switch
        {
            // Đơn vị 501 đã được giao tuần 49; tuần 50 chưa ai được giao.
            "FNC019_S12_V3" => Parse(body).Options["[5]"] == "2026049"
                ? Rows(new { ID = "g1", ORG_ID = "501", OBJ_ID = "10634856", TIME_ID = "2026049", OR_OBJECT_ORG_ID = "91",
                    OR_OBJECT_ORG_TYPE = "3", SHOW_TIME = "0", ASSIGN_TIME = "0" })
                : Rows(),
            _ => Msg("1")
        });
        var (periods, _) = ReportAssignmentPeriods.Generate(AssignmentPeriodKind.Week, new AssignmentPeriodRange(2026, 49, 2026, 50));
        var request = new AssignmentRequest(Form, AssignmentPeriodKind.Week, "707", periods,
            new[] { new AssignmentTarget("501", "1"), new AssignmentTarget("502", "1") },
            new DateTime(2026, 12, 1), new DateTime(2026, 12, 31, 23, 59, 59), false, false);
        var result = await new ReportAssignmentService().AssignAsync(Session(server.Url), request, _ => { });
        var calls = server.Requests.Select(r => Parse(r.Body)).ToList();
        string Orgs(string param)
        {
            using var doc = JsonDocument.Parse(param[..param.IndexOf('$')]);
            return string.Join(",", doc.RootElement.GetProperty("ORG").EnumerateArray().Select(o => o.GetProperty("KEY").GetString()));
        }
        var assigns = calls.Where(c => c.Sql == "FNC001_P15H").Select(c => Orgs(c.Param)).ToList();
        using var update = JsonDocument.Parse(calls.Single(c => c.Sql == "FNC019_P02").Param);
        var data = update.RootElement;
        Check(result is { Total: 3, Success: 3, Failed: 0 } && string.Join("|", assigns) == "502|501,502"
            && data.GetProperty("ID").GetString() == "g1" && data.GetProperty("ORG_ID").GetString() == "501"
            && data.GetProperty("QUES_TYPE").GetString() == "3" && data.GetProperty("OR_OBJECT_ORG_ID").GetString() == "91"
            && data.GetProperty("FROM_DATE").GetString() == "01/12/2026 00:00:00"
            && data.GetProperty("TO_DATE").GetString() == "31/12/2026 23:59:59",
            "Assigning an existing period only changes its open/close time and assigns just the missing units");
    }

    private static async Task AssignSkipsPeriodWhenExistingCannotBeCheckedAsync()
    {
        await using var server = new LocalRestServer(200, body => Parse(body).Sql == "FNC019_S12_V3" ? "{\"result\":\"\"}" : Msg("1"));
        var (periods, _) = ReportAssignmentPeriods.Generate(AssignmentPeriodKind.Week, new AssignmentPeriodRange(2026, 49, 2026, 49));
        var request = new AssignmentRequest(Form, AssignmentPeriodKind.Week, "707", periods, new[] { new AssignmentTarget("501", "1") },
            new DateTime(2026, 12, 1), new DateTime(2026, 12, 2), false, false);
        var result = await new ReportAssignmentService().AssignAsync(Session(server.Url), request, _ => { });
        Check(result is { Total: 1, Success: 0, Failed: 1 } && server.Requests.Count == 1,
            "Assignment does not write when it cannot tell whether the period is already assigned");
    }

    private static object Assigned(string org, string grant, string time = "2026049") => new
    {
        ORG_ID = org, INPUT_GRANT_ID = grant, OBJ_ID = "10634856", TIME_ID = time, START_DATE1 = "01/12/2026 00:00:00",
        END_DATE1 = "31/12/2026 23:59:59", SHOW_TIME = "0", OBJ_TYPE = "1", OR_OBJECT_ORG_ID = "9" + grant, STATE_ID = "1"
    };

    private static async Task RevokeOnlySelectedOrgsAsync()
    {
        var revoked = false;
        await using var server = new LocalRestServer(200, body =>
        {
            var call = Parse(body);
            if (call.Sql == "FNC001_S13") return revoked ? Rows(Assigned("502", "g2")) : Rows(Assigned("501", "g1"), Assigned("502", "g2"), Assigned("501", "g9", "2026050"));
            if (call.Sql == "FNC019_S12_V3") return Rows();
            revoked = true;
            return RevokeOk;
        });
        var (periods, _) = ReportAssignmentPeriods.Generate(AssignmentPeriodKind.Week, new AssignmentPeriodRange(2026, 49, 2026, 49));
        var result = await new ReportAssignmentService { RetryDelay = TimeSpan.Zero }
            .RevokeAsync(Session(server.Url), new RevokeRequest(Form, "707", periods, new[] { "501" }), _ => { });
        var writes = server.Requests.Select(r => Parse(r.Body)).Where(c => c.Sql == "FNC019_P01").ToList();
        var parts = writes.Single().Param.Split('$');
        using var payload = JsonDocument.Parse(parts[1]);
        var s13 = server.Requests.Select(r => Parse(r.Body)).First(c => c.Sql == "FNC001_S13");
        Check(result is { Total: 1, Success: 1, Failed: 0 } && parts[0] == "85" && parts[2] == "2026049" && parts[3] == "777"
            && payload.RootElement.GetProperty("ids").GetString() == ",g1,"
            && payload.RootElement.GetProperty("selecteds")[0].GetProperty("or_object_org_id").GetString() == "9g1"
            && s13.Options["[0]"] == "123" && s13.Options["[1]"] == "10634856" && s13.Options["[2]"] == "2026049",
            "Revoke only sends grants of the selected units for the period being revoked");
    }

    private static async Task RevokeSweepCountsLeftoverAsFailureAsync()
    {
        var writes = 0;
        await using var server = new LocalRestServer(200, body =>
        {
            var call = Parse(body);
            if (call.Sql == "FNC001_S13") return Rows(Assigned("501", "g1"));
            if (call.Sql == "FNC019_S12_V3") return Rows();
            return ++writes == 1 ? RevokeOk : RevokeFail; // máy chủ báo thành công nhưng bản giao vẫn còn
        });
        var (periods, _) = ReportAssignmentPeriods.Generate(AssignmentPeriodKind.Week, new AssignmentPeriodRange(2026, 49, 2026, 49));
        var logs = new List<string>();
        var result = await new ReportAssignmentService { RetryDelay = TimeSpan.Zero }
            .RevokeAsync(Session(server.Url), new RevokeRequest(Form, "707", periods, new[] { "501" }), logs.Add);
        Check(result is { Total: 1, Success: 0, Failed: 1 } && writes == 4 && logs.Any(l => l.Contains("còn sót")),
            "Revoke rechecks the server and reports a grant that is still assigned as failed");
    }

    private static async Task ViewModelPreselectsOnlyForAssignAsync()
    {
        await using var server = new LocalRestServer(200, body => Parse(body).Sql switch
        {
            "FNC001_S18" => Rows(new { PERIOD_TYPE = 6, START_DAY = 1, START_MONTH = 1, START_YEAR = 1 }),
            "FNC001_S19" => Rows(new { ORG_ID = "501", ORG_NAME = "Sở A", IS_SEND = "1" }, new { ORG_ID = "502", ORG_NAME = "Sở B", IS_SEND = "0" }),
            _ => Rows()
        });
        var session = Session(server.Url);
        async Task<ReportAssignmentViewModel> Load(bool revoke)
        {
            var vm = new ReportAssignmentViewModel(session, revoke);
            vm.SetForms(new[] { Form });
            vm.SelectedForm = Form;
            for (var i = 0; i < 200 && (vm.IsLoading || vm.Recipients.Count == 0); i++) await Task.Delay(25);
            return vm;
        }
        var assign = await Load(false);
        var revoke = await Load(true);
        var assignReady = assign.Prepare();
        var revokeBlocked = revoke.Prepare();
        revoke.Recipients[1].IsSelected = true;
        var revokeReady = revoke.Prepare();
        Check(assign.PeriodId == "707" && assign.PeriodConfigText.Contains("tháng 1")
            && assign.Recipients.Single(r => r.IsSelected).Org.OrgId == "501" && assignReady.Run != null
            && assignReady.Summary.Contains("Đơn vị nhận: 1")
            && revoke.Recipients.All(r => r.Org.OrgId == "502" ? r.IsSelected : !r.IsSelected)
            && revokeBlocked.Run == null && revokeBlocked.Error.Contains("Chưa chọn")
            && revokeReady.Run != null && revokeReady.Summary.Contains("sẽ bị xóa"),
            "Assignment window preselects assigned units, while revoke starts with nothing selected");
    }
}
