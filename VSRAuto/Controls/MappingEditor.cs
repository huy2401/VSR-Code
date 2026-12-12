using Avalonia.Controls;
using Avalonia.Layout;
using VSRAuto.Engine;
using VSRAuto.Tasks;

namespace VSRAuto.Controls;

/// <summary>Ánh xạ trường API → cột báo cáo: mỗi dòng chọn từ danh sách (hoặc gõ tay), thêm bằng nút +.</summary>
public sealed class MappingEditor : StackPanel
{
    private readonly StackPanel _rows = new() { Spacing = 4 };
    public List<string> ApiFields { get; private set; } = new();
    public List<string> Columns { get; private set; } = AutoFillEngine.DefaultColumns.Select(c => c + AutoFillEngine.DefaultSuffix).ToList();

    public MappingEditor()
    {
        Spacing = 6;
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,*,*,Auto"), ColumnSpacing = 6 };
        header.Children.Add(new TextBlock { Text = "Trường API (nguồn)", FontWeight = Avalonia.Media.FontWeight.SemiBold });
        var h2 = new TextBlock { Text = "Cột báo cáo (đích)", FontWeight = Avalonia.Media.FontWeight.SemiBold }; Grid.SetColumn(h2, 2); header.Children.Add(h2);
        var h3 = new TextBlock { Text = "Quy đổi giá trị (tùy chọn)", FontWeight = Avalonia.Media.FontWeight.SemiBold }; Grid.SetColumn(h3, 3); header.Children.Add(h3);
        var add = new Button { Content = "+ Thêm ánh xạ" };
        add.Click += (_, _) => AddRow(new FieldMap());
        var auto = new Button { Content = "Tự thêm theo tên giống nhau" };
        auto.Click += (_, _) => AutoAdd();
        Children.Add(header); Children.Add(_rows);
        Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { add, auto } });
    }

    public void SetApiFields(IEnumerable<string> fields) { ApiFields = fields.Distinct().ToList(); Rebind(); }
    /// <summary>Danh sách cột đích = các cột mặc định của báo cáo (STT, Mã chỉ tiêu, Tên chỉ tiêu, Đơn vị tính) + các cột dữ liệu.</summary>
    public void SetColumns(IEnumerable<string> cols)
    {
        Columns = AutoFillEngine.DefaultColumns.Select(c => c + AutoFillEngine.DefaultSuffix).Concat(cols.Where(c => !AutoFillEngine.IsDefaultColumn(c))).Distinct().ToList();
        Rebind();
    }

    private void Rebind()
    {
        foreach (var g in _rows.Children.OfType<Grid>())
        {
            ((AutoCompleteBox)g.Children[0]).ItemsSource = ApiFields;
            ((AutoCompleteBox)g.Children[1]).ItemsSource = Columns;
        }
    }

    public void SetItems(IEnumerable<FieldMap> items) { _rows.Children.Clear(); foreach (var i in items) AddRow(i); }

    public List<FieldMap> GetItems() => _rows.Children.OfType<Grid>().Select(g => new FieldMap
    {
        ApiField = ((AutoCompleteBox)g.Children[0]).Text?.Trim() ?? "",
        Translate = ((TextBox)g.Children[3]).Text?.Trim() ?? "",
        Column = AutoFillEngine.StripDefaultSuffix(((AutoCompleteBox)g.Children[1]).Text)
    }).Where(f => f.ApiField.Length > 0 && f.Column.Length > 0).ToList();

    private void AutoAdd()
    {
        var existing = GetItems().Select(f => f.ApiField).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var f in ApiFields.Where(f => !existing.Contains(f)))
        {
            var col = Columns.FirstOrDefault(c => AutoFillEngine.NormalizeKey(AutoFillEngine.StripDefaultSuffix(c)) == AutoFillEngine.NormalizeKey(f));
            if (col != null) col = AutoFillEngine.StripDefaultSuffix(col);
            if (col != null) AddRow(new FieldMap { ApiField = f, Column = col });
        }
    }

    private AutoCompleteBox Box(string text, List<string> items, string hint)
    {
        var b = new AutoCompleteBox { Text = text, ItemsSource = items, MinimumPrefixLength = 0, FilterMode = AutoCompleteFilterMode.Contains, PlaceholderText = hint };
        b.GotFocus += (_, _) => { if (string.IsNullOrEmpty(b.Text)) b.IsDropDownOpen = true; };
        return b;
    }

    private void AddRow(FieldMap map)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,*,*,Auto"), ColumnSpacing = 6 };
        var api = Box(map.ApiField, ApiFields, "Trường API hoặc mẫu ghép {a} - {b}");
        var col = Box(AutoFillEngine.IsDefaultColumn(map.Column) ? AutoFillEngine.StripDefaultSuffix(map.Column) + AutoFillEngine.DefaultSuffix : map.Column, Columns, "Chọn/gõ cột báo cáo");
        var arrow = new TextBlock { Text = "→", VerticalAlignment = VerticalAlignment.Center };
        var tr = new TextBox { Text = map.Translate, PlaceholderText = "Quy đổi mã → chữ: 0=Chưa;1=Xong" };
        var del = new Button { Content = "✕" };
        del.Click += (_, _) => _rows.Children.Remove(grid);
        Grid.SetColumn(arrow, 1); Grid.SetColumn(col, 2); Grid.SetColumn(tr, 3); Grid.SetColumn(del, 4);
        grid.Children.Add(api); grid.Children.Add(col); grid.Children.Add(arrow); grid.Children.Add(tr); grid.Children.Add(del);
        _rows.Children.Add(grid);
    }
}
