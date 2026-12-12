using System.Text.Json;
using ClosedXML.Excel;
using VSR.Helpers;
using VSR.Models;
using VSR.Services;
using VSR.ViewModels;

if (args.Contains("--aggregation"))
{
    await AggregationSafetyTests.RunAsync();
    return;
}

if (args.Contains("--admin-expired"))
{
    await AdminExpiredReportsTests.RunAsync();
    return;
}

var tests = new (string Name, Action Run)[]
{
    ("Three new rows survive ID assignment and reload reordering", NewRowsAfterReload),
    ("Existing rows match by ID even after code changes", ExistingRowById),
    ("Ambiguous codes cannot restore a different row", AmbiguousCodes),
    ("String rows reserve counter space without growing numeric rows", StringRowHeights),
    ("Adding child rows leaves STT blank and deletion preserves manually entered STT", BlankNewRowStt)
};
foreach (var test in tests)
{
    test.Run();
    Console.WriteLine($"PASS: {test.Name}");
}
await AggregationSafetyTests.RunAsync();
await AdminExpiredReportsTests.RunAsync();
await AuthServiceTests.RunAsync();
await ReviewFixTests.RunAsync();
await CleanupTests.RunAsync();
await ArchitectureTests.RunAsync();
await OrganizationServiceTests.RunAsync();
await NotificationRetentionTests.RunAsync();
await NotificationInteractionTests.RunAsync();
await NotificationReloadTests.RunAsync();
await NotificationBulkActionTests.RunAsync();
await NotificationMemoryTests.RunAsync();
await NotificationMemoryTests.TabBadgeAppearsWithoutReloadAsync();
await ReportQueryRecoveryTests.RunAsync();
await SessionTransportTests.RunAsync();
await BatchCorrectionRequestTests.RunAsync();
await ReportScheduleTests.RunAsync();
await ReportAssignmentTests.RunAsync();
SaveMergeTests.Run();
await SaveMergeTests.CheckSaveAfterImportAsync();
await SaveMergeTests.CheckColumnFormulaSavedAsync();
await DefaultCellTests.RunAsync();
await ColumnFormulaTests.RunAsync();
await GridUiTests.RunAsync();
await SubIndicatorSttUsesActualValueAsync();
await SavedSubIndicatorDetectionAsync();
await AggregateDynamicSubIndicatorsAsync();
TrackingCatalogExcelExportWritesRows();

static void Check(bool passed, string message)
{
    if (!passed) throw new InvalidOperationException(message);
}

static void BlankNewRowStt()
{
    var vm = new ReportEditViewModel(new ReportItem { ObjId = "100" }, new AuthSession { OrgId = "10" });
    var parent = new IndicatorItem { IndId = "50", IndCode = "P", AllowAddRow = true, SttDisplay = "I", IndType = "2" };
    vm.AllIndicators.Add(parent);
    var nextParent = new IndicatorItem { IndId = "60", IndCode = "P2", AllowAddRow = true, IndType = "2", SttDisplay = "II" };
    vm.AllIndicators.Add(nextParent);
    vm.AddSubIndicator(parent);
    var first = vm.AllIndicators[1];
    Check(first.SttDisplay == "", "New child STT was generated");
    first.SttDisplay = "A.1";
    vm.AddSubIndicator(first);
    var second = vm.AllIndicators[2];
    vm.AddSubIndicator(parent);
    var third = vm.AllIndicators[3];
    Check(vm.AllIndicators.SequenceEqual(new[] { parent, first, second, third, nextParent }), "Parent button did not append within its group");
    vm.AddSubIndicator(first);
    var inserted = vm.AllIndicators[2];
    Check(inserted.IsNewSubIndicator && inserted.SttDisplay == ""
        && vm.AllIndicators[3] == second, "Child button stopped inserting directly below its row");
    vm.AddSubIndicator(nextParent);
    Check(vm.AllIndicators.Last().ParentId == "60" && vm.AllIndicators.Last().SttDisplay == "", "Empty group insertion failed");
    Check(second.SttDisplay == "" && third.SttDisplay == "", "Adding via parent/child copied or numbered STT");
    Check(first.SttDisplay == "A.1" && parent.SttDisplay == "I", "Existing STT changed on insert");
    Check(new[] { first.IndCode, second.IndCode, third.IndCode }.Distinct().Count() == 3, "Generated row identities collided");
    vm.DeleteSubIndicator(third);
    Check(first.SttDisplay == "A.1" && second.SttDisplay == "", "Deletion renumbered manual/blank STT");
}

