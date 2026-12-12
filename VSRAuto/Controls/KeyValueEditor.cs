using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using VSRAuto.Tasks;

namespace VSRAuto.Controls;

/// <summary>Bảng khóa/giá trị kiểu Postman: bật/tắt từng dòng, thêm bằng nút +, xóa từng dòng.</summary>
public sealed class KeyValueEditor : StackPanel
{
    private readonly StackPanel _rows = new() { Spacing = 4 };
    public string KeyHint { get; set; } = "Tên";
    public string ValueHint { get; set; } = "Giá trị";

    public KeyValueEditor()
    {
        Spacing = 6;
        var add = new Button { Content = "+ Thêm dòng", HorizontalAlignment = HorizontalAlignment.Left };
        add.Click += (_, _) => AddRow(new KeyValue());
        Children.Add(_rows);
        Children.Add(add);
    }

    public void SetItems(IEnumerable<KeyValue> items)
    {
        _rows.Children.Clear();
        foreach (var i in items) AddRow(i);
    }

    public List<KeyValue> GetItems() => _rows.Children.OfType<Grid>().Select(g => new KeyValue
    {
        Enabled = ((CheckBox)g.Children[0]).IsChecked == true,
        Name = ((TextBox)g.Children[1]).Text?.Trim() ?? "",
        Value = ((TextBox)g.Children[2]).Text ?? ""
    }).Where(k => k.Name.Length > 0).ToList();

    private void AddRow(KeyValue kv)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,2*,Auto"), ColumnSpacing = 6 };
        var on = new CheckBox { IsChecked = kv.Enabled, VerticalAlignment = VerticalAlignment.Center };
        var key = new TextBox { Text = kv.Name, PlaceholderText = KeyHint };
        var val = new TextBox { Text = kv.Value, PlaceholderText = ValueHint };
        var del = new Button { Content = "✕" };
        del.Click += (_, _) => _rows.Children.Remove(grid);
        Grid.SetColumn(key, 1); Grid.SetColumn(val, 2); Grid.SetColumn(del, 3);
        grid.Children.Add(on); grid.Children.Add(key); grid.Children.Add(val); grid.Children.Add(del);
        _rows.Children.Add(grid);
    }
}
