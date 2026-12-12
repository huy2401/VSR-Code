using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using VSR.Models;

namespace VSR.Services;

/// <summary>Một dòng của "Thống kê tình hình thực hiện chế độ báo cáo định kỳ" (SRC018_S03).</summary>
public sealed record ReportStatisticsRow(
    string OrgId, string OrgName, string ParentName, bool IsSelf,
    decimal Total, decimal OnTimeTotal, decimal OnTimeFull, decimal OnTimeNotFull,
    decimal OnTimeRate, decimal OnTimeFullRate, decimal OnTimeNotFullRate,
    decimal OverdueTotal, decimal OverdueRate, decimal OverdueDone, decimal OverdueNotDone, decimal NotDue)
{
    public string Stt { get; init; } = "";
}

/// <summary>
/// Thống kê tình hình thực hiện báo cáo (web IOC: page/search/SRC018, kiểu thống kê 1).
/// Chỉ đọc. Lấy thống kê của đơn vị đăng nhập rồi giữ lại đơn vị đó và các đơn vị con trực tiếp (cấp đầu tiên).
/// </summary>
public sealed class ReportStatisticsService
{
    public async Task<List<ReportStatisticsRow>> LoadAsync(AuthSession session, DateTime from, DateTime to, CancellationToken ct = default)
    {
        if (!session.IsAuthenticated) throw new InvalidOperationException(IocResponse.SessionExpiredMessage);
        var rows = await QueryAsync(session, from, to, ct);
        return SelectFirstLevel(rows, session.OrgId, session.UnitName);
    }

    internal static string BuildPostData(AuthSession session, DateTime from, DateTime to)
    {
        var tenant = session.TenantId;
        var start = from.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        var end = to.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        // Giống web: [0..2]=tenant, [3,4]=chế độ(-1), [5,6]=loại báo cáo(-1), [7]=từ, [8]=đến, [9..11]=đơn vị, [12,13]=kiểu kỳ(-1), [14]=tenant, [15,16]=loại đơn vị(-1)
        object[] values = { tenant, tenant, tenant, "-1", "-1", "-1", "-1", start, end,
            session.OrgId, session.OrgId, session.OrgId, "-1", "-1", tenant, "-1", "-1" };
        var payload = new
        {
            func = "ajaxExecuteQueryPaging",
            fcode = "SRC018",
            uuid = session.Uuid,
            @params = new[] { "SRC018_S03" },
            options = values.Select((v, i) => new { name = $"[{i}]", value = v }).ToArray()
        };
        return ToHex(JsonSerializer.Serialize(payload));
    }

    /// <summary>Giống CommonUtil.toHex của web: từng byte UTF-8 → hex (không đệm số 0).</summary>
    internal static string ToHex(string text)
    {
        var sb = new StringBuilder();
        foreach (var b in Encoding.UTF8.GetBytes(text)) sb.Append(b.ToString("x"));
        return sb.ToString();
    }

