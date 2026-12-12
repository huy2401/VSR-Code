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

/// <summary>Biểu mẫu có thể giao (lá của cây ASSIGN027).</summary>
public sealed record AssignmentForm(string ObjId, string Code, string Name, string Group, string SubmitType)
{
    public AssignmentPeriodKind? Kind => ReportAssignmentPeriods.FromSubmitType(SubmitType);
    public string DisplayText => string.IsNullOrWhiteSpace(Code) || Code == Name ? Name : $"{Code} - {Name}";
    public override string ToString() => DisplayText;
}

/// <summary>Đơn vị nhận (FNC001_S19). IsSent = IS_SEND=1 (đã được giao).</summary>
public sealed record AssignmentOrg(string OrgId, string Name, string Code, bool IsSent);

/// <summary>Kiểu giao cho từng đơn vị: 1 = Nhập liệu, 3 = Tổng hợp cha con.</summary>
public sealed record AssignmentTarget(string OrgId, string ReportTypeId);

public sealed record AssignmentRequest(AssignmentForm Form, AssignmentPeriodKind Kind, string PeriodId,
    IReadOnlyList<AssignmentPeriod> Periods, IReadOnlyList<AssignmentTarget> Targets,
    DateTime OpenAt, DateTime CloseAt, bool IsAuto, bool SendNotification);

public sealed record RevokeRequest(AssignmentForm Form, string PeriodId,
    IReadOnlyList<AssignmentPeriod> Periods, IReadOnlyCollection<string> TargetOrgIds);

public sealed record AssignmentRunResult(int Total, int Success, int Failed);

/// <summary>
/// Giao / thu hồi báo cáo hàng loạt — chuyển từ VSR Tool, bám theo web IOC (FNC001 / FNC019):
/// giao bằng FNC001_P15H, thu hồi bằng FNC019_P01. Đơn vị giao luôn là đơn vị của tài khoản đăng nhập
/// (giống web: ASSIGN_ORG = org_rid).
/// </summary>
public sealed class ReportAssignmentService
{
    public const string PermissionMessage = "Chỉ tài khoản Admin hoặc Tổng hợp được giao/thu hồi báo cáo.";
    private static readonly string[] RecipientOrgTypes = { "0", "1", "2", "3", "4", "5", "-1" };
    private const int RevokeChunkSize = 10;

    /// <summary>Thời gian chờ giữa các lần thử lại (test đặt 0).</summary>
    internal TimeSpan RetryDelay { get; init; } = TimeSpan.FromSeconds(1);

    private static void EnsureAllowed(AuthSession session)
    {
        if (!session.IsAuthenticated) throw new InvalidOperationException(IocResponse.SessionExpiredMessage);
        if (!session.IsAssignmentAllowed) throw new InvalidOperationException(PermissionMessage);
    }

    // ---------------------------------------------------------------- Tải dữ liệu

    /// <summary>Cây biểu mẫu ASSIGN027 (cboOrg = Tất cả) như web FNC001; nhóm = nút cha IS_GROUP gần nhất.</summary>
    public async Task<List<AssignmentForm>> LoadFormsAsync(AuthSession session, CancellationToken ct = default)
    {
        EnsureAllowed(session);
        object[] args = { session.TenantId, session.OrgId, "-1", "-1", session.TenantId, session.OrgId, "-1", "-1",
            session.TenantId, session.OrgId, "0", "0", "0", "0", "0", "0", "", "",
            session.TenantId, session.OrgId, session.TenantId, session.OrgId, "0", "0", "0", "0", "0", "0", "", "" };
        var rows = await IocResponse.ExecuteRestServiceQueryAsync(session, new RestServicePayload
        {
            Func = "ajaxExecuteQueryO", Fcode = "FNC001", Uuid = session.Uuid,
            Params = new List<object?> { "", "ASSIGN027", null },
            Options = args.Select((value, index) => new QueryOption { Name = $"[{index}]", Value = value }).ToList()
        }, ct, requireArrayResult: true);
        return BuildForms(rows);
    }