static IndicatorItem Row(string id, string code, bool isNew = false) => new()
{
    IndId = id, IndCode = code, IsSubInd = true, IsNewSubIndicator = isNew,
    IndType = "1", GroupId = "1"
};

static Dictionary<string, string> Values(IndicatorItem row) => new(StringComparer.OrdinalIgnoreCase)
{
    ["FN01"] = row.GetColumnValue("FN01"), ["FN02"] = row.GetColumnValue("FN02")
};

static void NewRowsAfterReload()
{
    var originals = Enumerable.Range(1, 3).Select(i => Row("-1", $"new_{i}", true)).ToArray();
    for (var i = 0; i < originals.Length; i++)
    {
        originals[i].CaptureServerSnapshot(new[] { "FN01", "FN02" });
        originals[i].SetColumnValue("FN01", $"row {i + 1}");
    }
    var before = new IndicatorSnapshotIndex<Dictionary<string, string>>(originals, Values);
    var modified = new IndicatorSnapshotIndex<Dictionary<string, string>>(originals,
        row => Values(row).Where(p => row.IsCellModified(p.Key)).ToDictionary(p => p.Key, p => p.Value));
    foreach (var i in new[] { 3, 1, 2 })
    {
        var reloaded = Row((100 + i).ToString(), $"NEW_{i}");
        reloaded.SetColumnValue("FN02", "updated on server");
        reloaded.CaptureServerSnapshot(new[] { "FN01", "FN02" });
        Check(before.TryGetValue(reloaded, out var prior) && prior["FN01"] == $"row {i}", "Wrong pre-save row");
        Check(modified.TryGetValue(reloaded, out var saved) && saved.Count == 1, "Wrong modified cells");
        foreach (var cell in saved) reloaded.RestoreSavedCellValue(cell.Key, cell.Value);
        Check(reloaded.GetColumnValue("FN01") == $"row {i}" && !reloaded.IsCellModified("FN01"), "Wrong saved value/baseline");
        Check(reloaded.GetColumnValue("FN02") == "updated on server", "Untouched cell was overwritten");
    }
    Check(originals.All(r => r.IndId == "-1" && r.IsNewSubIndicator), "Changed IOC temporary IDs");
}

static void ExistingRowById()
{
    var existing = Row("321", "old_code");
    existing.SetColumnValue("FN01", "saved");
    var snapshot = new IndicatorSnapshotIndex<Dictionary<string, string>>(new[] { existing }, Values);
    Check(snapshot.TryGetValue(Row("321", "new_code"), out var values) && values["FN01"] == "saved", "Persistent ID did not match");
}

static void AmbiguousCodes()
{
    var first = Row("-1", "same", true);
    var second = Row("-1", "SAME", true);
    var blank = Row("-1", "", true);
    var snapshot = new IndicatorSnapshotIndex<Dictionary<string, string>>(new[] { first, second, blank }, Values);
    Check(!snapshot.TryGetValue(Row("900", "same"), out _), "Ambiguous code matched a row");
    Check(!snapshot.TryGetValue(Row("901", ""), out _), "Empty code matched a row");
}

static void StringRowHeights()
{
    var vm = new ReportEditViewModel(new ReportItem(), new AuthSession());
    var header = new ColumnHeaderInfo { FldCode = "FN01", DataType = "String", ColWidth = 150 };
    vm.DynamicHeaders.Add(header);
    var row = Row("100", "test");
    vm.RecalculateRowHeight(row);
    Check(row.CalculatedRowHeight >= 52, "Empty string cell has no counter space");
    row.SetColumnValue("FN01", "12312");
    vm.RecalculateRowHeight(row);
    var shortHeight = row.CalculatedRowHeight;
    row.SetColumnValue("FN01", string.Join("\n", Enumerable.Repeat("Long text", 6)));
    vm.RecalculateRowHeight(row);
    Check(row.CalculatedRowHeight > shortHeight, "Multiline string did not grow");
    header.DataType = "Real";
    row.SetColumnValue("FN01", "12312");
    vm.RecalculateRowHeight(row);
    Check(row.CalculatedRowHeight == 38, "Numeric-only row changed height");
}

