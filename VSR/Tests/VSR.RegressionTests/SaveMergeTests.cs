using VSR.Helpers;
using VSR.Models;
using VSR.Services;
using System.Text.Json;

internal static class SaveMergeTests
{
    public static void Run()
    {
        var headers = new List<ColumnHeaderInfo>
        {
            new() { FldCode = "FN01", DataType = "Real" },
            new() { FldCode = "FN02", DataType = "String" },
            new() { FldCode = "FN03", DataType = "String" }
        };
        var row = new IndicatorItem { IndId = "10", IndType = "1", GroupId = "1" };
        row.SetColumnValue("FN01", "0");
        row.SetColumnValue("FN02", "old");
        row.SetColumnValue("FN03", "to delete");
        row.CaptureServerSnapshot(headers.Select(h => h.FldCode));
        row.SetColumnValue("FN01", "1");
        var latest = new Dictionary<string, Dictionary<string, string>>
        { ["10"] = new() { ["FN01"] = "2", ["FN02"] = "new from server", ["FN03"] = "" } };
        var conflicts = IndicatorSaveMerge.Apply(new[] { row }, headers, latest);
        Check(conflicts.Count == 1 && row.GetColumnValue("FN01") == "1" && row.GetConflictingServerValue("FN01") == "2", "Local conflict overlay lost");
        Check(row.GetColumnValue("FN02") == "new from server" && row.GetColumnValue("FN03") == "", "Untouched cells did not receive server changes/deletions");
        Check(!row.IsCellModified("FN02") && !row.IsCellModified("FN03"), "Server refresh became local edit");
        Check(IndicatorSaveMerge.Apply(new[] { row }, headers, latest).Count == 1, "Retry silently accepted unresolved conflict");
        row.ResolveConflictKeepingLocal("FN01");
        Check(IndicatorSaveMerge.Apply(new[] { row }, headers, latest).Count == 0 && row.GetColumnValue("FN01") == "1", "Keep-local resolution broken");
        latest["10"]["FN01"] = "3";
        Check(IndicatorSaveMerge.Apply(new[] { row }, headers, latest).Count == 1, "Further remote edit was missed");
        row.ResolveConflictKeepingServer("FN01");
        Check(row.GetColumnValue("FN01") == "3" && !row.IsCellModified("FN01"), "Keep-server resolution broken");
        Console.WriteLine("PASS: Save merge refreshes remote cells, overlays local edits and preserves explicit conflict resolution");

        row.SetColumnValue("FN01", "1,0");
        latest["10"]["FN01"] = "1";
        Check(IndicatorSaveMerge.Apply(new[] { row }, headers, latest).Count == 0 && !row.HasConflict("FN01"), "Equal numeric values conflicted");
        row.SetColumnValue("FN02", "same");
        latest["10"]["FN02"] = "same";
        Check(IndicatorSaveMerge.Apply(new[] { row }, headers, latest).Count == 0, "Equal text values conflicted");
        row.SetColumnValue("FN02", "1.234");
        latest["10"]["FN02"] = "1234";
        Check(IndicatorSaveMerge.Apply(new[] { row }, headers, latest).Count == 1, "Distinct text was normalized as numeric");
        var added = new IndicatorItem { IndId = "-1", IsNewSubIndicator = true, IsSubInd = true };
        added.SetColumnValue("FN01", "7");
        IndicatorSaveMerge.Apply(new[] { added }, headers, latest);
        Check(added.GetColumnValue("FN01") == "7" && !added.HasConflict("FN01"), "New row lost local value");
        Console.WriteLine("PASS: Save merge skips equal values, preserves text distinctions and retains unsaved new rows");

        ReadOnlyCellsDoNotConflict();
    }