    private static async Task<List<JsonElement>> QueryAsync(AuthSession session, DateTime from, DateTime to, CancellationToken ct)
    {
        var sessionCancellation = IocHttp.SessionCancellation(session);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct, sessionCancellation);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        try
        {
            using var client = IocHttp.CreateClient(session, Timeout.InfiniteTimeSpan);
            client.DefaultRequestHeaders.Add("Cookie", session.CookieString);
            client.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
            var all = new List<JsonElement>();
            const int pageSize = 500;
            for (var page = 1; page <= 20; page++)
            {
                var url = $"{session.ApiUrl}?postData={BuildPostData(session, from, to)}&type=json&searchTerm=&sidx=&sord=&rows={pageSize}&page={page}";
                using var response = await client.GetAsync(url, deadline.Token);
                IocHttp.EnsureQuerySuccess(response);
                var text = await response.Content.ReadAsStringAsync(deadline.Token);
                var (rows, total) = ParseResponse(text);
                all.AddRange(rows);
                if (rows.Count < pageSize || (total.HasValue && all.Count >= total.Value)) break;
            }
            return all;
        }
        catch (OperationCanceledException) when (sessionCancellation.IsCancellationRequested)
        {
            throw new IocSessionClosedException(sessionCancellation);
        }
    }

    /// <summary>Phản hồi phân trang: {"total":n,"rows":[...]} hoặc mảng thuần.</summary>
    internal static (List<JsonElement> Rows, int? Total) ParseResponse(string text)
    {
        if (text.Contains("Internal Server Error") || text.Contains("HTTP Status 500"))
            throw new HttpRequestException(IocResponse.SessionExpiredMessage, null, System.Net.HttpStatusCode.InternalServerError);
        using var doc = JsonDocument.Parse(text);
        var root = doc.RootElement;
        int? total = null;
        if (root.ValueKind == JsonValueKind.Object)
        {
            foreach (var name in new[] { "total", "records" })
                if (root.TryGetProperty(name, out var t) && int.TryParse(t.ToString(), out var n)) total = n;
            foreach (var name in new[] { "rows", "result", "data" })
            {
                if (!root.TryGetProperty(name, out var r)) continue;
                if (r.ValueKind == JsonValueKind.String)
                {
                    using var inner = JsonDocument.Parse(r.GetString() ?? "[]");
                    root = inner.RootElement.Clone();
                }
                else root = r.Clone();
                break;
            }
        }
        if (root.ValueKind != JsonValueKind.Array)
            throw new JsonException("IOC không trả về danh sách thống kê hợp lệ.");
        return (root.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.Object).Select(e => e.Clone()).ToList(), total);
    }

    internal static decimal Number(JsonElement row, string field)
    {
        foreach (var p in row.EnumerateObject())
        {
            if (!string.Equals(p.Name, field, StringComparison.OrdinalIgnoreCase)) continue;
            var s = p.Value.ValueKind == JsonValueKind.Number ? p.Value.GetRawText() : p.Value.ValueKind == JsonValueKind.String ? p.Value.GetString() : null;
            return decimal.TryParse(s?.Trim().TrimEnd('%'), NumberStyles.Number, CultureInfo.InvariantCulture, out var v) ? v : 0;
        }
        return 0;
    }

    /// <summary>Giữ đơn vị của tài khoản (ORG_ID trùng) và các đơn vị có "Đơn vị cấp trên" là đơn vị đó.</summary>
    internal static List<ReportStatisticsRow> SelectFirstLevel(IEnumerable<JsonElement> rows, string orgId, string unitName)
    {
        var parsed = rows.Select(r => new ReportStatisticsRow(
            IocResponse.NormalizeIdString(IocResponse.GetString(r, "ORG_ID")),
            IocResponse.GetString(r, "ORG_NAME").Trim(),
            IocResponse.GetString(r, "ORG_PARENT_NAME").Trim(), false,
            Number(r, "TOTAL"), Number(r, "ONT_TOTAL"), Number(r, "ONT_APPR"), Number(r, "ONT_REJT"),
            Number(r, "ONT_RATE"), Number(r, "ONT_APPR_RATE"), Number(r, "ONT_REJT_RATE"),
            Number(r, "OVT_TOTAL"), Number(r, "OVT_RATE"), Number(r, "OVT_COMPLETE"), Number(r, "OVT_INCOMPLETE"),
            Number(r, "UNDUE_TOTAL"))).Where(r => r.OrgName.Length > 0).DistinctBy(r => r.OrgId.Length > 0 ? r.OrgId : r.OrgName).ToList();
        var self = parsed.FirstOrDefault(r => r.OrgId.Length > 0 && r.OrgId == orgId)
                   ?? parsed.FirstOrDefault(r => string.Equals(r.OrgName, unitName?.Trim(), StringComparison.OrdinalIgnoreCase));
        var selfName = self?.OrgName ?? unitName?.Trim() ?? "";
        var children = parsed.Where(r => !ReferenceEquals(r, self) && selfName.Length > 0
            && string.Equals(r.ParentName, selfName, StringComparison.OrdinalIgnoreCase))
            .OrderBy(r => r.OrgName, StringComparer.CurrentCulture);
        var result = new List<ReportStatisticsRow>();
        if (self != null) result.Add(self with { IsSelf = true });
        result.AddRange(children);
        return result.Select((r, i) => r with { Stt = (i + 1).ToString(CultureInfo.InvariantCulture) }).ToList();
    }
}
