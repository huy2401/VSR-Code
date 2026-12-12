using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using VSR.Helpers;
using VSR.Models;
using VSR.Services;

namespace VSRAuto.Tasks;

/// <summary>
/// Lưu một phần bảng bằng FNC003_P221 (nút lưu từng dòng trên web IOC, hàm saveRow trong FNC003.js).
/// Tác vụ dùng để chỉ gửi các dòng thay đổi (đã thử trên IOC ngày 11/12/2026 với lô 200 và 1.000 dòng).
/// </summary>
public static class PartialSave
{
    /// <summary>Chỉ các dòng truyền vào (dòng cha trước, rồi các dòng đổi); dòng mới mang IND_ID = -1 và TEMP_IND_ID.</summary>
    public static string BuildJson(IEnumerable<IndicatorItem> rows, IReadOnlyList<ColumnHeaderInfo> headers)
    {
        var list = new List<Dictionary<string, object>>();
        var temp = 0;
        foreach (var ind in rows)
        {
            var attrs = new List<object>();
            foreach (var col in headers)
            {
                if (ind.IsHeader && !ind.IsSubInd) break;
                var hasDefault = ind.TryGetDefaultColumnValue(col.FldCode, out var defaultValue);
                var value = hasDefault ? defaultValue : ind.GetColumnValue(col.FldCode);
                if (!hasDefault && !ReportValueCodec.HasValue(col, value) && !ind.IsCellModified(col.FldCode)) continue;
                attrs.Add(new { ATTR_CODE = col.AttrCode, FLD_CODE = col.FldCode, ATTR_VAL = ReportValueCodec.ForSave(col, value) });
            }
            var row = new Dictionary<string, object>
            {
                ["IND_ID"] = ind.IsNewSubIndicator ? "-1" : ind.IndId,
                ["IND_CODE"] = ind.IndCode,
                ["IND_TYPE"] = ind.IsSubInd ? "1" : ind.IsHeader ? "2" : ind.IndType,
                ["PARENT_ID"] = ind.ParentId,
                ["FIELD_ID"] = ind.FieldId,
                ["ATTR_INFO"] = attrs
            };
            if (ind.IsNewSubIndicator) row["TEMP_IND_ID"] = "temp" + ++temp;
            if (ind.IsSubInd)
            {
                row["IND_NAME"] = ind.IndName;
                row["IND_UNIT"] = ind.IndUnit;
                row["IND_INDEX"] = ind.SttDisplay;
                row["ORG_ID"] = ind.OrgId;
            }
            list.Add(row);
        }
        return JsonSerializer.Serialize(list);
    }

    public static async Task<(bool Success, string Message)> SaveRowsAsync(AuthSession session, ReportItem report,
        IEnumerable<IndicatorItem> rows, IReadOnlyList<ColumnHeaderInfo> headers)
    {
        if (!session.IsAuthenticated) return (false, IocResponse.SessionExpiredMessage);
        try
        {
            var org = ReportWriteGuard.ResolveTargetOrgId(session, report.TargetOrgId);
            using var lease = ReportWriteGuard.TryAcquire(session, report);
            if (lease == null) return (false, ReportWriteGuard.BusyMessage);
            // '$' là dấu phân cách tham số của IOC: viết dạng \u0024 trong JSON.
            var json = BuildJson(rows, headers).Replace("$", "\\u0024", StringComparison.Ordinal);
            var param = $"{session.TenantId}${org}${report.TimeId}${report.ObjId}${json}";
            var payload = new RestServicePayload
            {
                Func = IocOperations.CallSpSave,
                Params = new List<object?> { "FNC003_P221", param },
                Fcode = IocFunctionCodes.Fnc003,
                Uuid = session.Uuid
            };
            using var client = IocHttp.CreateClient(session, TimeSpan.FromSeconds(300));
            client.DefaultRequestHeaders.Add("Cookie", session.CookieString);
            client.DefaultRequestHeaders.Add("X-Requested-With", "XMLHttpRequest");
            using var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            using var response = await client.PostAsync(session.ApiUrl, content);
            var text = await response.Content.ReadAsStringAsync();
            if (IocResponse.IsSessionExpiredResponse(response, text)) return (false, IocResponse.SessionExpiredMessage);
            if (!response.IsSuccessStatusCode) return (false, $"Lỗi server HTTP {response.StatusCode}");
            var parsed = IocSaveResponse.Parse(text);
            return parsed.Success ? (true, text.Length > 300 ? text[..300] : text) : (false, parsed.Message);
        }
        catch (Exception ex)
        {
            return (false, IocResponse.FormatExceptionError(ex, "Lỗi kết nối khi lưu từng dòng"));
        }
    }

