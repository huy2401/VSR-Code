using VSRAuto.Engine;
using VSRAuto.Tasks;

namespace VSRAuto.ApiSources;

/// <summary>Bảng mô phỏng: đưa bản ghi của API bất kỳ vào bảng theo cấu hình cột của tác vụ. Không biết trước tên trường hay chỉ tiêu nào.</summary>
public static class ApiTable
{
    /// <summary>
    /// Danh sách cột: chưa cấu hình gì thì hiện mọi trường API; đã cấu hình thì chỉ gồm các cột đã chọn.
    /// </summary>
    public static List<TableColumn> Columns(TableConfig cfg, IEnumerable<ApiUnitMetricRow> rows) =>
        cfg.Columns.Count > 0 ? cfg.Columns.ToList() : Fields(rows).Select(f => new TableColumn { Field = f }).ToList();

    public static List<string> Fields(IEnumerable<ApiUnitMetricRow> rows) =>
        rows.SelectMany(r => r.Metrics.Keys).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    public static string Title(TableColumn c) => string.IsNullOrWhiteSpace(c.Title) ? c.Field : c.Title;

    /// <summary>Giá trị gốc của API; Field có thể là mẫu ghép như "{maDonVi} - {tenDonVi}". Không có trường thì trả rỗng.</summary>
    public static string Raw(TableColumn c, ApiUnitMetricRow row) =>
        AutoFillEngine.TryResolveField(row.Metrics, c.Field, out var v) ? v : "";

    /// <summary>Giá trị hiển thị sau khi đổi tên.</summary>
    public static string Display(TableColumn c, string raw) => c.Renames.FirstOrDefault(r => r.Name == raw)?.Value ?? raw;

    /// <summary>Đổi tên một giá trị trong cột; tên mới rỗng hoặc trùng giá trị gốc thì bỏ đổi tên.</summary>
    public static void Rename(TableColumn c, string raw, string? text)
    {
        c.Renames.RemoveAll(r => r.Name == raw);
        text = text?.Trim() ?? "";
        if (text.Length > 0 && text != raw) c.Renames.Add(new KeyValue { Name = raw, Value = text });
    }
}
