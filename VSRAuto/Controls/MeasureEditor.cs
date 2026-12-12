using Avalonia.Controls;
using Avalonia.Layout;
using VSRAuto.Tasks;

namespace VSRAuto.Controls;

/// <summary>Khai báo các chỉ số tổng hợp: tên chỉ số, hàm (đếm/cộng...), trường, điều kiện lọc.</summary>
public sealed class MeasureEditor : StackPanel
{
    private readonly StackPanel _rows = new() { Spacing = 6 };
    private List<string> _fields = new();
    private static readonly string[] Funcs = { "Đếm dòng", "Đếm giá trị khác nhau", "Tổng", "Nhỏ nhất", "Lớn nhất" };

    public MeasureEditor()
    {
        Spacing = 6;
        Children.Add(_rows);
        var add = new Button { Content = "+ Thêm chỉ số", HorizontalAlignment = HorizontalAlignment.Left };
        add.Click += (_, _) => AddRow(new MeasureConfig());
        Children.Add(add);
    }

    public void SetFields(IEnumerable<string> fields)
    {
        _fields = fields.Where(f => !string.IsNullOrWhiteSpace(f)).Distinct().ToList();
        foreach (var g in _rows.Children.OfType<Grid>()) ((AutoCompleteBox)g.Children[2]).ItemsSource = _fields;
    }

    public void SetItems(IEnumerable<MeasureConfig> items) { _rows.Children.Clear(); foreach (var i in items) AddRow(i); }

    public List<MeasureConfig> GetItems() => _rows.Children.OfType<Grid>().Select(g => new MeasureConfig
    {
        Name = ((TextBox)g.Children[0]).Text?.Trim() ?? "",
        Func = (AggFunc)Math.Max(0, ((ComboBox)g.Children[1]).SelectedIndex),
        Field = ((AutoCompleteBox)g.Children[2]).Text?.Trim() ?? "",
        Filter = ((TextBox)g.Children[3]).Text?.Trim() ?? ""
    }).Where(m => m.Name.Length > 0).ToList();

    private void AddRow(MeasureConfig m)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("1.2*,170,*,2*,Auto"), ColumnSpacing = 6 };
        var name = new TextBox { Text = m.Name, PlaceholderText = "Tên chỉ số (vd Tổng nhiệm vụ)" };
        var func = new ComboBox { ItemsSource = Funcs, SelectedIndex = (int)m.Func, HorizontalAlignment = HorizontalAlignment.Stretch };
        var field = new AutoCompleteBox { Text = m.Field, ItemsSource = _fields, MinimumPrefixLength = 0, FilterMode = AutoCompleteFilterMode.Contains, PlaceholderText = "Trường (nếu cần)" };
        field.GotFocus += (_, _) => { if (string.IsNullOrEmpty(field.Text)) field.IsDropDownOpen = true; };
        var filter = new TextBox { Text = m.Filter, PlaceholderText = "Điều kiện, vd: trangthai = Hoàn thành; thoihan < {today}", AcceptsReturn = false };
        var del = new Button { Content = "✕" };
        del.Click += (_, _) => _rows.Children.Remove(grid);
        Grid.SetColumn(func, 1); Grid.SetColumn(field, 2); Grid.SetColumn(filter, 3); Grid.SetColumn(del, 4);
        grid.Children.Add(name); grid.Children.Add(func); grid.Children.Add(field); grid.Children.Add(filter); grid.Children.Add(del);
        _rows.Children.Add(grid);
    }
}
