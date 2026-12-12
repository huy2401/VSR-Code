using Avalonia.Controls;
using Avalonia.Layout;
using VSRAuto.Tasks;

namespace VSRAuto.Controls;

/// <summary>Ánh xạ dòng: giá trị dòng của API (vd tên đơn vị) → chỉ tiêu của báo cáo.</summary>
public sealed class RowMapEditor : StackPanel
{
    private readonly StackPanel _rows = new() { Spacing = 4 };
    public List<string> ApiValues { get; private set; } = new();
    public List<string> Indicators { get; private set; } = new();

    public RowMapEditor()
    {
        Spacing = 6;
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,*,Auto"), ColumnSpacing = 6 };
        header.Children.Add(new TextBlock { Text = "Giá trị dòng của API (nguồn)", FontWeight = Avalonia.Media.FontWeight.SemiBold });
        var h2 = new TextBlock { Text = "Chỉ tiêu báo cáo (đích)", FontWeight = Avalonia.Media.FontWeight.SemiBold }; Grid.SetColumn(h2, 2); header.Children.Add(h2);
        var add = new Button { Content = "+ Thêm ánh xạ chỉ tiêu", HorizontalAlignment = HorizontalAlignment.Left };
        add.Click += (_, _) => AddRow(new RowMap());
        Children.Add(header); Children.Add(_rows); Children.Add(add);
    }

    public void SetApiValues(IEnumerable<string> v) { ApiValues = v.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToList(); Rebind(); }
    public void SetIndicators(IEnumerable<string> v) { Indicators = v.Distinct().ToList(); Rebind(); }

    private void Rebind()
    {
        foreach (var g in _rows.Children.OfType<Grid>())
        {
            ((AutoCompleteBox)g.Children[0]).ItemsSource = ApiValues;
            ((AutoCompleteBox)g.Children[1]).ItemsSource = Indicators;
        }
    }

    public void SetItems(IEnumerable<RowMap> items) { _rows.Children.Clear(); foreach (var i in items) AddRow(i); }

    public List<RowMap> GetItems() => _rows.Children.OfType<Grid>().Select(g => new RowMap
    {
        ApiValue = ((AutoCompleteBox)g.Children[0]).Text?.Trim() ?? "",
        Indicator = ((AutoCompleteBox)g.Children[1]).Text?.Trim() ?? ""
    }).Where(r => r.ApiValue.Length > 0 && r.Indicator.Length > 0).ToList();

    private AutoCompleteBox Box(string text, List<string> items, string hint)
    {
        var b = new AutoCompleteBox { Text = text, ItemsSource = items, MinimumPrefixLength = 0, FilterMode = AutoCompleteFilterMode.Contains, PlaceholderText = hint };
        b.GotFocus += (_, _) => { if (string.IsNullOrEmpty(b.Text)) b.IsDropDownOpen = true; };
        return b;
    }

    private void AddRow(RowMap m)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,*,Auto"), ColumnSpacing = 6 };
        var api = Box(m.ApiValue, ApiValues, "Giá trị từ API (vd Sở Y tế)");
        var ind = Box(m.Indicator, Indicators, "Chọn/gõ chỉ tiêu (mã | tên)");
        var arrow = new TextBlock { Text = "→", VerticalAlignment = VerticalAlignment.Center };
        var del = new Button { Content = "✕" };
        del.Click += (_, _) => _rows.Children.Remove(grid);
        Grid.SetColumn(arrow, 1); Grid.SetColumn(ind, 2); Grid.SetColumn(del, 3);
        grid.Children.Add(api); grid.Children.Add(ind); grid.Children.Add(arrow); grid.Children.Add(del);
        _rows.Children.Add(grid);
    }
}