static async Task SubIndicatorSttUsesActualValueAsync()
{
    var p03 = new[]
    {
        new Dictionary<string, object?> { ["ATTR_ID"] = "500", ["IND_ID"] = "1", ["SUBMIT_TYPE"] = "1" }
    };
    var s312 = new[]
    {
        new Dictionary<string, object?> { ["ATTR_ID"] = "500", ["ATTR_CODE"] = "VAL", ["FLD_CODE"] = "FN01", ["DATA_TYPE"] = "Real", ["ATTR_NAME"] = "Giá trị" }
    };
    var p105 = new[]
    {
        new Dictionary<string, object?> { ["IND_ID"] = "10", ["IND_CODE"] = "P1", ["IND_NAME"] = "Parent", ["IND_TYPE"] = "2", ["ALLOW_ADD_ROW"] = "1", ["IS_SUB_IND"] = "0", ["IND_INDEX"] = "I", ["RN"] = "1" },
        new Dictionary<string, object?> { ["IND_ID"] = "11", ["IND_CODE"] = "C1", ["IND_NAME"] = "Sub Blank STT", ["IND_TYPE"] = "1", ["IS_SUB_IND"] = "1", ["PARENT_ID"] = "10", ["IND_INDEX"] = "", ["RN"] = "2", ["ORDER_BY"] = "2" },
        new Dictionary<string, object?> { ["IND_ID"] = "12", ["IND_CODE"] = "C2", ["IND_NAME"] = "Sub Actual STT", ["IND_TYPE"] = "1", ["IS_SUB_IND"] = "1", ["PARENT_ID"] = "10", ["IND_INDEX"] = "1", ["RN"] = "3", ["ORDER_BY"] = "3" },
        new Dictionary<string, object?> { ["IND_ID"] = "13", ["IND_CODE"] = "N1", ["IND_NAME"] = "Normal Row", ["IND_TYPE"] = "1", ["IS_SUB_IND"] = "0", ["IND_INDEX"] = "", ["RN"] = "4", ["ORDER_BY"] = "4" }
    };
    await using var server = new OrganizationServiceTests.LocalRestServer(200, body =>
    {
        using var request = JsonDocument.Parse(body);
        var parameters = request.RootElement.GetProperty("params");
        var procedure = parameters[0].GetString();
        if (string.IsNullOrEmpty(procedure)) procedure = parameters[1].GetString();
        object result = procedure switch
        {
            "FNC003_P03" => p03,
            "FNC003_S312" => s312,
            "FNC003_P105" => p105,
            _ => Array.Empty<object>()
        };
        return JsonSerializer.Serialize(new { result });
    });
    var session = new AuthSession { ApiUrl = server.Url, CookieString = "session=stt-test", Uuid = "stt-test", OrgId = "100", TenantId = "85" };
    var report = new ReportItem { ObjId = "100", TimeId = "202610", PeriodTypeName = "Tháng" };
    var loaded = await new IndicatorReadService().GetReportIndicatorsAsync(session, report);
    Check(loaded.ErrorMessage == "", loaded.ErrorMessage);
    Check(loaded.Indicators.Count == 4, $"Expected 4 indicators, got {loaded.Indicators.Count}");
    Check(loaded.Indicators[0].SttDisplay == "I", $"Parent STT mismatch: '{loaded.Indicators[0].SttDisplay}'");
    Check(loaded.Indicators[1].SttDisplay == "", $"Blank sub-indicator STT was auto-numbered: '{loaded.Indicators[1].SttDisplay}'");
    Check(loaded.Indicators[2].SttDisplay == "1", $"Sub-indicator actual STT mismatch: '{loaded.Indicators[2].SttDisplay}'");
    Check(loaded.Indicators[3].SttDisplay == "", $"Normal row STT was auto-numbered: '{loaded.Indicators[3].SttDisplay}'");
    Console.WriteLine("PASS: Sub-indicators preserve actual/blank STT instead of auto-numbering from RN/ORDER_BY/stt");
}

