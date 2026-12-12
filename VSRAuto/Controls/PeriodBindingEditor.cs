using Avalonia.Controls;
using Avalonia.Layout;
using VSRAuto.Tasks;

namespace VSRAuto.Controls;

/// <summary>Gắn kỳ báo cáo đích vào các trường thời gian của API (chọn từ các trường trong Params/Body/Headers).</summary>
public sealed class PeriodBindingEditor : StackPanel
{
    private readonly StackPanel _rows = new() { Spacing = 4 };
    private List<string> _fields = new();
    private static readonly string[] Kinds = { "Từ ngày của kỳ", "Đến ngày của kỳ", "Mã kỳ (vd 202606)" };

    public PeriodBindingEditor()
    {
        Spacing = 6;
        Children.Add(new TextBlock { Text = "Khi chạy, các trường dưới đây của API sẽ được thay bằng giá trị của kỳ báo cáo đang điền (ví dụ kỳ 202606 → từ 01/06/2026 đến 30/06/2026).", TextWrapping = Avalonia.Media.TextWrapping.Wrap, FontSize = 12, Foreground = Avalonia.Media.Brushes.Gray });
        Children.Add(_rows);
        var add = new Button { Content = "+ Gắn trường thời gian", HorizontalAlignment = HorizontalAlignment.Left };
        add.Click += (_, _) => AddRow(new PeriodBinding());
        Children.Add(add);
    }

    public void SetFields(IEnumerable<string> fields)
    {
        _fields = fields.Where(f => !string.IsNullOrWhiteSpace(f)).Distinct().ToList();
        foreach (var g in _rows.Children.OfType<Grid>()) ((AutoCompleteBox)g.Children[0]).ItemsSource = _fields;
    }

    public void SetItems(IEnumerable<PeriodBinding> items) { _rows.Children.Clear(); foreach (var i in items) AddRow(i); }

    public List<PeriodBinding> GetItems() => _rows.Children.OfType<Grid>().Select(g => new PeriodBinding
    {
        Field = ((AutoCompleteBox)g.Children[0]).Text?.Trim() ?? "",
        Kind = (PeriodValueKind)Math.Max(0, ((ComboBox)g.Children[1]).SelectedIndex),
        Format = ((TextBox)g.Children[2]).Text?.Trim() ?? ""
    }).Where(b => b.Field.Length > 0).ToList();

    private void AddRow(PeriodBinding b)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,200,140,Auto"), ColumnSpacing = 6 };
        var field = new AutoCompleteBox { Text = b.Field, ItemsSource = _fields, MinimumPrefixLength = 0, FilterMode = AutoCompleteFilterMode.Contains, PlaceholderText = "Chọn trường API" };
        field.GotFocus += (_, _) => { if (string.IsNullOrEmpty(field.Text)) field.IsDropDownOpen = true; };
        var kind = new ComboBox { ItemsSource = Kinds, SelectedIndex = (int)b.Kind, HorizontalAlignment = HorizontalAlignment.Stretch };
        var format = new TextBox { Text = b.Format, PlaceholderText = "Định dạng ngày" };
        var del = new Button { Content = "✕" };
        del.Click += (_, _) => _rows.Children.Remove(grid);
        Grid.SetColumn(kind, 1); Grid.SetColumn(format, 2); Grid.SetColumn(del, 3);
        grid.Children.Add(field); grid.Children.Add(kind); grid.Children.Add(format); grid.Children.Add(del);
        _rows.Children.Add(grid);
    }
}
