using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using VSRAuto.ApiSources;
using VSRAuto.Tasks;

namespace VSRAuto;

/// <summary>
/// Bảng mô phỏng dùng cho mọi API: gọi API của tác vụ, đưa vào bảng, đổi tên cột/giá trị ngay trên bảng.
/// Tên cột, thứ tự, ẩn/hiện và tên giá trị lưu trong tasks.json (AutoTask.Table). Không ghi gì lên IOC.
/// </summary>
public sealed class TableWindow : Window
{
    private const int MaxRows = 200;
    private readonly AutoTask _task;
    private readonly Action _save;
    private readonly CalendarDatePicker _from = new();
    private readonly CalendarDatePicker _to = new();
    private readonly Button _call = new() { Content = "Gọi API" };
    private readonly TextBlock _status = new() { Text = "Chọn khoảng ngày (cho biến {period_start}, {period_end}) rồi bấm 'Gọi API'.", TextWrapping = TextWrapping.Wrap };
    private readonly StackPanel _columnList = new() { Spacing = 4 };
    private readonly Grid _table = new() { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
    private List<ApiUnitMetricRow> _rows = new();
    private List<TableColumn> _columns = new();
    private bool _changed;

    public TableWindow(AutoTask task, Action save)
    {
        _task = task; _save = save;
        // Làm việc trên bản sao, chỉ đưa vào tác vụ khi có thay đổi.
        _columns = JsonSerializer.Deserialize<List<TableColumn>>(JsonSerializer.Serialize(task.Table.Columns))!;
        Title = "Bảng mô phỏng — " + task.Name;
        Width = 1200; Height = 740; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var month = PeriodInfo.CurrentMonth(DateTime.Now);
        _from.SelectedDate = month.Start; _to.SelectedDate = month.End;

        var bar = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
        foreach (var c in new Control[] { Label("Từ ngày"), _from, Label("Đến ngày"), _to, _call })
        { c.Margin = new Thickness(0, 0, 8, 0); bar.Children.Add(c); }
        _status.Margin = new Thickness(0, 0, 0, 8);

        var add = new Button { Content = "+ Thêm cột", HorizontalAlignment = HorizontalAlignment.Stretch };
        ToolTip.SetTip(add, "Chọn một trường API trong danh sách, hoặc gõ mẫu ghép như {maDonVi} - {tenDonVi}. Xóa hết cột rồi gọi lại API để hiện mọi trường.");
        add.Click += (_, _) => { _columns.Insert(0, new TableColumn()); Changed(); RenderColumns(); RenderTable(); };
        var left = new DockPanel { Width = 380, Margin = new Thickness(0, 0, 12, 0) };
        var leftTop = new StackPanel { Spacing = 6, Margin = new Thickness(0, 0, 0, 6), Children = { new TextBlock { Text = "Cột (tích = hiện)   ·   Trường API → Tên hiển thị", FontWeight = FontWeight.SemiBold }, add } };
        DockPanel.SetDock(leftTop, Dock.Top);
        left.Children.Add(leftTop);
        left.Children.Add(new ScrollViewer { Content = _columnList, Padding = new Thickness(0, 0, 12, 0) });

        var hint = new TextBlock { Text = "Bấm đúp vào tiêu đề để đổi tên cột, bấm đúp vào ô để đổi tên giá trị đó trong cả cột (để trống = về tên gốc). Tự lưu vào tác vụ khi đóng.", TextWrapping = TextWrapping.Wrap, Foreground = Brushes.Gray, FontSize = 12, Margin = new Thickness(0, 0, 0, 8) };
        var root = new DockPanel { Margin = new Thickness(14) };
        foreach (var c in new Control[] { bar, _status, hint }) { DockPanel.SetDock(c, Dock.Top); root.Children.Add(c); }
        DockPanel.SetDock(left, Dock.Left); root.Children.Add(left);
        root.Children.Add(new ScrollViewer { Content = _table, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, Padding = new Thickness(0, 0, 14, 14) });
        Content = root;

        _call.Click += async (_, _) => await CallAsync();
        Closing += (_, _) => { if (_changed) { _task.Table.Columns = _columns.Where(c => c.Field.Length > 0).ToList(); _save(); } };
        RenderColumns();
    }

    private static TextBlock Label(string text) => new() { Text = text, VerticalAlignment = VerticalAlignment.Center };
    private void Changed() => _changed = true;

    private async Task CallAsync()
    {
        if (_from.SelectedDate is not { } from || _to.SelectedDate is not { } to || from > to) { _status.Text = "Khoảng ngày không hợp lệ."; return; }
        _call.IsEnabled = false; _status.Text = "Đang gọi API…";
        try
        {
            var s = _task.Source;
            var api = new ConfigurableApiSource(s);
            // Danh sách chi tiết nhiều trang chỉ cần xem trang đầu; có tổng hợp thì phải lấy đủ mới đúng số.
            var firstPageOnly = s.Paging.Enabled && !s.Aggregation.Enabled && !s.Pivot.Enabled;
            var period = new PeriodInfo(from.ToString("yyyyMM"), PeriodKind.Range, from, to);
            var rows = await api.FetchAsync(DateTime.Now, period, default, firstPageOnly ? 1 : null);
            ShowRows(rows);
            _status.Text = $"{rows.Count} dòng{(firstPageOnly ? $" (trang đầu{(api.LastTotal is { } t ? $", API báo tổng {t}" : "")})" : "")}"
                + (rows.Count > MaxRows ? $", bảng hiện {MaxRows} dòng đầu" : "") + $". Tham số đã gửi: {(api.LastRequestSummary.Length > 0 ? api.LastRequestSummary : "trong thân yêu cầu")}.";
        }
        catch (Exception ex) { _status.Text = "Lỗi: " + ex.Message; }
        finally { _call.IsEnabled = true; }
    }

    public void ShowRows(List<ApiUnitMetricRow> rows)
    {
        _rows = rows;
        _columns = ApiTable.Columns(new TableConfig { Columns = _columns }, rows);
        RenderColumns(); RenderTable();
    }

    private void RenderColumns()
    {
        _columnList.Children.Clear();
        var fields = ApiTable.Fields(_rows);
        foreach (var col in _columns)
        {
            var line = new Grid { Width = 360, HorizontalAlignment = HorizontalAlignment.Left, ColumnDefinitions = new ColumnDefinitions("Auto,*,*,Auto,Auto,Auto"), ColumnSpacing = 4 };
            var show = new CheckBox { IsChecked = col.Show, MinWidth = 0 };
            var field = new AutoCompleteBox { Text = col.Field, ItemsSource = fields, MinimumPrefixLength = 0, FilterMode = AutoCompleteFilterMode.Contains, PlaceholderText = "Trường API", FontSize = 12, MinWidth = 0 };
            var title = new TextBox { Text = col.Title, PlaceholderText = col.Field, FontSize = 12, MinWidth = 0 };
            ToolTip.SetTip(field, col.Field);
            show.IsCheckedChanged += (_, _) => { col.Show = show.IsChecked == true; Changed(); RenderTable(); };
            field.LostFocus += (_, _) => { var v = field.Text?.Trim() ?? ""; if (v == col.Field) return; col.Field = v; title.PlaceholderText = v; Changed(); RenderTable(); };
            title.LostFocus += (_, _) => { var v = title.Text?.Trim() ?? ""; if (v == col.Title) return; col.Title = v; Changed(); RenderTable(); };
            void OnEnter(object? _, KeyEventArgs e) { if (e.Key == Key.Enter) show.Focus(); }
            field.KeyDown += OnEnter; title.KeyDown += OnEnter;
            var cells = new Control[] { show, field, title, Small("↑", () => Move(col, -1)), Small("↓", () => Move(col, 1)), Small("✕", () => { _columns.Remove(col); Changed(); RenderColumns(); RenderTable(); }) };
            for (var i = 0; i < cells.Length; i++) { Grid.SetColumn(cells[i], i); line.Children.Add(cells[i]); }
            _columnList.Children.Add(line);
        }
    }

    private static Button Small(string text, Action click)
    {
        var b = new Button { Content = text, Padding = new Thickness(6, 4) };
        b.Click += (_, _) => click();
        return b;
    }

    private void Move(TableColumn col, int step)
    {
        var i = _columns.IndexOf(col); var j = i + step;
        if (i < 0 || j < 0 || j >= _columns.Count) return;
        (_columns[i], _columns[j]) = (_columns[j], _columns[i]);
        Changed(); RenderColumns(); RenderTable();
    }

    private void RenderTable()
    {
        _table.Children.Clear(); _table.RowDefinitions.Clear(); _table.ColumnDefinitions.Clear();
        if (_rows.Count == 0) return;
        var cols = _columns.Where(c => c.Show && c.Field.Length > 0).ToList();
        foreach (var _ in cols) _table.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        var shown = _rows.Take(MaxRows).ToList();
        for (var r = 0; r <= shown.Count; r++) _table.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        for (var c = 0; c < cols.Count; c++)
        {
            var col = cols[c];
            AddCell(0, c, ApiTable.Title(col), col.Field, header: true, text => { col.Title = text == col.Field ? "" : text; RenderColumns(); });
            for (var r = 0; r < shown.Count; r++)
            {
                var raw = ApiTable.Raw(col, shown[r]);
                AddCell(r + 1, c, ApiTable.Display(col, raw), raw, header: false, raw.Length == 0 ? null : text => ApiTable.Rename(col, raw, text));
            }
        }
    }

    private void AddCell(int row, int column, string text, string original, bool header, Action<string>? rename)
    {
        var block = new TextBlock { Text = text.Length > 300 ? text[..300] + "…" : text, TextWrapping = TextWrapping.Wrap, HorizontalAlignment = HorizontalAlignment.Left, MaxWidth = header ? 160 : 320, FontWeight = header ? FontWeight.SemiBold : FontWeight.Normal };
        var cell = new Border
        {
            BorderBrush = Brushes.LightGray, BorderThickness = new Thickness(column == 0 ? 1 : 0, row == 0 ? 1 : 0, 1, 1), Padding = new Thickness(6, 4),
            Background = header ? new SolidColorBrush(Color.Parse("#EEF2FA")) : Brushes.White, Child = block
        };
        if (text != original) ToolTip.SetTip(cell, "Gốc: " + (original.Length > 300 ? original[..300] + "…" : original));
        if (rename != null) cell.DoubleTapped += (_, _) => Edit(cell, block, text, rename);
        Grid.SetRow(cell, row); Grid.SetColumn(cell, column); _table.Children.Add(cell);
    }

    private void Edit(Border cell, TextBlock block, string text, Action<string> rename)
    {
        if (cell.Child is TextBox) return;
        var box = new TextBox { Text = text, MinWidth = Math.Max(120, block.Bounds.Width), MaxWidth = 320 };
        var done = false;
        void Finish(bool accept)
        {
            if (done) return; done = true;
            var value = box.Text?.Trim() ?? "";
            if (!accept || value == text) { cell.Child = block; return; }
            rename(value); Changed(); RenderTable();
        }
        box.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Finish(true); } else if (e.Key == Key.Escape) { e.Handled = true; Finish(false); } };
        box.LostFocus += (_, _) => Finish(true);
        cell.Child = box; box.Focus(); box.SelectAll();
    }
}