    private static void ReadOnlyCellsDoNotConflict()
    {
        var headers = new List<ColumnHeaderInfo>
        {
            new() { FldCode = "FN01", DataType = "Real" },
            new() { FldCode = "FN02", DataType = "Real" }
        };
        var rows = new List<IndicatorItem>
        {
            new() { IndId = "header", IndType = "2" },
            new() { IndId = "sum", IndType = "3" },
            new() { IndId = "avg", IndType = "4" },
            new() { IndId = "max", IndType = "5" },
            new() { IndId = "min", IndType = "6" },
            new() { IndId = "formula", Formula = "{A} * 2" },
            new() { IndId = "linked", IndType = "1" }
        };
        rows.Last().MarkCellReadOnly("FN01");
        var latest = new Dictionary<string, Dictionary<string, string>>();
        foreach (var row in rows)
        {
            row.SetColumnValue("FN01", "0");
            row.SetColumnValue("FN02", "0");
            row.CaptureServerSnapshot(headers.Select(h => h.FldCode));
            row.SetColumnValue("FN01", "1");
            row.SetColumnValue("FN02", "1");
            row.SetConflict("FN01", "stale conflict");
            latest[row.IndId] = new() { ["FN01"] = "2", ["FN02"] = "2" };
        }
        var conflicts = IndicatorSaveMerge.Apply(rows, headers, latest);
        Check(conflicts.Count == 1 && rows.Last().HasConflict("FN02"), "Read-only cells created invisible conflicts, or an editable conflict was ignored");
        foreach (var row in rows)
        {
            Check(!row.HasConflict("FN01") && row.GetColumnValue("FN01") == "2" && !row.IsCellModified("FN01"), "Read-only cell did not refresh/clear its stale conflict");
        }
        Check(rows.Last().GetColumnValue("FN02") == "1", "Editable cell beside a locked cell lost its local edit");
        Console.WriteLine("PASS: Computed/header/linked cells refresh without invisible conflicts; adjacent editable cells retain conflict protection");
    }

