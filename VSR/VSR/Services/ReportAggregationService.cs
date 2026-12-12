using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using VSR.Helpers;
using VSR.Models;

namespace VSR.Services;

public sealed class ReportAggregationService
{
    private readonly IndicatorReadService _reader = new();
    private readonly IndicatorWriteService _writer = new();
    private readonly ReportOrganizationService _organizations = new();

    /// <summary>Read every eligible source, validate the complete result, then save only the aggregate destination.</summary>
    public async Task<(bool Success, string Message, List<IndicatorItem> Indicators, List<ColumnHeaderInfo> Headers, string TopIndId)> AggregateReportAsync(
        AuthSession session, ReportItem report, List<IndicatorItem>? existingIndicators = null,
        List<ColumnHeaderInfo>? existingHeaders = null, string? existingTopIndId = null, bool onlyApproved = false)
    {
        (bool, string, List<IndicatorItem>, List<ColumnHeaderInfo>, string) Failure(string message) =>
            (false, message, existingIndicators ?? new(), existingHeaders ?? new(), existingTopIndId ?? "");
        try
        {
            // Freeze the destination before awaiting: navigation/selection must not change a running write.
            report = AggregationSafety.Snapshot(report, session);
            AggregationSafety.ValidateReport(session, report);
            using var lease = ReportWriteGuard.TryAcquire(session, report);
            if (lease == null) return Failure(ReportWriteGuard.BusyMessage);
            // Detached rows: a failed read/calculation/save never blanks the editor.
            var loaded = await _reader.GetReportIndicatorsAsync(session, report, strict: true);
            if (!string.IsNullOrWhiteSpace(loaded.ErrorMessage)) return Failure(loaded.ErrorMessage);
            var rows = loaded.Indicators;
            var headers = loaded.Headers;
            if (!ReportWriteGuard.ValidId(loaded.AttrId) || !ReportWriteGuard.ValidId(loaded.TopIndId))
                return Failure("Thiếu mã cấu trúc biểu mẫu. Chưa lưu dữ liệu.");
            AggregationSafety.ValidateRows(report, rows, headers);
            var baseline = AggregationSafety.StructureFingerprint(rows, headers, loaded.AttrId, loaded.TopIndId, loaded.SubmitType);
            foreach (var row in rows) row.CaptureServerSnapshot(headers.Select(h => h.FldCode));

            var assigned = await _organizations.GetAssignedUnitsStatusAsync(session, report, strict: true);
            var sourceUnits = assigned.Where(u => IocResponse.NormalizeIdString(u.OrgId) != IocResponse.NormalizeIdString(report.TargetOrgId)).ToList();
            if (sourceUnits.Any(u => !ReportWriteGuard.ValidId(u.OrgId)))
                return Failure("Danh sách nguồn thiếu mã đơn vị. Chưa lưu dữ liệu.");
            bool Eligible(AssignedUnitStatus unit) => onlyApproved ? unit.IsApproved : unit.IsEligible;
            var unitGroups = sourceUnits.GroupBy(u => IocResponse.NormalizeIdString(u.OrgId), StringComparer.OrdinalIgnoreCase).ToList();
            if (unitGroups.Any(g => g.Select(Eligible).Distinct().Count() > 1))
                return Failure("Cùng đơn vị nguồn có trạng thái đủ điều kiện mâu thuẫn. Hãy tải lại danh sách.");
            // Repeated assignment rows do not represent extra source reports.
            sourceUnits = unitGroups.Select(g => g.First()).ToList();
            var units = sourceUnits.Where(u => onlyApproved ? u.IsApproved : u.IsEligible).ToList();
            if (units.Count == 0) return Failure(onlyApproved
                ? "Không có báo cáo con đã duyệt. Không thay đổi dữ liệu hoặc trạng thái báo cáo."
                : "Không có báo cáo con đủ điều kiện tổng hợp. Không thay đổi dữ liệu hoặc trạng thái báo cáo.");

            var byId = rows.ToDictionary(r => r.IndId, StringComparer.OrdinalIgnoreCase);
            var byCode = rows.Where(r => !string.IsNullOrWhiteSpace(r.IndCode))
                .ToDictionary(r => r.IndCode.Trim(), StringComparer.OrdinalIgnoreCase);
            var values = new Dictionary<(IndicatorItem Row, string Column), List<string>>();
            var matchedDynamicRows = new HashSet<IndicatorItem>();
            var preTime = ReportMetadata.CalculatePreTimeId(report.TimeId, loaded.SubmitType);
            bool createdDynamicRows = false;
            foreach (var unit in units)
            {
                var payload = new RestServicePayload
                {
                    Func = IocOperations.CallSpQuery, Fcode = IocFunctionCodes.Fnc003, Uuid = session.Uuid,
                    Params = new List<object?> { IocProcedures.GetIndicators,
                        $"{session.TenantId}${report.ObjId}${loaded.AttrId}${loaded.TopIndId}${unit.OrgId}${report.TimeId}${loaded.SubmitType}${preTime}", 0 }
                };
                List<JsonElement> source;
                try { source = await IocResponse.ExecuteRestServiceQueryAsync(session, payload, requireArrayResult: true); }
                catch (Exception ex) { return Failure($"Không đọc được nguồn {unit.UnitName}: {IocResponse.FormatExceptionError(ex)}. Chưa lưu dữ liệu."); }
                // Each unit may be assigned only a subset of the parent's indicators.
                // A successful [] response, absent row, or omitted cell contributes
                // no value. Transport/JSON errors remain failures, never blank input.
                var seen = new Dictionary<IndicatorItem, string>();
                var seenCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var sourceRow in source)
                {
                    var id = IocResponse.NormalizeIdString(IocResponse.GetString(sourceRow, "IND_ID"));
                    var code = IocResponse.GetString(sourceRow, "IND_CODE").Trim();
                    if (code.Length > 0 && !seenCodes.Add(code))
                        return Failure($"Nguồn {unit.UnitName} có mã chỉ tiêu trùng: {code}. Chưa lưu dữ liệu.");
                    if (!ReportWriteGuard.ValidId(id))
                        return Failure($"Nguồn {unit.UnitName} thiếu mã chỉ tiêu. Chưa lưu dữ liệu.");
                    var sourceOrg = IocResponse.NormalizeIdString(IocResponse.GetString(sourceRow, "ORG_ID"));
                    var dynamicRow = IocResponse.NormalizeIdString(IocResponse.GetString(sourceRow, "IS_SUB_IND"));
                    bool isDynamicSource = dynamicRow == "1" || dynamicRow.Equals("true", StringComparison.OrdinalIgnoreCase);
                    if (isDynamicSource
                        && ReportWriteGuard.ValidId(sourceOrg) && sourceOrg != IocResponse.NormalizeIdString(unit.OrgId))
                        return Failure($"Nguồn {unit.UnitName} chứa dòng động của đơn vị khác. Chưa lưu dữ liệu.");
                    byId.TryGetValue(id, out var matchId);
                    byCode.TryGetValue(code, out var matchCode);
                    if (matchId != null && matchCode != null && matchId != matchCode)
                        return Failure($"Nguồn {unit.UnitName} có mã chỉ tiêu ánh xạ không thống nhất. Chưa lưu dữ liệu.");
                    var target = matchId ?? matchCode;
                    if (target == null && isDynamicSource)
                    {
                        var sourceParentId = IocResponse.NormalizeIdString(IocResponse.GetString(sourceRow, IocFields.ParentId));
                        if (byId.TryGetValue(sourceParentId, out var destParent) && destParent.AllowAddRow)
                        {
                            var sourceName = IocResponse.GetFirstNonEmpty(sourceRow, IocFields.IndName, "NAME", "TITLE").Trim();
                            var sourceStt = IocResponse.GetFirstNonEmpty(sourceRow, IocFields.IndIndex, "STT", "STT_DISPLAY").Trim();
                            var sourceUnit = IocResponse.GetFirstNonEmpty(sourceRow, IocFields.IndUnit, "UNIT_NAME", "UNIT").Trim();
                            var sourceFieldId = IocResponse.NormalizeIdString(IocResponse.GetString(sourceRow, "FIELD_ID"));

                            var existing = rows.FirstOrDefault(r => r.IsSubInd
                                && r.ParentId.Equals(destParent.IndId, StringComparison.OrdinalIgnoreCase)
                                && r.IndName.Trim().Equals(sourceName, StringComparison.OrdinalIgnoreCase)
                                && r.SttDisplay.Trim().Equals(sourceStt, StringComparison.OrdinalIgnoreCase));
                            if (existing != null)
                            {
                                target = existing;
                            }
                            else
                            {
                                var newSub = SubIndicatorFactory.AddSubIndicator(rows, destParent, report, session, name: sourceName);
                                if (newSub != null)
                                {
                                    newSub.SttDisplay = sourceStt;
                                    if (!string.IsNullOrWhiteSpace(sourceUnit)) newSub.IndUnit = sourceUnit;
                                    if (!string.IsNullOrWhiteSpace(sourceFieldId)) newSub.FieldId = sourceFieldId;
                                    createdDynamicRows = true;
                                    target = newSub;
                                }
                            }
                        }
                    }
                    // Only aggregate indicators present in the parent template (or dynamic sub-indicators under ALLOW_ADD_ROW).
                    // Extra non-dynamic source rows do not create or write any destination rows.
                    if (target == null) continue;
                    if (target.IsSubInd) matchedDynamicRows.Add(target);
                    if (target.IsHeader || target.HasFormula) continue;
                    var sourceValues = headers.Select(column => target.IsCellReadOnly(column.FldCode) ? ""
                        : ReadValue(sourceRow, column, headers.Count, validateValues: true)).ToArray();
                    var sourceValueKey = JsonSerializer.Serialize(sourceValues.Select((value, index) => headers[index].IsStringColumn ? value
                        : decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
                            ? number.ToString("G29", CultureInfo.InvariantCulture) : ReportValueCodec.HasValue(headers[index], value) ? value : ""));
                    if (seen.TryGetValue(target, out var previous))
                    {
                        if (previous != sourceValueKey)
                            return Failure($"Nhiều dòng của {unit.UnitName} trỏ vào cùng chỉ tiêu đích nhưng khác số liệu. Chưa lưu dữ liệu.");
                        continue; // Identical repeated source rows contribute exactly once.
                    }
                    seen.Add(target, sourceValueKey);
                    for (int columnIndex = 0; columnIndex < headers.Count; columnIndex++)
                    {
                        var column = headers[columnIndex];
                        if (target.IsCellReadOnly(column.FldCode)) continue;
                        var value = sourceValues[columnIndex];
                        if (!ReportValueCodec.HasValue(column, value)) continue;
                        var key = (target, column.FldCode);
                        if (!values.TryGetValue(key, out var list)) values[key] = list = new();
                        list.Add(value);
                    }
                }
            }

            var allowAddParentIds = rows.Where(r => r.AllowAddRow).Select(r => r.IndId).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var deletedDynamicRows = rows
                .Where(r => r.IsSubInd && !r.IsNewSubIndicator
                    && allowAddParentIds.Contains(r.ParentId)
                    && !matchedDynamicRows.Contains(r))
                .ToList();
            foreach (var stale in deletedDynamicRows) rows.Remove(stale);

            int updated = 0;
            foreach (var row in rows.Where(r => !r.IsHeader && !r.HasFormula))
            foreach (var column in headers)
            {
                if (row.IsCellReadOnly(column.FldCode)) continue;
                if (!values.TryGetValue((row, column.FldCode), out var list))
                {
                    // All successfully read sources may legitimately contain blank cells.
                    // The captured baseline makes this an explicit clear in the parent payload.
                    row.SetColumnValue(column.FldCode, "");
                    updated++;
                    continue;
                }
                string result;
                if (column.IsStringColumn)
                {
                    var distinct = list.Distinct(StringComparer.Ordinal).ToList();
                    if (distinct.Count != 1)
                        return Failure($"Chỉ tiêu {row.IndCode}, cột {column.HeaderName} có nội dung khác nhau giữa các nguồn; không thể tự tổng hợp. Chưa lưu dữ liệu.");
                    result = distinct[0];
                }
                else
                {
                    var numbers = new List<decimal>();
                    foreach (var value in list)
                    {
                        if (!decimal.TryParse(value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
                            return Failure($"Chỉ tiêu {row.IndCode}, cột {column.HeaderName} có số liệu không hợp lệ. Chưa lưu dữ liệu.");
                        numbers.Add(number);
                    }
                    var numberResult = row.IndType switch
                    {
                        "4" => numbers.Average(), "5" => numbers.Max(), "6" => numbers.Min(), _ => numbers.Sum()
                    };
                    result = ReportValueCodec.ForDisplay(column, numberResult.ToString(CultureInfo.InvariantCulture));
                }
                row.SetColumnValue(column.FldCode, result);
                updated++;
            }
            IndicatorFormulaEngine.RecalculateParentSums(rows, headers);
            foreach (var row in rows.Where(r => !r.IsHeader))
            foreach (var column in headers)
            {
                var value = row.GetColumnValue(column.FldCode);
                if (row.HasFormula && !row.IsCellReadOnly(column.FldCode) && !ReportValueCodec.HasValue(column, value))
                {
                    var references = Regex.Matches(row.Formula, @"[\{\[]([^{}\[\]]+)[\}\]]")
                        .Select(m => m.Groups[1].Value.Trim()).ToList();
                    var dependencies = references.Select(key => rows.LastOrDefault(r =>
                        r.IndId.Equals(key, StringComparison.OrdinalIgnoreCase) || r.IndCode.Equals(key, StringComparison.OrdinalIgnoreCase)
                        || r.FieldId.Equals(key, StringComparison.OrdinalIgnoreCase))).ToList();
                    if (references.Count == 0 || dependencies.Any(r => r == null || ReportValueCodec.HasValue(column, r.GetColumnValue(column.FldCode))))
                        return Failure($"Công thức {row.IndCode} không tính được kết quả hợp lệ. Chưa lưu dữ liệu.");
                }
                if (ReportValueCodec.HasValue(column, value) && !column.IsStringColumn &&
                    !decimal.TryParse(ReportValueCodec.ForSave(column, value), NumberStyles.Float, CultureInfo.InvariantCulture, out _))
                    return Failure($"Kết quả tính {row.IndCode} không hợp lệ. Chưa lưu dữ liệu.");
                if (column.IsStringColumn && value.Length > (column.MaxLength > 0 ? column.MaxLength : 1000))
                    return Failure($"Nội dung {row.IndCode} vượt giới hạn ký tự. Chưa lưu dữ liệu.");
            }

            // Use each source as read during this run. Later child edits/submissions
            // belong to the next run; rereading does not provide a server transaction.
            var saved = await _writer.SaveAggregatedReportAsync(session, report, rows, headers, loaded.TopIndId, baseline, lease,
                deletedIndicators: deletedDynamicRows.Count > 0 ? deletedDynamicRows : null);
            if (!saved.Success) return Failure(saved.Message);
            if (createdDynamicRows)
            {
                var refreshed = await _reader.GetReportIndicatorsAsync(session, report);
                if (string.IsNullOrWhiteSpace(refreshed.ErrorMessage) && refreshed.Indicators.Count > 0)
                {
                    rows = refreshed.Indicators;
                    headers = refreshed.Headers;
                }
            }
            foreach (var row in rows) row.CaptureServerSnapshot(headers.Select(h => h.FldCode));
            return (true, $"Đã tổng hợp {(onlyApproved ? "đã duyệt" : "tất cả")} từ {units.Count} đơn vị ({updated} ô) và lưu báo cáo tổng hợp.", rows, headers, loaded.TopIndId);
        }
        catch (Exception ex) { return Failure(IocResponse.FormatExceptionError(ex, "Đã dừng tổng hợp")); }
    }

    private static string ReadValue(JsonElement row, ColumnHeaderInfo column, int columnCount, bool validateValues = false)
    {
        string ReadProperty(JsonElement item, string key)
        {
            if (item.TryGetProperty(key, out var raw))
            {
                if (validateValues && raw.ValueKind is not (JsonValueKind.String or JsonValueKind.Number or JsonValueKind.Null))
                    throw new InvalidOperationException($"Dữ liệu cột {column.HeaderName} có định dạng không hợp lệ. Chưa lưu dữ liệu.");
            }
            return ReportValueCodec.Read(item, key, column);
        }
        foreach (var key in new[] { column.Field, "C" + column.AttrId, column.FldCode, column.AttrCode }.Where(k => !string.IsNullOrWhiteSpace(k)).Distinct())
        {
            var value = ReadProperty(row, key);
            if (ReportValueCodec.HasValue(column, value)) return value;
        }
        if (row.TryGetProperty("ATTR_INFO", out var attrs))
        {
            if (validateValues && attrs.ValueKind is not (JsonValueKind.Array or JsonValueKind.Null))
                throw new JsonException("ATTR_INFO của nguồn có định dạng không hợp lệ. Chưa lưu dữ liệu.");
            if (attrs.ValueKind == JsonValueKind.Array)
            foreach (var item in attrs.EnumerateArray())
            {
                bool Match(string field, string expected) => !string.IsNullOrWhiteSpace(expected)
                    && IocResponse.GetString(item, field).Equals(expected, StringComparison.OrdinalIgnoreCase);
                if (Match("FLD_CODE", column.FldCode) || Match("ATTR_CODE", column.AttrCode)
                    || Match("FIELD", column.Field) || Match("ATTR_ID", column.AttrId))
                {
                    foreach (var key in new[] { "ATTR_VAL", "VAL", "VAL_0", "VALUE" })
                    {
                        var value = ReadProperty(item, key);
                        if (ReportValueCodec.HasValue(column, value)) return value;
                    }
                }
            }
        }
        if (columnCount == 1)
        foreach (var key in new[] { "VAL_0", "VAL", "VALUE", "ATTR_VAL", "RESULT", "DATA_VAL" })
        {
            var value = ReadProperty(row, key);
            if (ReportValueCodec.HasValue(column, value)) return value;
        }
        return "";
    }

    public async Task<(int SuccessCount, int FailCount, List<string> ErrorMessages)> BatchAggregateReportsAsync(
        AuthSession session, List<ReportItem> reports, int maxDegreeOfParallelism,
        IProgress<(int Current, int Total, string ReportName, bool Success, string Message)>? progress = null,
        bool onlyApproved = false, ICollection<ReportItem>? successfulReports = null)
    {
        var work = reports.Select(r => (Original: r, Report: AggregationSafety.Snapshot(r, session))).ToList();
        if (!session.IsAuthenticated) return (0, work.Count, new() { "Chưa xác thực phiên đăng nhập." });
        // Multiple catalog/assignment rows can point to the same actual P220
        // destination. Run it once and reflect its outcome on every selected row.
        var destinations = work.GroupBy(w => (IocResponse.NormalizeIdString(w.Report.TargetOrgId),
            IocResponse.NormalizeIdString(w.Report.ObjId), IocResponse.NormalizeIdString(w.Report.TimeId))).ToList();
        using var semaphore = new SemaphoreSlim(Math.Clamp(maxDegreeOfParallelism, 1, 20));
        int current = 0, successCount = 0, failCount = 0;
        var errors = new List<string>();
        await Task.WhenAll(destinations.Select(async group =>
        {
            await semaphore.WaitAsync();
            try
            {
                var result = await Run();
                foreach (var item in group)
                {
                    if (result.Success)
                    {
                        Interlocked.Increment(ref successCount);
                        if (successfulReports != null) lock (successfulReports) successfulReports.Add(item.Original);
                    }
                    else
                    {
                        Interlocked.Increment(ref failCount);
                        lock (errors) errors.Add($"{item.Report.ObjName} ({item.Report.TimeName}): {result.Message}");
                    }
                    progress?.Report((Interlocked.Increment(ref current), work.Count, item.Report.ObjName, result.Success, result.Message));
                }
                async Task<(bool Success, string Message)> Run()
                {
                    try { foreach (var item in group) AggregationSafety.ValidateReport(session, item.Report); }
                    catch (Exception ex) { return (false, ex.Message); }
                    var result = await AggregateReportAsync(session, group.First().Report, onlyApproved: onlyApproved);
                    return (result.Success, result.Message);
                }
            }
            finally { semaphore.Release(); }
        }));
        return (successCount, failCount, errors);
    }
}
