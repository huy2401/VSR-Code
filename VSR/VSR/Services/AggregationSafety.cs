using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using VSR.Models;

namespace VSR.Services;

internal static class AggregationSafety
{
    internal static void ValidateReport(AuthSession session, ReportItem report)
    {
        if (!session.IsAuthenticated) throw new InvalidOperationException("Chưa xác thực phiên đăng nhập.");
        if (!report.IsAggregateCategory || report.IsGroupHeader)
            throw new InvalidOperationException("Chỉ được tổng hợp báo cáo thuộc mục Tổng hợp; không ghi vào báo cáo nhập liệu.");
        foreach (var (name, id) in new[] { ("tenant", session.TenantId), ("đơn vị đăng nhập", session.OrgId),
            ("đơn vị đích", report.TargetOrgId), ("biểu mẫu", report.ObjId), ("kỳ báo cáo", report.TimeId) })
            if (!ReportWriteGuard.ValidId(id))
                throw new InvalidOperationException($"Thiếu hoặc sai mã {name}. Chưa lưu dữ liệu.");
        if (IocResponse.NormalizeIdString(report.TargetOrgId) != IocResponse.NormalizeIdString(session.OrgId))
            throw new InvalidOperationException("Đơn vị đích khác đơn vị đang đăng nhập. Đã chặn tổng hợp để tránh ghi vào báo cáo đơn vị con.");
    }

    internal static void ValidateRows(ReportItem report, List<IndicatorItem> rows, List<ColumnHeaderInfo> headers, bool allowNewDynamicRows = false)
    {
        if (rows.Count == 0 || headers.Count == 0 || headers.Any(h => !ReportWriteGuard.ValidId(h.FldCode) || !ReportWriteGuard.ValidId(h.AttrCode))
            || headers.GroupBy(h => h.FldCode, StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1))
            throw new InvalidOperationException("Cấu trúc chỉ tiêu/cột không đầy đủ hoặc bị trùng. Chưa lưu dữ liệu.");

        var existingRows = allowNewDynamicRows ? rows.Where(r => !r.IsNewSubIndicator).ToList() : rows;
        var newDynamicRows = allowNewDynamicRows ? rows.Where(r => r.IsNewSubIndicator).ToList() : new List<IndicatorItem>();

        if (existingRows.Any(r => !ReportWriteGuard.ValidId(r.IndId))
            || existingRows.GroupBy(r => r.IndId, StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1))
            throw new InvalidOperationException("Mã chỉ tiêu thiếu hoặc trùng, không thể xác định dòng đích an toàn. Chưa lưu dữ liệu.");

        if (newDynamicRows.Any(r => !r.IsSubInd || r.IndId != "-1" || !ReportWriteGuard.ValidId(r.ParentId)
            || !existingRows.Any(p => p.IndId.Equals(r.ParentId, StringComparison.OrdinalIgnoreCase) && p.AllowAddRow)))
            throw new InvalidOperationException("Chỉ tiêu con tổng hợp mới không hợp lệ hoặc thiếu chỉ tiêu cha cho phép thêm dòng. Chưa lưu dữ liệu.");
        var repeatedCode = rows.Where(r => !string.IsNullOrWhiteSpace(r.IndCode))
            .GroupBy(r => r.IndCode.Trim(), StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
        if (repeatedCode != null)
            throw new InvalidOperationException($"Báo cáo đích có mã chỉ tiêu trùng: {repeatedCode.Key}. Chưa lưu dữ liệu.");
        var org = IocResponse.NormalizeIdString(report.TargetOrgId);
        // Only dynamic rows serialize ORG_ID in P220. Organization metadata on
        // shared template indicators does not select the write destination.
        if (rows.Any(r => r.IsSubInd && (!ReportWriteGuard.ValidId(r.OrgId)
            || IocResponse.NormalizeIdString(r.OrgId) != org)))
            throw new InvalidOperationException("Có dòng chỉ tiêu động thuộc đơn vị khác hoặc thiếu đơn vị sở hữu. Đã chặn lưu để bảo vệ báo cáo con.");
    }

    // Compare the writable structure, not current values or presentation metadata.
    // Aggregation intentionally replaces parent values, including unsaved edits.
    // Removed/reassigned rows or changed formulas still need a fresh calculation.
    internal static string StructureFingerprint(List<IndicatorItem> rows, List<ColumnHeaderInfo> headers, string attr, string top, string submit) =>
        JsonSerializer.Serialize(new
        {
            attr, top, submit,
            columns = headers.OrderBy(h => h.FldCode, StringComparer.Ordinal).Select(h => new
                { h.FldCode, h.AttrId, h.AttrCode, h.Field, h.DataType, h.DecimalDigits }),
            rows = rows.OrderBy(r => r.IndId, StringComparer.Ordinal).Select(r => new
            {
                r.IndId, r.IndCode, r.IndType, r.GroupId, r.FieldId, r.ParentId,
                owner = r.IsSubInd ? IocResponse.NormalizeIdString(r.OrgId) : "", r.IsSubInd, r.Formula,
                cells = headers.OrderBy(h => h.FldCode, StringComparer.Ordinal).Select(h => new
                {
                    h.FldCode, readOnly = r.IsCellReadOnly(h.FldCode),
                    defaultValue = r.TryGetDefaultColumnValue(h.FldCode, out var value) ? value : null
                })
            })
        });

    internal static ReportItem Snapshot(ReportItem report, AuthSession? session = null) => new()
    {
        Category = report.Category, IsGroupHeader = report.IsGroupHeader, ObjId = IocResponse.NormalizeIdString(report.ObjId),
        TimeId = IocResponse.NormalizeIdString(report.TimeId), TargetOrgId = session == null
            ? IocResponse.NormalizeIdString(report.TargetOrgId) : ReportWriteGuard.ResolveTargetOrgId(session, report.TargetOrgId), InputGrantId = report.InputGrantId,
        ObjName = report.ObjName, TimeName = report.TimeName, PeriodTypeName = report.PeriodTypeName,
        DecimalDigits = report.DecimalDigits
    };
}
