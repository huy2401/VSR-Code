using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using VSR.Helpers;
using VSR.Models;

namespace VSR.Services;

public sealed record ReportScheduleFailure(ReportItem Report, string Message);
public sealed record ReportScheduleBatchResult(IReadOnlyList<ReportItem> SuccessfulReports,
    IReadOnlyList<ReportScheduleFailure> Failures, int SkippedCount);

public sealed class ReportScheduleService
{
    public async Task<(bool Success, string Message)> UpdateAsync(AuthSession session, ReportItem report,
        DateTime openAt, DateTime closeAt)
    {
        if (!session.IsAuthenticated) return (false, IocResponse.SessionExpiredMessage);
        if (!session.CanAdjustReportSchedule) return (false, "Chỉ tài khoản Admin được điều chỉnh thời gian báo cáo.");
        if (report.IsGroupHeader || (!report.IsExpiredReport && !report.IsApprovalCategory)) return (false, "Chỉ điều chỉnh báo cáo trong mục Duyệt báo cáo hoặc Báo cáo hết hạn.");
        var validation = ReportScheduleInput.Validate(openAt, closeAt, DateTime.Now);
        if (validation.Length > 0) return (false, validation);
        if (new[] { session.TenantId, session.OrgId, report.InputGrantId, report.ObjId, report.TimeId, report.TargetOrgId }
            .Any(id => string.IsNullOrWhiteSpace(id) || id is "0" or "-1"))
            return (false, "Thiếu mã báo cáo, kỳ, đơn vị hoặc mã phân công để điều chỉnh.");

        try
        {
            // S12 is already used by VSRtool with -1 for both period-type filters.
            // Refresh the mapping on every update: P02 can change OR_OBJECT_ORG_ID.
            var rows = await IocResponse.ExecuteRestServiceQueryAsync(session, new RestServicePayload
            {
                Func = "ajaxExecuteQueryO", Fcode = "FNC019", Uuid = session.Uuid,
                Params = new List<object?> { "", "FNC019_S12_V3", null },
                Options = new List<QueryOption>
                {
                    new() { Name = "[0]", Value = session.TenantId },
                    new() { Name = "[1]", Value = $",{report.ObjId}," },
                    new() { Name = "[2]", Value = session.OrgId },
                    new() { Name = "[3]", Value = "-1" }, new() { Name = "[4]", Value = "-1" },
                    new() { Name = "[5]", Value = report.TimeId }, new() { Name = "[6]", Value = report.TimeId },
                    new() { Name = "[7]", Value = "-1" }, new() { Name = "[8]", Value = "-1" },
                    new() { Name = "[9]", Value = "" }
                }
            });
            string Id(JsonElement row, string field) => IocResponse.NormalizeIdString(IocResponse.GetString(row, field));
            var matches = rows.Where(row => Id(row, "ID") == report.InputGrantId && Id(row, "OBJ_ID") == report.ObjId
                && Id(row, "TIME_ID") == report.TimeId && Id(row, "ORG_ID") == report.TargetOrgId
                && Id(row, "TENANT_ID") == session.TenantId).ToList();
            if (matches.Count != 1)
                return (false, "Không tìm thấy duy nhất bản phân công phù hợp trong phạm vi đơn vị của tài khoản. Hãy tải lại danh sách hoặc kiểm tra quyền quản lý báo cáo đã giao.");
            var (payload, error) = BuildUpdatePayload(session, matches[0], report.InputGrantId, report.TargetOrgId,
                report.ObjId, openAt, closeAt);
            if (payload == null) return (false, error);
            using var client = IocHttp.CreateClient(session, TimeSpan.FromSeconds(25));
            client.DefaultRequestHeaders.Add("Cookie", session.CookieString);
            client.DefaultRequestHeaders.Add("X-Requested-With", "XMLHttpRequest");
            using var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            using var response = await client.PostAsync(session.ApiUrl, content);
            var body = await response.Content.ReadAsStringAsync();
            if (response.StatusCode == HttpStatusCode.Forbidden) return (false, "IOC từ chối quyền điều chỉnh thời gian báo cáo của tài khoản.");
            if (IocResponse.IsSessionExpiredResponse(response, body)) return (false, IocResponse.SessionExpiredMessage);
            if (!response.IsSuccessStatusCode) return (false, $"Không thể điều chỉnh: HTTP {(int)response.StatusCode}.");
            var result = IocSaveResponse.Parse(body);
            return result.Success ? (true, "Đã cập nhật thời gian mở và kết thúc báo cáo.") : result;
        }
        catch (Exception ex) { return (false, IocResponse.FormatExceptionError(ex, "Không thể điều chỉnh thời gian báo cáo")); }
    }

