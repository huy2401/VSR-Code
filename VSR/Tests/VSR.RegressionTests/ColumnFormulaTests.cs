using System.Globalization;
using System.Text.Json;
using VSR.Models;
using VSR.Services;

internal static class ColumnFormulaTests
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    private static JsonElement Row(string id, string name, int lvl, int idx) =>
        JsonDocument.Parse($"{{\"ATTR_ID\":\"{id}\",\"ATTR_NAME\":\"{name}\",\"LVL\":{lvl},\"IDX\":{idx}}}").RootElement.Clone();

    private static ColumnHeaderInfo Col(string code, string fld, string formula = "") =>
        new() { AttrCode = code, FldCode = fld, HeaderName = code, DataType = "Real", Formula = formula };

    public static Task RunAsync()
    {
        GroupPaths();
        ColumnFormulas();
        DefaultColumnDetection();
        return Task.CompletedTask;
    }

    private static void GroupPaths()
    {
        // Thứ tự cố tình đảo để kiểm tra việc sắp theo IDX.
        var rows = new List<JsonElement>
        {
            Row("12", "Kỳ trước", 2, 3), Row("1", "Tiếp nhận", 1, 1), Row("11", "Tổng số", 2, 2),
            Row("2", "Đã xử lý", 1, 5), Row("21", "Trước hạn", 2, 6), Row("13", "Trong kỳ", 2, 4)
        };
        var paths = ReportSchemaService.BuildGroupPaths(rows);
        Check(paths["11"].SequenceEqual(new[] { "Tiếp nhận" }) && paths["13"].SequenceEqual(new[] { "Tiếp nhận" }), "Group path of first block wrong");
        Check(paths["21"].SequenceEqual(new[] { "Đã xử lý" }), "Group path did not reset for the next block");
        Check(paths["1"].Count == 0, "Top-level group must have no ancestors");
        Console.WriteLine("PASS: Multi-level header groups are rebuilt from LVL/IDX");
    }

    private static void DefaultColumnDetection()
    {
        // Như IOC web: cột mặc định theo ATTR_CODE; cột thường có chữ "nhiệm vụ"/"mã số"/"thứ tự" không bị nuốt.
        Check(ReportSchemaService.IsDefaultColumn("IND_NAME", "tên nhiệm vụ", ReportSchemaService.DefaultColumnKind.Name), "IND_NAME must be the name column");
        Check(!ReportSchemaService.IsDefaultColumn("TT01", "tên nhóm nhiệm vụ", ReportSchemaService.DefaultColumnKind.Name), "'Tên nhóm nhiệm vụ' must stay a normal column");
        Check(!ReportSchemaService.IsDefaultColumn("TT05", "văn bản giao nhiệm vụ", ReportSchemaService.DefaultColumnKind.Name), "'Văn bản giao nhiệm vụ' must stay a normal column");
        Check(!ReportSchemaService.IsDefaultColumn("TT02", "mã số thuế", ReportSchemaService.DefaultColumnKind.Code), "'Mã số thuế' must stay a normal column");
        Check(!ReportSchemaService.IsDefaultColumn("TT03", "thứ tự ưu tiên", ReportSchemaService.DefaultColumnKind.Stt), "'Thứ tự ưu tiên' must stay a normal column");
        Check(ReportSchemaService.IsDefaultColumn("", "đơn vị tính", ReportSchemaService.DefaultColumnKind.Unit), "No code: exact name fallback");
        Check(!ReportSchemaService.IsDefaultColumn("", "đơn vị tính toán", ReportSchemaService.DefaultColumnKind.Unit), "No code: partial name must not match");
        Console.WriteLine("PASS: Default columns detected by ATTR_CODE, normal columns kept");
    }

    private static void ColumnFormulas()
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("vi-VN");
            var headers = new List<ColumnHeaderInfo>
            {
                Col("TT011", "F1", "{TT012} + {TT013}"), Col("TT012", "F2"), Col("TT013", "F3"),
                Col("TT021", "F4"), Col("TT022", "F5"), Col("TT023", "F6"),
                Col("TT024", "F7", "({TT021} + {TT022}) / ({TT021} + {TT022} + {TT023}) * 100"),
                Col("TT099", "F8", "{pre#TT099}")
            };
            var row = new IndicatorItem { IndId = "r", IndCode = "r", IndName = "Công an", IndType = "1", Level = 1 };
            foreach (var (fld, value) in new[] { ("F2", "1.887"), ("F3", "3.055"), ("F4", "2.922"), ("F5", "0"), ("F6", "5") })
                row.SetColumnValue(fld, value);
            IndicatorFormulaEngine.ApplyColumnFormulas(new[] { row }, headers);

            Check(row.GetColumnValue("F1") == "4.942", "Tổng số must equal Kỳ trước + Trong kỳ, got " + row.GetColumnValue("F1"));
            Check(row.GetColumnValue("F7").StartsWith("99,8"), "Rate must be a real division, got " + row.GetColumnValue("F7"));
            Check(row.IsCellReadOnly("F1") && row.IsCellReadOnly("F7") && !row.IsCellEditable("F1"), "Formula cells must be locked");
            Check(!row.IsCellReadOnly("F2") && row.IsCellEditable("F2"), "Input cells must stay editable");
            Check(!row.IsCellReadOnly("F8"), "Unsupported formula (pre#) must not lock the column");

            row.SetColumnValue("F3", "3.000");
            IndicatorFormulaEngine.ApplyColumnFormulas(new[] { row }, headers);
            Check(row.GetColumnValue("F1") == "4.887", "Formula column did not follow edited input");

            var empty = new IndicatorItem { IndId = "e", IndCode = "e", IndName = "Trống", IndType = "1", Level = 1 };
            IndicatorFormulaEngine.ApplyColumnFormulas(new[] { empty }, headers);
            Check(empty.GetColumnValue("F1") == "" && empty.GetColumnValue("F7") == "", "Empty inputs must leave formula cells empty");
        }
        finally { CultureInfo.CurrentCulture = culture; }
        Console.WriteLine("PASS: Column formulas are applied per row, locked, real-division and skip unsupported variables");
    }
}
