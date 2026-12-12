using System.Globalization;
using System.Text.Json;
using VSR.Helpers;
using VSR.Models;
using VSR.Services;
using VSR.ViewModels;
using LocalRestServer = OrganizationServiceTests.LocalRestServer;

internal static class ReportScheduleTests
{
    private static readonly DateTime OpenAt = DateTime.Today.AddDays(-7);
    private static readonly DateTime CloseAt = DateTime.Today.AddDays(7).AddHours(23).AddMinutes(59).AddSeconds(59);
    private static readonly string SuccessResponse = JsonSerializer.Serialize(new { result = JsonSerializer.Serialize(new { MSG_CODE = "1", MSG_TEXT = "Cập nhật báo cáo thành công!", VAL = "" }) });

    public static async Task RunAsync()
    {
        await PermissionAndValidation();
        await ScopedPayloadPreservesAssignment();
        await InvalidMappingsNeverWrite();
        await ServerMustConfirm();
        await BatchSelectionAndPartialFailure();
    }

    private static void Check(bool passed, string message)
    {
        if (!passed) throw new InvalidOperationException(message);
    }

    private static AuthSession Session(string url, string username = "fixture.admin") => new()
    {
        ApiUrl = url, Username = username, OrgType = "7", CookieString = "session=synthetic-schedule",
        Uuid = "synthetic-schedule-uuid", OrgId = "123", TenantId = "85"
    };