static async Task SavedSubIndicatorDetectionAsync()
{
    var p03 = new[]
    {
        new Dictionary<string, object?> { ["ATTR_ID"] = "500", ["IND_ID"] = "1", ["SUBMIT_TYPE"] = "1" }
    };
    var s312 = new[]
    {
        new Dictionary<string, object?> { ["ATTR_ID"] = "500", ["ATTR_CODE"] = "VAL", ["FLD_CODE"] = "FN01", ["DATA_TYPE"] = "Real", ["ATTR_NAME"] = "Giá trị" }
    };
    var p105 = new[]
    {
        new Dictionary<string, object?> { ["IND_ID"] = "10", ["IND_CODE"] = "P1", ["IND_NAME"] = "Parent", ["IND_TYPE"] = "2", ["ALLOW_ADD_ROW"] = "1.0", ["IS_SUB_IND"] = "0" },
        new Dictionary<string, object?> { ["IND_ID"] = "11", ["IND_CODE"] = "C1", ["IND_NAME"] = "Decimal Sub", ["IND_TYPE"] = "1", ["IS_SUB_IND"] = "1.0", ["PARENT_ID"] = "10", ["ORG_ID"] = "100" },
        new Dictionary<string, object?> { ["IND_ID"] = "12", ["IND_CODE"] = "C2", ["IND_NAME"] = "Own Org Sub", ["IND_TYPE"] = "1", ["IS_SUB_IND"] = "0", ["PARENT_ID"] = "10", ["ORG_ID"] = "100" },
        new Dictionary<string, object?> { ["IND_ID"] = "13", ["IND_CODE"] = "C3", ["IND_NAME"] = "Foreign Org Child", ["IND_TYPE"] = "1", ["IS_SUB_IND"] = "0", ["PARENT_ID"] = "10", ["ORG_ID"] = "999" }
    };
    await using var server = new OrganizationServiceTests.LocalRestServer(200, body =>
    {
        using var request = JsonDocument.Parse(body);
        var parameters = request.RootElement.GetProperty("params");
        var procedure = parameters[0].GetString();
        if (string.IsNullOrEmpty(procedure)) procedure = parameters[1].GetString();
        object result = procedure switch
        {
            "FNC003_P03" => p03,
            "FNC003_S312" => s312,
            "FNC003_P105" => p105,
            _ => Array.Empty<object>()
        };
        return JsonSerializer.Serialize(new { result });
    });
    var session = new AuthSession { ApiUrl = server.Url, CookieString = "session=sub-detect", Uuid = "sub-detect", OrgId = "100", TenantId = "85" };
    var report = new ReportItem { ObjId = "100", TimeId = "202610", PeriodTypeName = "Tháng", TargetOrgId = "100" };
    var loaded = await new IndicatorReadService().GetReportIndicatorsAsync(session, report);
    Check(loaded.ErrorMessage == "", loaded.ErrorMessage);
    Check(loaded.Indicators[0].AllowAddRow, "ALLOW_ADD_ROW='1.0' was not recognized");
    Check(loaded.Indicators[1].IsSubInd, "IS_SUB_IND='1.0' was not recognized");
    Check(loaded.Indicators[2].IsSubInd, "Own-org saved sub-indicator under ALLOW_ADD_ROW parent was not editable");
    Check(!loaded.Indicators[3].IsSubInd, "Foreign-org child under ALLOW_ADD_ROW parent should remain locked");
    Console.WriteLine("PASS: Saved sub-indicators normalize 1.0 flags and unlock own-org children while keeping foreign-org rows locked");
}