    /// <summary>Gói FNC019_P02 (hộp "Cấu hình thực hiện báo cáo" của web) từ một dòng FNC019_S12_V3; giữ nguyên phương thức.</summary>
    internal static (RestServicePayload? Payload, string Error) BuildUpdatePayload(AuthSession session, JsonElement current,
        string grantId, string orgId, string objId, DateTime openAt, DateTime closeAt)
    {
        var objectOrgId = IocResponse.NormalizeIdString(IocResponse.GetString(current, "OR_OBJECT_ORG_ID"));
        var reportType = IocResponse.GetString(current, "OR_OBJECT_ORG_TYPE");
        if (string.IsNullOrWhiteSpace(objectOrgId) || objectOrgId is "0" or "-1" || reportType is not ("1" or "2" or "3" or "4"))
            return (null, "Máy chủ chưa trả đủ mã phân quyền đơn vị hoặc kiểu báo cáo; chưa thể điều chỉnh thời gian.");
        var data = new Dictionary<string, string>
        {
            ["ID"] = grantId,
            ["FROM_DATE"] = openAt.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture),
            ["TO_DATE"] = closeAt.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture),
            ["ORG_ID"] = orgId, ["OBJ_ID_ORG"] = objId,
            ["OR_OBJECT_ORG_ID"] = objectOrgId, ["QUES_TYPE"] = reportType,
            ["ASSIGN_TIME"] = IocResponse.GetString(current, "ASSIGN_TIME", "0"),
            ["TENANT_ID"] = session.TenantId, ["SHOW_TIME"] = IocResponse.GetString(current, "SHOW_TIME", "0"),
            ["OR_OBJ_ORG"] = JsonSerializer.Serialize(new[] { new { ORG_ID = orgId, OBJ_ID = objId, TYPE = reportType } })
        };
        return (new RestServicePayload
        {
            Func = "ajaxCALL_SP_S", Fcode = "FNC019", Uuid = session.Uuid,
            Params = new List<object?> { "FNC019_P02", JsonSerializer.Serialize(data) }
        }, "");
    }

    public async Task<ReportScheduleBatchResult> UpdateManyAsync(AuthSession session, IEnumerable<ReportItem> reports,
        DateTime openAt, DateTime closeAt)
    {
        var selected = reports.Distinct().ToList();
        var eligible = selected.Where(r => !r.IsGroupHeader && (r.IsExpiredReport || r.IsApprovalCategory))
            .DistinctBy(r => r.InputGrantId).ToList();
        using var gate = new SemaphoreSlim(4);
        var outcomes = await Task.WhenAll(eligible.Select(async report =>
        {
            await gate.WaitAsync();
            try
            {
                var result = await UpdateAsync(session, report, openAt, closeAt);
                return (Report: report, result.Success, result.Message);
            }
            finally { gate.Release(); }
        }));
        return new ReportScheduleBatchResult(outcomes.Where(r => r.Success).Select(r => r.Report).ToList(),
            outcomes.Where(r => !r.Success).Select(r => new ReportScheduleFailure(r.Report, r.Message)).ToList(), selected.Count - eligible.Count);
    }
}