    internal static ReportItem Report(string grant = "501", string obj = "456") => new()
    {
        InputGrantId = grant, ObjId = obj, TimeId = "2026040", TargetOrgId = "789",
        Category = ReportCategoryType.Tracking, StateId = 7, ObjName = "Fixture " + obj,
        TimeName = "Tuần 40", ReportOrgName = "Fixture unit",
        StartDate = OpenAt.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture),
        EndDate = DateTime.Today.AddDays(-1).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
    };

    private static Dictionary<string, string> Mapping(ReportItem report, string type = "3") => new()
    {
        ["ID"] = report.InputGrantId, ["OBJ_ID"] = report.ObjId, ["TIME_ID"] = report.TimeId,
        ["ORG_ID"] = report.TargetOrgId, ["TENANT_ID"] = "85", ["STATE_ID"] = "7",
        ["OR_OBJECT_ORG_ID"] = "9001", ["OR_OBJECT_ORG_TYPE"] = type, ["SHOW_TIME"] = "1", ["ASSIGN_TIME"] = "0"
    };

    private static string Rows(params Dictionary<string, string>[] rows) => JsonSerializer.Serialize(new { result = JsonSerializer.Serialize(rows) });
    private static bool IsWrite(string body)
    {
        using var json = JsonDocument.Parse(body);
        return json.RootElement.GetProperty("params")[0].GetString() == "FNC019_P02";
    }

    private static async Task PermissionAndValidation()
    {
        await using var server = new LocalRestServer(200, "{\"result\":[]}");
        var service = new ReportScheduleService();
        foreach (var name in new[] { "fixture.nhap", "fixture.gui", "fixture.tonghop", "fixture.tong_hop", "fixture.tong.hop" })
        {
            var result = await service.UpdateAsync(Session(server.Url, name), Report(), OpenAt, CloseAt);
            Check(!result.Success && result.Message.Contains("Admin"), "Unprivileged schedule update was accepted");
        }
        foreach (var name in new[] { "fixture.admin", "hatinh.adm1" })
            Check(Session(server.Url, name).CanAdjustReportSchedule, "Admin role cannot adjust schedules");
        var aggregate = Session(server.Url, "fixture"); aggregate.OrgType = "2";
        Check(!aggregate.CanAdjustReportSchedule
            && !(await service.UpdateAsync(aggregate, Report(), OpenAt, CloseAt)).Success,
            "Aggregate role inferred from organization type could adjust schedules");
        var blockedBatch = await service.UpdateManyAsync(Session(server.Url, "fixture.tonghop"),
            new[] { Report(), Report("502", "457") }, OpenAt, CloseAt);
        Check(blockedBatch.SuccessfulReports.Count == 0 && blockedBatch.Failures.Count == 2,
            "Aggregate bulk schedule adjustment was accepted");
        var invalidSession = Session(server.Url); invalidSession.CookieString = "";
        Check(!(await service.UpdateAsync(invalidSession, Report(), OpenAt, CloseAt)).Success, "Unauthenticated schedule update accepted");
        foreach (var (start, end) in new[] { (CloseAt, OpenAt), (OpenAt, OpenAt) })
            Check(!(await service.UpdateAsync(Session(server.Url), Report(), start, end)).Success, "Invalid/past date range accepted");
        var active = Report(); active.EndDate = CloseAt.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture);
        var missing = Report(); missing.InputGrantId = "";
        foreach (var report in new[] { active, missing, new ReportItem { IsGroupHeader = true } })
            Check(!(await service.UpdateAsync(Session(server.Url), report, OpenAt, CloseAt)).Success, "Ineligible/incomplete report was accepted");
        Check(server.Requests.Count == 0, "Invalid permission/report/date input reached IOC");
        Check(ReportScheduleInput.TryParse("06/10/2026", true, out var endOfDay) && endOfDay == new DateTime(2026, 10, 6, 23, 59, 59), "Date-only close time is not end of day");
        Check(!ReportScheduleInput.TryParse("31/02/2026", false, out _), "Invalid calendar date accepted");
        Console.WriteLine("PASS: Schedule permissions, expired-report eligibility and date validation block invalid writes");
    }

    private static async Task ScopedPayloadPreservesAssignment()
    {
        var report = Report();
        var refreshedId = 9001;
        var type = "3";
        await using var server = new LocalRestServer(200, body =>
        {
            if (IsWrite(body)) return SuccessResponse;
            var row = Mapping(report, type); row["OR_OBJECT_ORG_ID"] = refreshedId.ToString();
            // Another organization's assignment for the same report/period must never be selected.
            var other = Mapping(report); other["ORG_ID"] = "999"; other["OR_OBJECT_ORG_ID"] = "9999";
            return Rows(other, row);
        });
        foreach (var name in new[] { "fixture.admin", "hatinh.adm1" })
        {
            var session = Session(server.Url, name);
            Check((await new ReportScheduleService().UpdateAsync(session, report, OpenAt, CloseAt)).Success, "Valid schedule change failed");
            var query = server.Requests[^2]; var write = server.Requests[^1];
            Check(query.Cookie == session.CookieString && write.Cookie == session.CookieString, "Schedule request lost session cookie");
            using var q = JsonDocument.Parse(query.Body);
            Check(q.RootElement.GetProperty("params")[1].GetString() == "FNC019_S12_V3", "Wrong schedule metadata query");
            var options = q.RootElement.GetProperty("options").EnumerateArray().ToDictionary(x => x.GetProperty("name").GetString()!, x => x.GetProperty("value").GetString());
            Check(options["[0]"] == "85" && options["[1]"] == ",456," && options["[2]"] == "123" && options["[5]"] == "2026040" && options["[6]"] == "2026040", "Schedule query leaked report/period/organization scope");
            using var w = JsonDocument.Parse(write.Body);
            Check(w.RootElement.GetProperty("fcode").GetString() == "FNC019" && w.RootElement.GetProperty("func").GetString() == "ajaxCALL_SP_S" && w.RootElement.GetProperty("uuid").GetString() == session.Uuid, "Wrong schedule command/authentication");
            using var data = JsonDocument.Parse(w.RootElement.GetProperty("params")[1].GetString()!);
            var d = data.RootElement;
            Check(d.GetProperty("ID").GetString() == report.InputGrantId && d.GetProperty("ORG_ID").GetString() == report.TargetOrgId && d.GetProperty("OBJ_ID_ORG").GetString() == report.ObjId, "Schedule update targets wrong assignment");
            Check(d.GetProperty("OR_OBJECT_ORG_ID").GetString() == refreshedId.ToString() && d.GetProperty("QUES_TYPE").GetString() == type && d.GetProperty("SHOW_TIME").GetString() == "1" && d.GetProperty("ASSIGN_TIME").GetString() == "0", "Schedule update changed report type/flags or reused stale metadata");
            Check(d.GetProperty("FROM_DATE").GetString() == OpenAt.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture) && d.GetProperty("TO_DATE").GetString() == CloseAt.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture), "Schedule dates have wrong format");
            using var unit = JsonDocument.Parse(d.GetProperty("OR_OBJ_ORG").GetString()!);
            Check(unit.RootElement.GetArrayLength() == 1 && unit.RootElement[0].GetProperty("ORG_ID").GetString() == report.TargetOrgId && unit.RootElement[0].GetProperty("TYPE").GetString() == type, "Nested schedule organization payload changed");
            refreshedId++; type = "1";
        }
        Check(server.Requests.Count == 4, "Schedule update did not refresh metadata each time");
        Console.WriteLine("PASS: Admin schedule commands use exact assignment, refreshed metadata and preserved report type");
    }

    private static async Task InvalidMappingsNeverWrite()
    {
        foreach (var field in new[] { "ID", "OBJ_ID", "TIME_ID", "ORG_ID", "TENANT_ID", "OR_OBJECT_ORG_ID", "OR_OBJECT_ORG_TYPE", "duplicate", "empty" })
        {
            var report = Report(); var row = Mapping(report);
            if (field is not ("duplicate" or "empty")) row[field] = field == "OR_OBJECT_ORG_ID" ? "" : "999";
            var response = field == "empty" ? Rows() : field == "duplicate" ? Rows(row, row) : Rows(row);
            await using var server = new LocalRestServer(200, response);
            Check(!(await new ReportScheduleService().UpdateAsync(Session(server.Url), report, OpenAt, CloseAt)).Success, "Bad schedule mapping accepted: " + field);
            Check(server.Requests.Count == 1 && !IsWrite(server.Requests[0].Body), "Invalid/ambiguous assignment issued P02: " + field);
        }
        Console.WriteLine("PASS: Missing, cross-scope, duplicate and approved assignments never issue schedule writes");
    }

    private static async Task ServerMustConfirm()
    {
        var report = Report();
        foreach (var (status, body) in new[]
        {
            (200, "{\"result\":{\"MSG_CODE\":\"0\",\"MSG_TEXT\":\"Không có quyền\"}}"),
            (200, "{\"result\":{\"MSG_CODE\":\"-1\"}}"), (200, "{\"result\":[]}"),
            (200, "invalid-json"), (403, "forbidden"), (401, "expired"), (503, "unavailable")
        })
        {
            await using var server = new LocalRestServer(request => IsWrite(request) ? (status, body) : (200, Rows(Mapping(report))));
            var result = await new ReportScheduleService().UpdateAsync(Session(server.Url), report, OpenAt, CloseAt);
            Check(!result.Success && server.Requests.Count == 2, "Schedule HTTP/business/JSON rejection falsely reported success");
            if (status == 403) Check(result.Message.Contains("quyền"), "IOC permission rejection was hidden");
        }
        Console.WriteLine("PASS: Schedule writes require server success confirmation; permission/session/HTTP/JSON failures stay failures");
    }

    private static async Task BatchSelectionAndPartialFailure()
    {
        var first = Report(); var second = Report("502", "457"); var uncheckedReport = Report("503", "458");
        first.IsSelected = second.IsSelected = true;
        var group = new ReportItem { IsGroupHeader = true, IsExpanded = false, GroupChildren = new() { first, second, uncheckedReport } };
        var list = new ReportListViewModel(); list.ReplaceRows(new[] { group });
        Check(list.SelectedExpiredReportsCount == 2 && list.GetAllSelectedReports().Count == 2, "Collapsed group selected reports not counted correctly");
        await using var server = new LocalRestServer(200, body =>
        {
            using var doc = JsonDocument.Parse(body);
            if (!IsWrite(body)) return Rows(Mapping(first), Mapping(second), Mapping(uncheckedReport));
            using var data = JsonDocument.Parse(doc.RootElement.GetProperty("params")[1].GetString()!);
            return data.RootElement.GetProperty("ID").GetString() == "502" ? "{\"result\":{\"MSG_CODE\":\"0\",\"MSG_TEXT\":\"Fixture rejection\"}}" : SuccessResponse;
        });
        var result = await new ReportScheduleService().UpdateManyAsync(Session(server.Url), list.GetAllSelectedReports(), OpenAt, CloseAt);
        Check(result.SuccessfulReports.SequenceEqual(new[] { first }) && result.Failures.Count == 1 && result.Failures[0].Report == second && result.Failures[0].Message.Contains("Fixture rejection"), "Partial schedule batch result lost success/failure identity");
        Check(server.Requests.Count(IsWriteRequest) == 2 && server.Requests.Count == 4, "Batch updated unchecked reports or sent duplicate commands");
        var active = Report("504"); active.EndDate = CloseAt.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture);
        var skipped = await new ReportScheduleService().UpdateManyAsync(Session(server.Url), new[] { group, active }, OpenAt, CloseAt);
        Check(skipped.SkippedCount == 2 && skipped.SuccessfulReports.Count == 0 && server.Requests.Count == 4, "Ineligible group/active report was written");
        list.IsAllSelected = false;
        Check(list.SelectedExpiredReportsCount == 0 && list.GetAllSelectedReports().Count == 0, "Deselecting group retained schedule targets");
        Console.WriteLine("PASS: Schedule batches honor selected collapsed children and report partial failure without updating unchecked reports");
    }

    private static bool IsWriteRequest((string Path, string Cookie, string Body) request) => IsWrite(request.Body);
}