static async Task AggregateDynamicSubIndicatorsAsync()
{
    var p03 = new[]
    {
        new Dictionary<string, object?> { ["ATTR_ID"] = "500", ["IND_ID"] = "1", ["SUBMIT_TYPE"] = "1" }
    };
    var s312 = new[]
    {
        new Dictionary<string, object?> { ["IS_LEAF"] = "1", ["ATTR_ID"] = "500", ["ATTR_CODE"] = "TXT", ["FLD_CODE"] = "FN01", ["FIELD"] = "FN01", ["DATA_TYPE"] = "String", ["ATTR_NAME"] = "Tình hình" }
    };
    var s200 = new[]
    {
        new Dictionary<string, object?> { ["ORG_ID"] = "200", ["TITLE"] = "Đơn vị con", ["ORG_NAME"] = "Đơn vị con", ["STATUS"] = "4", ["STATUS_NAME"] = "Đã duyệt" }
    };
    var masterRows = new[]
    {
        new Dictionary<string, object?> { ["IND_ID"] = "10", ["IND_CODE"] = "P1", ["IND_NAME"] = "Các dự án", ["IND_TYPE"] = "2", ["ALLOW_ADD_ROW"] = "1", ["IS_SUB_IND"] = "0", ["IND_INDEX"] = "I" },
        new Dictionary<string, object?> { ["IND_ID"] = "301", ["IND_CODE"] = "3_100_1003", ["IND_NAME"] = "Dự án đã xóa", ["IND_TYPE"] = "1", ["IS_SUB_IND"] = "1", ["PARENT_ID"] = "10", ["ORG_ID"] = "100", ["IND_INDEX"] = "9" }
    };
    var childRows = new[]
    {
        new Dictionary<string, object?> { ["IND_ID"] = "10", ["IND_CODE"] = "P1", ["IND_NAME"] = "Các dự án", ["IND_TYPE"] = "2", ["ALLOW_ADD_ROW"] = "1", ["IS_SUB_IND"] = "0", ["IND_INDEX"] = "I" },
        new Dictionary<string, object?> { ["IND_ID"] = "201", ["IND_CODE"] = "1_100_2001", ["IND_NAME"] = "Dự án A", ["IND_TYPE"] = "1", ["IS_SUB_IND"] = "1", ["PARENT_ID"] = "10", ["ORG_ID"] = "200", ["IND_INDEX"] = "1", ["FN01"] = "Tiến độ A" },
        new Dictionary<string, object?> { ["IND_ID"] = "202", ["IND_CODE"] = "2_100_2002", ["IND_NAME"] = "Dự án B", ["IND_TYPE"] = "1", ["IS_SUB_IND"] = "1", ["PARENT_ID"] = "10", ["ORG_ID"] = "200", ["IND_INDEX"] = "2", ["FN01"] = "Tiến độ B" }
    };
    string? savedBody = null;
    var deletedIds = new List<string>();
    await using var server = new OrganizationServiceTests.LocalRestServer(200, body =>
    {
        using var request = JsonDocument.Parse(body);
        var parameters = request.RootElement.GetProperty("params");
        var procedure = parameters[0].GetString();
        if (string.IsNullOrEmpty(procedure)) procedure = parameters[1].GetString();
        if (procedure == "FNC003_P09")
        {
            deletedIds.Add(parameters[1].GetString()!.Split('$').Last());
            return "{\"result\":{\"MSG_CODE\":1}}";
        }
        if (procedure == "FNC003_P220")
        {
            savedBody = parameters[1].GetString();
            return "{\"result\":{\"MSG_CODE\":1}}";
        }
        object result = procedure switch
        {
            "FNC003_P03" => p03,
            "FNC003_S312" => s312,
            "FNC006_S200" => s200,
            "FNC003_P105" => parameters[1].GetString()!.Contains("$200$")
                ? childRows
                : masterRows.Where(r => !deletedIds.Contains((string)r["IND_ID"]!)).ToArray(),
            _ => Array.Empty<object>()
        };
        return JsonSerializer.Serialize(new { result });
    });
    var session = new AuthSession { ApiUrl = server.Url, CookieString = "session=agg-sub", Uuid = "agg-sub", OrgId = "100", TenantId = "85" };
    var report = new ReportItem { Category = ReportCategoryType.Aggregate, ObjId = "100", TimeId = "2026", PeriodTypeName = "Năm", TargetOrgId = "100", InputGrantId = "701" };
    var agg = await new ReportAggregationService().AggregateReportAsync(session, report, onlyApproved: true);
    Check(agg.Success, "Dynamic sub-indicator aggregation failed: " + agg.Message);
    Check(deletedIds.SequenceEqual(new[] { "301" }), "Stale dynamic sub-indicator 301 was not deleted via FNC003_P09");
    Check(agg.Indicators.All(i => i.IndId != "301"), "Stale dynamic sub-indicator 301 remained in returned rows");
    Check(!string.IsNullOrWhiteSpace(savedBody), "FNC003_P220 was not called");
    var jsonPart = savedBody!.Split('$')[4];
    using var savedDoc = JsonDocument.Parse(jsonPart);
    var items = savedDoc.RootElement.EnumerateArray().ToList();
    var dynamicItems = items.Where(x => x.GetProperty("IND_ID").GetString() == "-1").ToList();
    Check(dynamicItems.Count == 2, $"Expected 2 dynamic sub-indicators in P220, got {dynamicItems.Count} (total {items.Count})");
    Check(items.All(x => x.GetProperty("IND_ID").GetString() != "301"), "Deleted dynamic sub-indicator 301 was still sent in P220");
    Check(dynamicItems.All(x => x.GetProperty("PARENT_ID").GetString() == "10"
        && x.GetProperty("ORG_ID").GetString() == "100"),
        "Dynamic sub-indicator metadata mismatch in P220");
    Check(dynamicItems[0].GetProperty("IND_NAME").GetString() == "Dự án A" && dynamicItems[0].GetProperty("IND_INDEX").GetString() == "1"
        && dynamicItems[0].GetProperty("ATTR_INFO")[0].GetProperty("ATTR_VAL").GetString() == "Tiến độ A",
        "First dynamic sub-indicator payload mismatch");
    Check(dynamicItems[1].GetProperty("IND_NAME").GetString() == "Dự án B" && dynamicItems[1].GetProperty("IND_INDEX").GetString() == "2"
        && dynamicItems[1].GetProperty("ATTR_INFO")[0].GetProperty("ATTR_VAL").GetString() == "Tiến độ B",
        "Second dynamic sub-indicator payload mismatch");
    Console.WriteLine("PASS: Aggregation creates and saves dynamic sub-indicators from subordinate units under ALLOW_ADD_ROW parents");
}