    internal static List<AssignmentForm> BuildForms(IEnumerable<JsonElement> rows)
    {
        var nodes = rows.Select(row => new
        {
            Key = IocResponse.NormalizeIdString(IocResponse.GetFirstNonEmpty(row, "KEY", "OBJ_ID", "ID")),
            Parent = IocResponse.NormalizeIdString(IocResponse.GetFirstNonEmpty(row, "PARENT", "PARENT_ID")),
            Title = IocResponse.GetFirstNonEmpty(row, "TITLE", "OBJ_NAME", "NAME"),
            Code = IocResponse.GetString(row, "OBJ_CODE"),
            IsGroup = IocResponse.GetString(row, "IS_GROUP") == "1",
            SubmitType = IocResponse.GetFirstNonEmpty(row, "SUBMIT_TYPE", "PERIOD_TYPE")
        }).Where(n => n.Key.Length > 0).ToList();
        var byKey = nodes.GroupBy(n => n.Key).ToDictionary(g => g.Key, g => g.First());
        string GroupOf(string parent)
        {
            for (var depth = 0; depth < 20 && byKey.TryGetValue(parent, out var p); depth++)
            {
                if (p.IsGroup && !string.IsNullOrWhiteSpace(p.Title)) return p.Title.Trim();
                parent = p.Parent;
            }
            return "Khác";
        }
        return nodes.Where(n => !n.IsGroup && n.Key.All(char.IsAsciiDigit) && !string.IsNullOrWhiteSpace(n.Title))
            .DistinctBy(n => n.Key)
            .Select(n =>
            {
                var (code, name) = CleanCodeAndName(n.Code, n.Title);
                return new AssignmentForm(n.Key, code, name, GroupOf(n.Parent), n.SubmitType);
            })
            .OrderBy(f => f.Group, StringComparer.CurrentCulture).ThenBy(f => f.DisplayText, StringComparer.CurrentCulture)
            .ToList();
    }

    internal static (string Code, string Name) CleanCodeAndName(string rawCode, string rawName)
    {
        var code = (rawCode ?? "").Trim();
        var name = (rawName ?? "").Trim();
        if (code.Length > 0 && name.StartsWith(code, StringComparison.OrdinalIgnoreCase))
        {
            var after = name[code.Length..].TrimStart();
            if (after.Length > 0 && after[0] is '-' or '–' or '—' or ':' or '_') after = after[1..].TrimStart();
            if (after.Length > 0) name = after;
        }
        return (code, name.Length == 0 ? code : name);
    }

    /// <summary>Đơn vị nhận của biểu mẫu (FNC001_S19 với các loại đơn vị như VSR Tool).</summary>
    public async Task<List<AssignmentOrg>> LoadRecipientsAsync(AuthSession session, string objId, CancellationToken ct = default)
    {
        EnsureAllowed(session);
        var map = new Dictionary<string, AssignmentOrg>(StringComparer.Ordinal);
        var order = new List<string>();
        foreach (var orgType in RecipientOrgTypes)
        {
            ct.ThrowIfCancellationRequested();
            var rows = await IocResponse.ExecuteRestServiceQueryAsync(session, new RestServicePayload
            {
                Func = "ajaxExecuteQueryO", Fcode = "FNC001", Uuid = session.Uuid,
                Params = new List<object?> { "", "FNC001_S19", null },
                Options = new List<QueryOption>
                {
                    new() { Name = "[0]", Value = session.OrgId }, new() { Name = "[1]", Value = orgType },
                    new() { Name = "[2]", Value = orgType }, new() { Name = "[3]", Value = objId },
                    new() { Name = "[4]", Value = "0" }, new() { Name = "[5]", Value = session.TenantId }
                }
            }, ct, requireArrayResult: true);
            foreach (var row in rows.Where(r => r.ValueKind == JsonValueKind.Object))
            {
                var id = IocResponse.NormalizeIdString(IocResponse.GetFirstNonEmpty(row, "ORG_ID", "KEY", "ID"));
                var name = IocResponse.GetFirstNonEmpty(row, "ORG_NAME", "TITLE", "NAME");
                if (id.Length == 0 || name.Length == 0 || id == session.OrgId) continue;
                var sent = IocResponse.GetString(row, "IS_SEND") == "1";
                if (map.TryGetValue(id, out var existing))
                {
                    if (sent && !existing.IsSent) map[id] = existing with { IsSent = true };
                    continue;
                }
                map[id] = new AssignmentOrg(id, CleanOrgName(name), IocResponse.GetString(row, "ORG_CODE"), sent);
                order.Add(id);
            }
        }
        return order.Select(id => map[id]).OrderBy(o => o.Name, StringComparer.CurrentCulture).ToList();
    }

