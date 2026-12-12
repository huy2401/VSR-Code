using System.Text.Json;
using System.Text.Json.Nodes;
using ClosedXML.Excel;
using VSR.Helpers;
using VSR.Models;
using VSR.Services;

internal static class DefaultCellTests
{
    public static async Task RunAsync()
    {
        DefaultValueTypes();
        var fixture = JsonNode.Parse(await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "Fixtures", "default-cells-20261010.json")))!;
        // A previously stored report value must not replace a blank design default.
        foreach (var row in fixture["FNC003_P105"]!.AsArray()) row!["C958088"] = "999";
        await using var server = new OrganizationServiceTests.LocalRestServer(200, body =>
        {
            using var request = JsonDocument.Parse(body);
            var parameters = request.RootElement.GetProperty("params");
            var procedure = parameters[0].GetString();
            if (string.IsNullOrEmpty(procedure)) procedure = parameters[1].GetString();
            return procedure == "FNC003_P220" ? "{\"result\":{\"MSG_CODE\":1}}"
                : JsonSerializer.Serialize(new { result = fixture[procedure!] });
        });
        var session = new AuthSession { ApiUrl = server.Url, CookieString = "session=fixture", Uuid = "fixture", OrgId = "3105323", TenantId = "85" };
        var report = new ReportItem { ObjId = "10634850", TimeId = "202610", PeriodTypeName = "Tháng" };
        var loaded = await new IndicatorReadService().GetReportIndicatorsAsync(session, report);
        Check(loaded.ErrorMessage == "", loaded.ErrorMessage);
        var headers = loaded.Headers;
        var rows = loaded.Indicators;
        var fixedRows = rows.Where(r => r.IsCellReadOnly("FN02")).ToList();
        Check(fixedRows.Count == 5 && fixedRows.All(r => r.GetColumnValue("FN02") == "" && r.IsCellEditable("FN01")),
            "10/10 capture did not lock exactly the five blank threshold cells while retaining value editors");
        Check(rows.Single(r => r.IndId == "6175904").GetColumnValue("FN02") == "999",
            "An unrelated cell was overwritten by a design default");
        foreach (var row in rows) row.CaptureServerSnapshot(headers.Select(h => h.FldCode));

        var path = Path.Combine(Path.GetTempPath(), "VSR-default-cells-" + Guid.NewGuid().ToString("N") + ".xlsx");
        try
        {
            using (var book = new XLWorkbook())
            {
                var sheet = book.AddWorksheet("Báo cáo");
                sheet.Cell(1, 1).Value = "Mã chỉ tiêu";
                sheet.Cell(1, 2).Value = "Tên chỉ tiêu";
                sheet.Cell(1, 3).Value = "Giá trị";
                sheet.Cell(1, 4).Value = "Ngưỡng cảnh báo";
                for (var i = 0; i < rows.Count; i++)
                {
                    sheet.Cell(i + 2, 1).Value = rows[i].IndCode;
                    sheet.Cell(i + 2, 2).Value = rows[i].IndName;
                    sheet.Cell(i + 2, 3).Value = 100;
                    sheet.Cell(i + 2, 4).Value = 200;
                }
                book.SaveAs(path);
            }
            var imported = await ReportExcelImporter.ImportAsync(path, rows, headers, report, session);
            Check(imported.Success && imported.MatchedCount == rows.Count, imported.Message);
            Check(fixedRows.All(r => r.GetColumnValue("FN02") == "" && r.GetColumnValue("FN01") == "100"),
                "Excel import changed a blank default or skipped its editable neighbor");
            Check(rows.Single(r => r.IndId == "6175904").GetColumnValue("FN02") == "200",
                "Excel import unnecessarily locked an entire threshold column");
            var paste = ReportClipboard.PlanPaste("300\t400", new[] { fixedRows[0] },
                new[] { "FN01", "FN02" }, headers, 0, 0);
            Check(paste.Edits.Count == 1 && paste.Edits[0].ColKey == "FN01", "Paste changed a default threshold");
            fixedRows[0].SetColumnValue("FN02", "attempted overwrite");
            Check(fixedRows[0].GetColumnValue("FN02") == "", "Model accepted a change to a default cell");

            var saved = await new IndicatorWriteService().SaveReportDataAsync(session, report, rows, headers, loaded.TopIndId, loaded.AttrId);
            Check(saved.Success, saved.Message);
            var write = server.Requests.Single(r => r.Body.Contains("FNC003_P220"));
            using var envelope = JsonDocument.Parse(write.Body);
            var arguments = envelope.RootElement.GetProperty("params")[1].GetString()!.Split('$');
            using var savedRows = JsonDocument.Parse(arguments[4]);
            foreach (var row in savedRows.RootElement.EnumerateArray())
            {
                var id = row.GetProperty("IND_ID").GetString();
                var threshold = row.GetProperty("ATTR_INFO").EnumerateArray().Single(a => a.GetProperty("FLD_CODE").GetString() == "FN02");
                Check(threshold.GetProperty("ATTR_VAL").GetString() == (id == "6175904" ? "200" : ""),
                    "Save sent stale report data over a blank default");
            }
            Check(fixedRows.All(r => r.GetColumnValue("FN02") == "" && !r.HasConflict("FN02")),
                "Fetch-before-save replaced a design default or created an invisible conflict");
        }
        finally { if (File.Exists(path)) File.Delete(path); }
        Console.WriteLine("PASS: 10/10 captured default cells load, remain blank/locked through Excel and paste, and save without stale overrides");
    }

    private static void DefaultValueTypes()
    {
        using var metadata = JsonDocument.Parse("""
            [
              {"IND_ID":1,"ATTR_CODE":"NUMBER","LINK_TYPE":2,"LINK_CONTENT":12.345},
              {"IND_ID":2,"ATTR_CODE":"NUMBER","LINK_TYPE":2,"LINK_CONTENT":null},
              {"IND_ID":3,"ATTR_CODE":"NUMBER","LINK_TYPE":2,"LINK_CONTENT":0},
              {"IND_ID":4,"ATTR_CODE":"TEXT","LINK_TYPE":2,"LINK_CONTENT":" 001.234 "},
              {"IND_ID":5,"ATTR_CODE":"NUMBER","LINK_TYPE":3,"LINK_CONTENT":""}
            ]
            """);
        var headers = new List<ColumnHeaderInfo>
        {
            new() { FldCode = "FN01", AttrCode = "NUMBER", DataType = "Real", DecimalDigits = 3 },
            new() { FldCode = "FC01", AttrCode = "TEXT", DataType = "String" }
        };
        var rows = Enumerable.Range(1, 5).Select(i => new IndicatorItem { IndId = i.ToString() }).ToList();
        rows[0].Formula = "1 + 1";
        rows[1].SetColumnValue("FN01", "stale");
        IndicatorReadService.ApplyHardLinkedCells(rows, headers, metadata.RootElement.EnumerateArray());
        Check(rows[0].GetColumnValue("FN01") == "12,345" && rows[0].IsCellReadOnly("FN01"), "Numeric default lost decimals or formula row was skipped");
        Check(rows[1].GetColumnValue("FN01") == "" && rows[1].IsCellReadOnly("FN01"), "JSON null failed to override stale data with a locked blank");
        Check(rows[2].GetColumnValue("FN01") == "0", "Zero default became blank");
        Check(rows[3].GetColumnValue("FC01") == " 001.234 ", "String default lost significant text or spaces");
        Check(rows[4].IsCellEditable("FN01"), "Input-mode link was locked");
        rows[0].Value = "99";
        rows[0].SetColumnValue("FN01", "99");
        rows[0].RestoreSavedCellValue("FN01", "99");
        var history = new EditHistory();
        history.RecordSingleEdit(rows[0], "FN01", "88", "99");
        history.Undo();
        history.Redo();
        IndicatorFormulaEngine.RecalculateParentSums(rows, headers);
        Check(rows[0].GetColumnValue("FN01") == "12,345", "Edit, undo/redo, merge or formula overwrote a design default");
    }

    private static void Check(bool passed, string message)
    { if (!passed) throw new InvalidOperationException(message); }
}