    public static async Task CheckSaveAfterImportAsync()
    {
        var headers = new List<ColumnHeaderInfo> { new() { FldCode = "FN01", AttrCode = "CTKTXH", DataType = "Real" } };
        var rows = new List<IndicatorItem>
        {
            new() { IndId = "1", IndCode = "A", ParentId = "10", Level = 1 },
            new() { IndId = "2", IndCode = "B", ParentId = "10", Level = 1 },
            new() { IndId = "3", IndCode = "C", Level = 1 },
            new() { IndId = "4" },
            new() { IndId = "10", IndType = "3" },
            new() { IndId = "20", Formula = "{A} * 2" },
            new() { IndId = "30", Formula = "{C} * 2" },
            new() { IndId = "40", IndType = "3" } // Server total with no local children.
        };
        rows[3].MarkCellReadOnly("FN01");
        var originals = new[] { "2", "3", "7", "10", "5", "4", "14", "100" };
        for (int i = 0; i < rows.Count; i++)
        {
            rows[i].SetColumnValue("FN01", originals[i]);
            rows[i].CaptureServerSnapshot(new[] { "FN01" });
        }
        // Excel imports editable input cells, then the editor recalculates derived values.
        rows[0].SetColumnValue("FN01", "1");
        rows[2].SetColumnValue("FN01", "");
        IndicatorFormulaEngine.RecalculateParentSums(rows, headers);
        var latest = rows.Select((row, i) => new { IND_ID = row.IndId, FN01 = new[] { "3", "4", "7", "12", "6", "6", "15", "200" }[i] }).ToArray();
        await using var server = new OrganizationServiceTests.LocalRestServer(200, body =>
        {
            using var json = JsonDocument.Parse(body);
            return json.RootElement.GetProperty("params")[0].GetString() == "FNC003_P220"
                ? "{\"result\":{\"MSG_CODE\":1}}"
                : JsonSerializer.Serialize(new { result = latest });
        });
        var session = new AuthSession { ApiUrl = server.Url, CookieString = "session=fixture", Uuid = "fixture", OrgId = "123" };
        var report = new ReportItem { ObjId = "456", TimeId = "202609", PeriodTypeName = "Tháng" };
        var service = new IndicatorWriteService();
        var (success, message) = await service.SaveReportDataAsync(session, report, rows, headers, "10", "500").WaitAsync(TimeSpan.FromSeconds(5));
        Check(!success && message.Contains("Có 1 ô xung đột") && rows[0].HasConflict("FN01"), "Save did not block only the genuine editable conflict");
        Check(server.Requests.Count == 1, "Conflicting data was sent to the save API");
        Check(rows[1].GetColumnValue("FN01") == "4" && rows[4].GetColumnValue("FN01") == "5", "Merge did not recalculate totals after refreshing remote input");
        Check(rows.Skip(3).All(row => !row.HasConflict("FN01")), "Save left unresolvable conflicts on read-only cells");
        rows[0].ResolveConflictKeepingLocal("FN01");
        (success, message) = await service.SaveReportDataAsync(session, report, rows, headers, "10", "500").WaitAsync(TimeSpan.FromSeconds(5));
        Check(success && server.Requests.Count == 3, "Save after resolving the editable conflict failed: " + message);
        using var request = JsonDocument.Parse(server.Requests.Last().Body);
        var parameters = request.RootElement.GetProperty("params")[1].GetString()!.Split('$');
        using var payload = JsonDocument.Parse(parameters[4]);
        var saved = payload.RootElement.EnumerateArray().ToDictionary(
            row => row.GetProperty("IND_ID").GetString()!,
            row => row.GetProperty("ATTR_INFO")[0].GetProperty("ATTR_VAL").GetString());
        Check(saved["1"] == "1" && saved["2"] == "4" && saved["3"] == "", "Merged input or explicit deletion was saved incorrectly");
        Check(saved["10"] == "5" && saved["20"] == "2" && saved["30"] == "", "Saved totals/formulas did not match merged inputs, including a cleared formula");
        Check(saved["4"] == "12" && saved["40"] == "200", "Server-linked values or totals without local children were overwritten");
        Console.WriteLine("PASS: Save after import checks editable conflicts, recalculates merged inputs and sends correct computed/linked/deleted values to P220");
    }
    /// <summary>Cột có công thức theo hàng (Tổng số = Kỳ trước + Trong kỳ) phải được gửi lên IOC dù máy chủ đang để trống.</summary>
    public static async Task CheckColumnFormulaSavedAsync()
    {
        var headers = new List<ColumnHeaderInfo>
        {
            new() { FldCode = "F1", AttrCode = "TT011", DataType = "Real", Formula = "{TT012} + {TT013}" },
            new() { FldCode = "F2", AttrCode = "TT012", DataType = "Real" },
            new() { FldCode = "F3", AttrCode = "TT013", DataType = "Real" }
        };
        var row = new IndicatorItem { IndId = "1", IndCode = "A", IndName = "Công an", IndType = "1", Level = 1 };
        row.SetColumnValue("F2", "");
        row.SetColumnValue("F3", "");
        row.CaptureServerSnapshot(new[] { "F1", "F2", "F3" });
        row.SetColumnValue("F2", "1527");
        row.SetColumnValue("F3", "3");
        IndicatorFormulaEngine.ApplyColumnFormulas(new[] { row }, headers);
        // Máy chủ: cột Tổng số trống (chưa từng được lưu), các ô nhập cũng trống.
        var latest = new[] { new { IND_ID = "1", F1 = "", F2 = "", F3 = "" } };
        await using var server = new OrganizationServiceTests.LocalRestServer(200, body =>
        {
            using var json = JsonDocument.Parse(body);
            return json.RootElement.GetProperty("params")[0].GetString() == "FNC003_P220"
                ? "{\"result\":{\"MSG_CODE\":1}}"
                : JsonSerializer.Serialize(new { result = latest });
        });
        var session = new AuthSession { ApiUrl = server.Url, CookieString = "session=fixture", Uuid = "fixture", OrgId = "123" };
        var report = new ReportItem { ObjId = "456", TimeId = "202601", PeriodTypeName = "Tháng" };
        var (success, message) = await new IndicatorWriteService().SaveReportDataAsync(session, report, new List<IndicatorItem> { row }, headers, "10", "500").WaitAsync(TimeSpan.FromSeconds(5));
        Check(success, "Save failed: " + message);
        using var request = JsonDocument.Parse(server.Requests.Last().Body);
        var parameters = request.RootElement.GetProperty("params")[1].GetString()!.Split('$');
        using var payload = JsonDocument.Parse(parameters[4]);
        var cells = payload.RootElement[0].GetProperty("ATTR_INFO").EnumerateArray()
            .ToDictionary(c => c.GetProperty("FLD_CODE").GetString()!, c => c.GetProperty("ATTR_VAL").GetString());
        Check(cells.TryGetValue("F1", out var total) && total == "1530", "Column-formula total was not sent to IOC: " + (total ?? "(missing)"));
        Console.WriteLine("PASS: Row-formula columns (Tổng số, Tỷ lệ) are recalculated after merge and sent to P220");
    }
    private static void Check(bool condition, string message)
    { if (!condition) throw new InvalidOperationException(message); }
}