    internal static string CleanOrgName(string raw)
    {
        var name = raw.Trim();
        var slash = name.LastIndexOf('/');
        return slash >= 0 && slash < name.Length - 1 ? name[(slash + 1)..].Trim() : name;
    }

    /// <summary>
    /// Cấu hình kỳ (FNC001_S18, giống web FNC001.renderInputFromTo) để tính Ngày bắt đầu/kết thúc.
    /// Config null kèm lý do khi không đọc được (lý do được ghi vào nhật ký để chẩn đoán).
    /// </summary>
    public async Task<(AssignmentPeriodConfig? Config, string Problem)> LoadPeriodConfigAsync(AuthSession session, string periodId, CancellationToken ct = default)
    {
        try
        {
            var rows = await IocResponse.ExecuteRestServiceQueryAsync(session, new RestServicePayload
            {
                Func = "ajaxExecuteQueryO", Fcode = "FNC001", Uuid = session.Uuid,
                Params = new List<object?> { "", "FNC001_S18", null },
                Options = new List<QueryOption> { new() { Name = "[0]", Value = periodId } }
            }, ct);
            return ParsePeriodConfig(rows);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (IocSessionClosedException) { throw; }
        catch (Exception ex) { return (null, $"lỗi truy vấn: {IocResponse.FormatExceptionError(ex)}"); }
    }

    internal static (AssignmentPeriodConfig? Config, string Problem) ParsePeriodConfig(IReadOnlyList<JsonElement> rows)
    {
        if (rows.Count == 0) return (null, "máy chủ trả về 0 dòng cho mã kỳ này");
        var row = rows[0];
        if (row.ValueKind != JsonValueKind.Object) return (null, $"dòng không phải đối tượng: {Shorten(row.GetRawText())}");
        // Tên cột không phân biệt hoa/thường; giá trị có thể là số hoặc chuỗi.
        int? Read(string field)
        {
            foreach (var p in row.EnumerateObject())
            {
                if (!string.Equals(p.Name, field, StringComparison.OrdinalIgnoreCase)) continue;
                var text = p.Value.ValueKind switch
                {
                    JsonValueKind.Number => p.Value.GetRawText(),
                    JsonValueKind.String => p.Value.GetString(),
                    _ => null
                };
                return decimal.TryParse(text?.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var v) ? (int)v : null;
            }
            return null;
        }
        int? day = Read("START_DAY"), month = Read("START_MONTH"), year = Read("START_YEAR");
        if (day == null && month == null && year == null)
            return (null, $"không có START_DAY/START_MONTH/START_YEAR: {Shorten(row.GetRawText())}");
        // Trường trống = giá trị mặc định của web (ngày 1, kỳ hiện tại, năm hiện tại).
        var config = new AssignmentPeriodConfig(Math.Clamp(day ?? 1, 0, 31), Math.Clamp(month ?? 0, 0, 12), Math.Max(year ?? 1, 0));
        return (config, "");
    }

    private static string Shorten(string text) => text.Length > 200 ? text[..200] + "…" : text;

    // ---------------------------------------------------------------- Giao báo cáo

    public async Task<AssignmentRunResult> AssignAsync(AuthSession session, AssignmentRequest request,
        Action<string> log, CancellationToken ct = default)
    {
        EnsureAllowed(session);
        if (request.Targets.Count == 0) throw new InvalidOperationException("Chưa chọn đơn vị nhận báo cáo.");
        if (request.CloseAt <= request.OpenAt) throw new InvalidOperationException("Thời gian đóng phải sau thời gian mở.");
        var groups = request.Targets.GroupBy(t => t.ReportTypeId).ToList();
        int total = 0, success = 0;
        log($"▶ Giao {request.Periods.Count} kỳ × {request.Targets.Count} đơn vị.");
        foreach (var p in request.Periods)
        {
            ct.ThrowIfCancellationRequested();
            // Kỳ đã giao cho đơn vị nào thì chỉ sửa thời gian mở/đóng của đơn vị đó.
            List<ExistingGrant> existing;
            try { existing = await FindExistingGrantsAsync(session, request, p, ct); }
            catch (Exception ex) when (ex is not (OperationCanceledException or AssignmentAbortException))
            {
                // Không biết đã giao hay chưa thì không giao, tránh giao đè.
                total += request.Targets.Count;
                log($"  ❌ {p.Label}: không kiểm tra được bản giao cũ nên bỏ qua kỳ này ({IocResponse.FormatExceptionError(ex)}).");
                continue;
            }
            var assigned = existing.Select(g => g.OrgId).ToHashSet(StringComparer.Ordinal);
            foreach (var group in groups)
            {
                var targets = group.Where(t => !assigned.Contains(t.OrgId)).ToList();
                if (targets.Count == 0) continue;
                ct.ThrowIfCancellationRequested();
                var typeName = group.Key == "3" ? "Tổng hợp cha con" : "Nhập liệu";
                var orgs = targets.Select(t => new { KEY = t.OrgId, IS_SEND = request.SendNotification ? "1" : "0" }).ToList();
                var inner = new Dictionary<string, object>
                {
                    ["SHOW_TIME"] = "0", ["ORG"] = orgs,
                    ["OBJ_ID"] = new[] { new { OBJ_ID = request.Form.ObjId } },
                    ["ASSIGN_ORG"] = session.OrgId, ["TENANT_ID"] = session.TenantId,
                    ["START_DATE"] = request.OpenAt.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture),
                    ["END_DATE"] = request.CloseAt.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture),
                    ["PERIOD_ID"] = request.PeriodId, ["IS_AUTO"] = request.IsAuto ? "1" : "0", ["ASSIGN_CHILD"] = "0",
                    ["INPUT_FR"] = p.InputFr, ["INPUT_TO"] = p.InputTo, ["TIME_FR"] = p.TimeFr, ["TIME_TO"] = p.TimeTo,
                    ["TIME_ID"] = p.TimeId, ["TIME_NAME"] = p.TimeName
                };
                var payload = new RestServicePayload
                {
                    Func = "ajaxCALL_SP_S", Fcode = "FNC001", Uuid = session.Uuid,
                    Params = new List<object?> { "FNC001_P15H", $"{JsonSerializer.Serialize(inner)}${session.UserId}${group.Key}" }
                };
                total++;
                var label = $"{p.Label} — giao mới {orgs.Count} đơn vị ({typeName})";
                try
                {
                    var body = await PostAsync(session, payload, ct);
                    var (ok, message) = ParseAssignResult(body);
                    if (ok) { success++; log($"  ✅ {label} (Từ {p.InputFr} đến {p.InputTo}){message}"); }
                    else log($"  ❌ {label}: {message}");
                }
                catch (Exception ex) when (ex is not (OperationCanceledException or AssignmentAbortException))
                { log($"  ❌ {label}: {IocResponse.FormatExceptionError(ex)}"); }
            }
            if (existing.Count == 0) continue;
            var updated = 0;
            foreach (var grant in existing)
            {
                ct.ThrowIfCancellationRequested();
                total++;
                var (ok, message) = await UpdateGrantTimeAsync(session, request, grant, ct);
                if (ok) { success++; updated++; }
                else log($"  ❌ {p.Label}, đơn vị {grant.OrgId}: không sửa được thời gian — {message}");
            }
            log($"  🕒 {p.Label}: đã giao từ trước, sửa thời gian {updated}/{existing.Count} bản giao (giữ nguyên phương thức).");
        }
        log($"🏁 Hoàn tất: {total} yêu cầu, thành công {success}, thất bại {total - success}.");
        return new AssignmentRunResult(total, success, total - success);
    }

    private sealed record ExistingGrant(string OrgId, string GrantId, JsonElement Row);

    private static async Task<List<ExistingGrant>> FindExistingGrantsAsync(AuthSession session, AssignmentRequest request,
        AssignmentPeriod period, CancellationToken ct)
    {
        List<JsonElement> rows;
        try
        {
            rows = await IocResponse.ExecuteRestServiceQueryAsync(session, new RestServicePayload
            {
                Func = "ajaxExecuteQueryO", Fcode = "FNC019", Uuid = session.Uuid,
                Params = new List<object?> { "", "FNC019_S12_V3", null },
                Options = new object[] { session.TenantId, $",{request.Form.ObjId},", session.OrgId, "-1", "-1",
                        period.TimeId, period.TimeId, "-1", "-1", "" }
                    .Select((value, index) => new QueryOption { Name = $"[{index}]", Value = value }).ToList()
            }, ct, requireArrayResult: true);
        }
        catch (HttpRequestException ex) when (ex.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.InternalServerError)
        { throw new AssignmentAbortException(IocResponse.SessionExpiredMessage); }

        var targets = request.Targets.Select(t => t.OrgId).ToHashSet(StringComparer.Ordinal);
        var list = new List<ExistingGrant>();
        foreach (var row in rows.Where(r => r.ValueKind == JsonValueKind.Object))
        {
            string Id(string field) => IocResponse.NormalizeIdString(IocResponse.GetString(row, field));
            var orgId = Id("ORG_ID");
            var grantId = Id("ID");
            if (grantId.Length == 0 || !targets.Contains(orgId)) continue;
            if (Id("OBJ_ID") is { Length: > 0 } objId && objId != request.Form.ObjId) continue;
            if (Id("TIME_ID") is { Length: > 0 } timeId && timeId != period.TimeId) continue;
            list.Add(new ExistingGrant(orgId, grantId, row));
        }
        return list.DistinctBy(g => g.GrantId).ToList();
    }

    private static async Task<(bool Success, string Message)> UpdateGrantTimeAsync(AuthSession session,
        AssignmentRequest request, ExistingGrant grant, CancellationToken ct)
    {
        var (payload, error) = ReportScheduleService.BuildUpdatePayload(session, grant.Row, grant.GrantId, grant.OrgId,
            request.Form.ObjId, request.OpenAt, request.CloseAt);
        if (payload == null) return (false, error);
        try { return IocSaveResponse.Parse(await PostAsync(session, payload, ct)); }
        catch (Exception ex) when (ex is not (OperationCanceledException or AssignmentAbortException))
        { return (false, IocResponse.FormatExceptionError(ex)); }
    }

    /// <summary>Web FNC001: MSG_CODE 1 = thành công; 2 = thành công nhưng không giao được cho đơn vị con.</summary>
    internal static (bool Success, string Message) ParseAssignResult(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("result", out var result))
            {
                if (result.ValueKind == JsonValueKind.String)
                {
                    var inner = result.GetString() ?? "";
                    if (inner.Trim().Length == 0) return (false, "Máy chủ không trả kết quả.");
                    using var innerDoc = JsonDocument.Parse(inner);
                    return ReadMsg(innerDoc.RootElement);
                }
                return ReadMsg(result);
            }
            return ReadMsg(root);
        }
        catch (JsonException) { return (false, "Phản hồi không hợp lệ từ máy chủ."); }

        static (bool, string) ReadMsg(JsonElement e)
        {
            if (e.ValueKind == JsonValueKind.Array) e = e.GetArrayLength() > 0 ? e[0] : default;
            if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty("MSG_CODE", out var code))
                return (false, "Máy chủ chưa xác nhận giao thành công.");
            var c = code.ValueKind == JsonValueKind.String ? code.GetString()?.Trim() : code.GetRawText();
            var text = e.TryGetProperty("MSG_TEXT", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() : null;
            return c switch
            {
                "1" => (true, ""),
                "2" => (true, " — không giao được cho đơn vị con do cấu hình đơn vị giao bị lặp"),
                _ => (false, $"Máy chủ từ chối (Mã {c}){(string.IsNullOrWhiteSpace(text) ? "" : ": " + text)}")
            };
        }
    }

    // ---------------------------------------------------------------- Thu hồi báo cáo

    public async Task<AssignmentRunResult> RevokeAsync(AuthSession session, RevokeRequest request,
        Action<string> log, CancellationToken ct = default)
    {
        EnsureAllowed(session);
        if (request.TargetOrgIds.Count == 0) throw new InvalidOperationException("Chưa chọn đơn vị cần thu hồi.");
        var targets = new HashSet<string>(request.TargetOrgIds, StringComparer.Ordinal);
        var attempted = new HashSet<string>(StringComparer.Ordinal);
        var revoked = new HashSet<string>(StringComparer.Ordinal);
        log($"▶ Thu hồi {request.Periods.Count} kỳ của {targets.Count} đơn vị.");
        foreach (var p in request.Periods)
        {
            ct.ThrowIfCancellationRequested();
            var records = await FindAssignedAsync(session, request, p, targets, ct);
            if (records.Count == 0) { log($"  ℹ️ {p.Label}: không có bản giao nào của các đơn vị đã chọn."); continue; }
            log($"  {p.Label}: tìm thấy {records.Count} bản giao, đang thu hồi...");
            for (var i = 0; i < records.Count; i += RevokeChunkSize)
            {
                var chunk = records.Skip(i).Take(RevokeChunkSize).ToList();
                attempted.UnionWith(chunk.Select(r => r["input_grant_id"]));
                revoked.UnionWith(await RevokeChunkAsync(session, p.TimeId, chunk, log, ct));
            }
        }

        if (attempted.Count > 0)
        {
            // Kiểm tra lại trên máy chủ: bản giao còn sót (mạng chập chờn) thì thu hồi lại từng bản.
            log("🔍 Kiểm tra lại trên máy chủ...");
            var leftover = 0;
            foreach (var p in request.Periods)
            {
                ct.ThrowIfCancellationRequested();
                foreach (var record in await FindAssignedAsync(session, request, p, targets, ct))
                {
                    var id = record["input_grant_id"];
                    if (!attempted.Contains(id)) continue; // bản giao mới phát sinh, không thuộc lần thu hồi này
                    leftover++;
                    revoked.Remove(id);
                    revoked.UnionWith(await RevokeChunkAsync(session, p.TimeId, new List<Dictionary<string, string>> { record }, log, ct));
                }
            }
            log(leftover == 0 ? "  ✅ Không còn bản giao nào sót." : $"  ⚠️ Có {leftover} bản giao còn sót, đã thu hồi lại từng bản.");
        }
        log($"🏁 Hoàn tất thu hồi: {attempted.Count} bản giao, thành công {revoked.Count}, thất bại {attempted.Count - revoked.Count}.");
        return new AssignmentRunResult(attempted.Count, revoked.Count, attempted.Count - revoked.Count);
    }

    private async Task<List<Dictionary<string, string>>> FindAssignedAsync(AuthSession session, RevokeRequest request,
        AssignmentPeriod period, HashSet<string> targets, CancellationToken ct)
    {
        var rows = await QueryAssignedAsync(session, request.Form.ObjId, request.PeriodId, period.TimeId, ct);
        var list = new List<Dictionary<string, string>>();
        foreach (var row in rows.Where(r => r.ValueKind == JsonValueKind.Object))
        {
            string Id(params string[] f) => IocResponse.NormalizeIdString(IocResponse.GetFirstNonEmpty(row, f));
            var orgId = Id("ORG_ID", "org_id", "KEY");
            var grantId = Id("INPUT_GRANT_ID", "ID", "id");
            if (orgId.Length == 0 || grantId.Length == 0 || !targets.Contains(orgId)) continue;
            var objId = Id("OBJ_ID");
            if (objId.Length > 0 && objId != request.Form.ObjId) continue;
            var timeId = Id("TIME_ID");
            if (timeId.Length > 0 && timeId != period.TimeId) continue;
            list.Add(new Dictionary<string, string>
            {
                ["org_id"] = orgId, ["time_id"] = period.TimeId, ["input_grant_id"] = grantId, ["obj_id"] = request.Form.ObjId,
                ["start_date"] = IocResponse.GetFirstNonEmpty(row, "START_DATE1", "START_DATE", "start_date"),
                ["end_date"] = IocResponse.GetFirstNonEmpty(row, "END_DATE1", "END_DATE", "end_date"),
                ["show_time"] = IocResponse.GetString(row, "SHOW_TIME", "0"),
                ["obj_type"] = IocResponse.GetString(row, "OBJ_TYPE", "1"),
                ["or_object_org_id"] = IocResponse.GetString(row, "OR_OBJECT_ORG_ID"),
                ["state_id"] = IocResponse.GetString(row, "STATE_ID", "0")
            });
        }
        return list.DistinctBy(r => r["input_grant_id"]).ToList();
    }

    /// <summary>FNC001_S13 (bảng "Đã giao" của web); nếu rỗng thì FNC019_S12_V3.</summary>
    private static async Task<List<JsonElement>> QueryAssignedAsync(AuthSession session, string objId, string periodId,
        string timeId, CancellationToken ct)
    {
        var s13 = await IocResponse.ExecuteRestServiceQueryAsync(session, new RestServicePayload
        {
            Func = "ajaxExecuteQueryO", Fcode = "FNC001", Uuid = session.Uuid,
            Params = new List<object?> { "", "FNC001_S13", null },
            Options = new List<QueryOption>
            {
                new() { Name = "[0]", Value = session.OrgId }, new() { Name = "[1]", Value = objId }, new() { Name = "[2]", Value = timeId }
            }
        }, ct);
        if (s13.Count > 0) return s13;
        return await IocResponse.ExecuteRestServiceQueryAsync(session, new RestServicePayload
        {
            Func = "ajaxExecuteQueryO", Fcode = "FNC019", Uuid = session.Uuid,
            Params = new List<object?> { "", "FNC019_S12_V3", null },
            Options = new List<QueryOption>
            {
                new() { Name = "[0]", Value = session.TenantId }, new() { Name = "[1]", Value = $",{objId}," },
                new() { Name = "[2]", Value = session.OrgId }, new() { Name = "[3]", Value = periodId },
                new() { Name = "[4]", Value = periodId }, new() { Name = "[5]", Value = timeId },
                new() { Name = "[6]", Value = timeId }, new() { Name = "[7]", Value = "-1" },
                new() { Name = "[8]", Value = "-1" }, new() { Name = "[9]", Value = "" }
            }
        }, ct);
    }

    /// <summary>FNC019_P01 cho một lô; thử lại 3 lần, lô nhiều bản thất bại thì chuyển sang từng bản.</summary>
    private async Task<List<string>> RevokeChunkAsync(AuthSession session, string timeId, List<Dictionary<string, string>> chunk,
        Action<string> log, CancellationToken ct)
    {
        var ids = "," + string.Join(",", chunk.Select(r => r["input_grant_id"])) + ",";
        var payload = new RestServicePayload
        {
            Func = "ajaxCALL_SP_S", Fcode = "FNC019", Uuid = session.Uuid,
            Params = new List<object?> { "FNC019_P01",
                $"{session.TenantId}${JsonSerializer.Serialize(new { ids, selecteds = chunk })}${timeId}${session.UserId}" }
        };
        string lastError = "";
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var body = await PostAsync(session, payload, ct);
                if (IsValidRevokeResponse(body))
                {
                    log($"    ✅ Thu hồi {chunk.Count} đơn vị (kỳ {timeId})");
                    return chunk.Select(r => r["input_grant_id"]).ToList();
                }
                lastError = body.Length > 300 ? body[..300] : body;
            }
            catch (Exception ex) when (ex is not (OperationCanceledException or AssignmentAbortException))
            { lastError = IocResponse.FormatExceptionError(ex); }
            if (attempt < 3) await Task.Delay(RetryDelay * attempt, ct);
        }
        if (chunk.Count > 1)
        {
            log($"    🔄 Lô {chunk.Count} đơn vị lỗi, thu hồi từng đơn vị...");
            var ok = new List<string>();
            foreach (var single in chunk)
                ok.AddRange(await RevokeChunkAsync(session, timeId, new List<Dictionary<string, string>> { single }, log, ct));
            return ok;
        }
        log($"    ❌ Thu hồi thất bại (kỳ {timeId}, đơn vị {chunk[0]["org_id"]}): {lastError}");
        return new List<string>();
    }

    /// <summary>Phản hồi hợp lệ của FNC019_P01: error_code 0 không kèm lỗi ORA-, hoặc result = 1.</summary>
    internal static bool IsValidRevokeResponse(string? body)
    {
        if (string.IsNullOrWhiteSpace(body)) return false;
        var text = body.Trim();
        if (text.Contains("ORA-", StringComparison.Ordinal) || text.Contains("Exception", StringComparison.Ordinal)) return false;
        try
        {
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Number) return root.GetRawText() == "1";
            if (root.ValueKind == JsonValueKind.String) return root.GetString() == "1";
            if (root.ValueKind == JsonValueKind.Array) return true;
            if (root.ValueKind != JsonValueKind.Object) return false;
            if (root.TryGetProperty("error_code", out var code))
            {
                var c = code.ValueKind == JsonValueKind.String ? code.GetString() : code.GetRawText();
                return c == "0";
            }
            return root.TryGetProperty("result", out var r)
                && (r.ValueKind == JsonValueKind.String ? r.GetString() == "1" : r.GetRawText() == "1");
        }
        catch (JsonException) { return false; }
    }

    // ---------------------------------------------------------------- HTTP

    private static async Task<string> PostAsync(AuthSession session, RestServicePayload payload, CancellationToken ct)
    {
        var sessionClosed = IocHttp.SessionCancellation(session);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, sessionClosed);
        linked.CancelAfter(TimeSpan.FromSeconds(60));
        try
        {
            using var client = IocHttp.CreateClient(session, Timeout.InfiniteTimeSpan);
            client.DefaultRequestHeaders.Add("Cookie", session.CookieString);
            client.DefaultRequestHeaders.Add("X-Requested-With", "XMLHttpRequest");
            using var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            using var response = await client.PostAsync(session.ApiUrl, content, linked.Token);
            var body = await response.Content.ReadAsStringAsync(linked.Token);
            if (response.StatusCode == HttpStatusCode.Forbidden)
                throw new AssignmentAbortException("IOC từ chối quyền giao/thu hồi báo cáo của tài khoản.");
            if (IocResponse.IsSessionExpiredResponse(response, body))
                throw new AssignmentAbortException(IocResponse.SessionExpiredMessage);
            if (!response.IsSuccessStatusCode) throw new HttpRequestException($"HTTP {(int)response.StatusCode}");
            return body;
        }
        catch (OperationCanceledException) when (sessionClosed.IsCancellationRequested) { throw new IocSessionClosedException(sessionClosed); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (OperationCanceledException ex) { throw new TimeoutException("Quá thời gian chờ phản hồi.", ex); }
    }
}

/// <summary>Lỗi phải dừng cả lượt (hết phiên, bị từ chối quyền) thay vì ghi lỗi từng kỳ rồi chạy tiếp.</summary>
public sealed class AssignmentAbortException(string message) : Exception(message);