static void TrackingCatalogExcelExportWritesRows()
{
    var rows = new List<ReportItem>
    {
        new()
        {
            ObjName = "Báo cáo nghị quyết 10_Tháng",
            TimeName = "Tháng 10/2026",
            Status = "4",
            EndDate = "20/10/2026"
        },
        new()
        {
            ObjName = "Báo cáo nghị quyết 10_Tháng",
            TimeName = "Tháng 11/2026",
            Status = "4",
            EndDate = "20/11/2026"
        },
        new()
        {
            ObjName = "Báo cáo nghị quyết 68",
            TimeName = "Quý III/2026",
            Status = "3",
            EndDate = "25/10/2026"
        }
    };
    var path = Path.Combine(Path.GetTempPath(), "VSR-tracking-catalog-" + Guid.NewGuid().ToString("N") + ".xlsx");
    try
    {
        ReportCatalogExcelExporter.ExportTrackingCatalog(rows, path);
        using var book = new XLWorkbook(path);
        var ws = book.Worksheet("Danh mục báo cáo đã gửi");
        Check(ws.Cell(1, 1).GetString() == "STT"
            && ws.Cell(1, 2).GetString() == "Tên biểu mẫu báo cáo / Kỳ báo cáo"
            && ws.Cell(1, 3).GetString() == "Trạng thái"
            && ws.Cell(1, 4).GetString() == "Ngày duyệt",
            "Tracking catalog export headers mismatch");
        Check(ws.Cell(2, 1).GetString() == "1"
            && ws.Cell(2, 2).GetString() == "Báo cáo nghị quyết 10_Tháng"
            && ws.Cell(2, 3).GetString() == ""
            && ws.Cell(2, 4).GetString() == "",
            "Tracking catalog group 1 row mismatch");
        Check(ws.Cell(3, 1).GetString() == ""
            && ws.Cell(3, 2).GetString() == "- Tháng 10/2026"
            && ws.Cell(3, 3).GetString() == rows[0].DisplayStatusName
            && ws.Cell(3, 4).GetString() == rows[0].DisplayDateColumn,
            "Tracking catalog child 1 row mismatch");
        Check(ws.Cell(4, 1).GetString() == ""
            && ws.Cell(4, 2).GetString() == "- Tháng 11/2026"
            && ws.Cell(4, 3).GetString() == rows[1].DisplayStatusName
            && ws.Cell(4, 4).GetString() == rows[1].DisplayDateColumn,
            "Tracking catalog child 2 row mismatch");
        Check(ws.Cell(5, 1).GetString() == "2"
            && ws.Cell(5, 2).GetString() == "Báo cáo nghị quyết 68"
            && ws.Cell(5, 3).GetString() == ""
            && ws.Cell(5, 4).GetString() == "",
            "Tracking catalog group 2 row mismatch");
        Check(ws.Cell(6, 1).GetString() == ""
            && ws.Cell(6, 2).GetString() == "- Quý III/2026"
            && ws.Cell(6, 3).GetString() == rows[2].DisplayStatusName
            && ws.Cell(6, 4).GetString() == rows[2].DisplayDateColumn,
            "Tracking catalog child 3 row mismatch");
        Console.WriteLine("PASS: Tracking catalog Excel export writes grouped headers and report rows");
    }
    finally
    {
        if (File.Exists(path)) File.Delete(path);
    }
}