    private static string Signature(IndicatorItem ind, IReadOnlyList<ColumnHeaderInfo> headers) =>
        string.Join('\u0001', headers.Select(h => ind.TryGetDefaultColumnValue(h.FldCode, out var d) ? d : ind.GetColumnValue(h.FldCode) ?? "")
            .Prepend(ind.SttDisplay).Prepend(ind.IndUnit).Prepend(ind.IndName).Prepend(ind.IndCode));

    /// <summary>Chụp nội dung các dòng ngay sau khi tải, để biết sau đó dòng nào đổi.</summary>
    public static Dictionary<IndicatorItem, string> Snapshot(IEnumerable<IndicatorItem> rows, IReadOnlyList<ColumnHeaderInfo> headers) =>
        rows.ToDictionary(i => i, i => string.Join('\u0001', headers.Select(h => i.GetColumnValue(h.FldCode) ?? "")
            .Prepend(i.SttDisplay).Prepend(i.IndUnit).Prepend(i.IndName).Prepend(i.IndCode)));

    /// <summary>Dòng mới và dòng có nội dung khác lúc chụp (bỏ dòng tiêu đề).</summary>
    public static List<IndicatorItem> ChangedRows(IEnumerable<IndicatorItem> rows, IReadOnlyList<ColumnHeaderInfo> headers,
        IReadOnlyDictionary<IndicatorItem, string> snapshot) => rows
        .Where(i => i.IsNewSubIndicator || (!(i.IsHeader && !i.IsSubInd) && (!snapshot.TryGetValue(i, out var old) || old != Signature(i, headers))))
        .ToList();

    /// <summary>Chia dòng đổi thành các gói tối đa <paramref name="size"/> dòng; mỗi gói kèm mọi chỉ tiêu cha, giữ thứ tự báo cáo.</summary>
    public static List<List<IndicatorItem>> Chunks(IReadOnlyList<IndicatorItem> all, IReadOnlyList<IndicatorItem> changed, int size)
    {
        var byId = all.Where(i => !i.IsNewSubIndicator).GroupBy(i => i.IndId).ToDictionary(g => g.Key, g => g.First());
        return changed.Chunk(size).Select(part =>
        {
            var wanted = new HashSet<IndicatorItem>(part);
            foreach (var row in part)
                for (var id = row.ParentId; !string.IsNullOrEmpty(id) && byId.TryGetValue(id, out var parent) && wanted.Add(parent); id = parent.ParentId) { }
            // Chỉ tiêu cha đã nằm trong gói cũng cần cha của nó.
            foreach (var row in wanted.ToList())
                for (var id = row.ParentId; !string.IsNullOrEmpty(id) && byId.TryGetValue(id, out var parent) && wanted.Add(parent); id = parent.ParentId) { }
            return all.Where(wanted.Contains).ToList();
        }).ToList();
    }

    /// <summary>Đối chiếu bản đọc lại với các dòng đã gửi; trả về mô tả những dòng chưa khớp.</summary>
    public static List<string> Unsaved(IEnumerable<IndicatorItem> sent, IEnumerable<IndicatorItem> after, IReadOnlyList<ColumnHeaderInfo> headers)
    {
        var list = after.ToList();
        var byId = list.GroupBy(i => i.IndId).ToDictionary(g => g.Key, g => g.First());
        var byName = list.ToLookup(i => i.IndName.Trim());
        string Norm(ColumnHeaderInfo h, string? v) => (ReportValueCodec.ForSave(h, v ?? "")?.ToString() ?? "").Replace("\r\n", "\n").Trim();
        bool Same(IndicatorItem want, IndicatorItem got) => headers.Where(h => want.IsCellModified(h.FldCode))
            .All(h => Norm(h, want.GetColumnValue(h.FldCode)) == Norm(h, got.GetColumnValue(h.FldCode)));
        var bad = new List<string>();
        foreach (var want in sent)
        {
            var found = want.IsNewSubIndicator
                ? byName[want.IndName.Trim()].Any(got => Same(want, got))
                : byId.TryGetValue(want.IndId, out var cur) && Same(want, cur);
            if (!found) bad.Add(want.IndName);
        }
        return bad;
    }
}
