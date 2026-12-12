using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using VSR.Models;
using VSR.Services;
using VSRAuto.ApiSources;
using VSRAuto.Tasks;

namespace VSRAuto;

public partial class MainWindow : Window
{
    private readonly TaskStore _store = new();
    private readonly TaskRunner _runner;
    private readonly ObservableCollection<AutoTask> _tasks = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(30) };
    private bool _running;
    private AutoTask? _current;

    public MainWindow()
    {
        InitializeComponent();
        MRowEnabled.IsCheckedChanged += (_, _) => { if (MRowEnabled.IsChecked == true) DEnabled.IsChecked = false; };
        DEnabled.IsCheckedChanged += (_, _) => { if (DEnabled.IsChecked == true) MRowEnabled.IsChecked = false; };
        CDay.GotFocus += (_, _) => CDay.IsDropDownOpen = true;
        CKind.SelectionChanged += (_, _) => UpdateScheduleVisibility();
        _runner = new TaskRunner(_store)
        {
            PasswordChangeHandler = async challenge => await Dispatcher.UIThread.InvokeAsync(async () =>
            {
                var dlg = new PasswordChangeWindow(challenge);
                await dlg.ShowDialog(this);
                if (dlg.NewPassword != null) TIocPass.Text = dlg.NewPassword;
                return dlg.NewPassword;
            })
        };
        TaskList.ItemsSource = _tasks;
        TaskList.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<AutoTask>((t, _) =>
            new TextBlock { Text = t == null ? "" : t.Enabled ? t.Name : t.Name + " (tắt)" });
        foreach (var t in _store.Load()) _tasks.Add(t);
        LoadAccounts();
        if (_tasks.Count > 0) TaskList.SelectedIndex = 0;
        _timer.Tick += async (_, _) => await RunDueAsync();
        SPeriod.PointerEntered += (_, _) => RefreshFieldLists();
        _timer.Start();
        Opened += (_, _) =>
        {
            // Thu nhỏ cửa sổ nếu lớn hơn vùng làm việc của màn hình (DPI cao).
            if (Screens.ScreenFromWindow(this) is { } screen)
            {
                var wa = screen.WorkingArea; var k = screen.Scaling;
                Width = Math.Min(Width, wa.Width / k * 0.96); Height = Math.Min(Height, wa.Height / k * 0.94);
                Position = new Avalonia.PixelPoint(wa.X + (int)((wa.Width - Width * k) / 2), wa.Y + (int)((wa.Height - Height * k) / 2));
            }
        };
        SchedulerStatus.Text = "Bộ hẹn giờ trong app: kiểm tra mỗi 30 giây khi cửa sổ đang mở.";
    }

    private void LoadAccounts()
    {
        var names = new List<string>();
        foreach (var path in new[]
        {
            Path.Combine(AppContext.BaseDirectory, "Account.json"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VNPT", "saved_account.json")
        }.Where(File.Exists))
        {
            try { names.AddRange(CredentialFileCodec.Deserialize(File.ReadAllText(path)).Accounts.Select(a => a.Username)); } catch { }
        }
        TIoc.ItemsSource = names.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private void TaskList_OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (TaskList.SelectedItem is not AutoTask t) return;
        _current = t;
        TName.Text = t.Name; TEnabled.IsChecked = t.Enabled; TAction.SelectedIndex = (int)t.Action; TPartial.IsChecked = t.AllowPartialMatch; TTruncate.IsChecked = t.TruncateLongText;
        SUrl.Text = t.Source.Url; SMethod.SelectedIndex = (int)t.Source.Method; SBody.SelectedIndex = (int)t.Source.Body;
        SAuth.SelectedIndex = (int)t.Source.Auth; SUser.Text = t.Source.Username; SSecret.Text = SafeUnprotect(t.Source.ProtectedSecret); SHeaderName.Text = t.Source.AuthHeaderName; STokenUrl.Text = t.Source.TokenUrl; SSecurityCode.Text = SafeUnprotect(t.Source.ProtectedSecurityCode);
        SQuery.SetItems(t.Source.QueryParams); SForm.SetItems(t.Source.Parameters); SHeaders.SetItems(t.Source.Headers); SRawBody.Text = t.Source.RawBody;
        SArrayPath.Text = t.Source.ArrayPath; SFilter.Text = t.Source.RowFilter; MKey.Text = t.Mapping.KeyField.Length > 0 ? t.Mapping.KeyField : t.Source.RowKeyField; MKeyBy.SelectedIndex = t.Mapping.KeyBy == RowMatchKind.ByName ? 1 : 0; STimeout.Value = t.Source.TimeoutSeconds;
        var pg = t.Source.Paging; PEnabled.IsChecked = pg.Enabled; PPage.Text = pg.PageField; PSize.Text = pg.SizeField; PSizeValue.Value = pg.PageSize; PTotal.Text = pg.TotalField; PStart.Value = pg.StartPage; PMax.Value = pg.MaxPages; PLimit.Value = pg.MaxRecords;
        var ag = t.Source.Aggregation; AEnabled.IsChecked = ag.Enabled; AGroup.Text = ag.GroupField; AMeasures.SetItems(ag.Measures);
        UpdateBodyVisibility();
        TIoc.Text = t.Target.IocUsername; TIocPass.Text = SafeUnprotect(t.Target.ProtectedPassword);
        TReportCode.Text = t.Target.ReportCode.Length > 0 ? t.Target.ReportCode : t.Target.ReportNameContains; TPeriodMode.SelectedIndex = t.Target.AllPeriods ? 1 : 0;
        SPeriod.SetItems(t.Source.PeriodBindings); RefreshFieldLists();
        MAuto.IsChecked = t.Mapping.AutoMapByHeaderName; Mapping.SetItems(t.Mapping.Fields); RowMaps.SetItems(t.Mapping.RowMaps);
        MRowEnabled.IsChecked = t.Mapping.RowMapEnabled && !t.DynamicRows.Enabled; DEnabled.IsChecked = t.DynamicRows.Enabled; DParent.Text = t.DynamicRows.ParentMatch; DNameField.Text = t.DynamicRows.NameField; DMax.Value = t.DynamicRows.MaxNewPerRun;
        CKind.SelectedIndex = (int)t.Schedule.Kind; CDay.Text = t.Schedule.Day; CDaily.Text = t.Schedule.DailyTime; UpdateScheduleVisibility(); CSendDate.Text = t.SendDate;
        LastRun.Text = t.LastRunAt == null ? "Chưa chạy" : $"Lần chạy cuối {t.LastRunAt:dd/MM HH:mm}: {(t.LastRunOk == true ? "OK" : "LỖI")} — {t.LastResult}";
    }

    /// <summary>Đọc form vào tác vụ hiện tại. Mật khẩu API để trống thì giữ bản cũ.</summary>
    private bool Collect()
    {
        if (_current is not { } t) return false;
        t.Name = string.IsNullOrWhiteSpace(TName.Text) ? "Tác vụ" : TName.Text.Trim();
        t.Action = (AutoAction)Math.Max(0, TAction.SelectedIndex); t.AllowPartialMatch = TPartial.IsChecked == true; t.TruncateLongText = TTruncate.IsChecked == true;
        t.Source.Url = SUrl.Text?.Trim() ?? ""; t.Source.Method = (ApiMethod)Math.Max(0, SMethod.SelectedIndex); t.Source.Body = (ApiBodyKind)Math.Max(0, SBody.SelectedIndex);
        t.Source.Auth = (ApiAuthKind)Math.Max(0, SAuth.SelectedIndex); t.Source.Username = SUser.Text?.Trim() ?? ""; t.Source.AuthHeaderName = SHeaderName.Text?.Trim() ?? ""; t.Source.TokenUrl = STokenUrl.Text?.Trim() ?? "";
        t.Source.ProtectedSecret = SecretProtector.Protect(SSecret.Text ?? "");
        t.Source.ProtectedSecurityCode = SecretProtector.Protect(SSecurityCode.Text?.Trim() ?? "");
        t.Source.QueryParams = SQuery.GetItems(); t.Source.Parameters = SForm.GetItems(); t.Source.Headers = SHeaders.GetItems(); t.Source.RawBody = SRawBody.Text ?? "";
        t.Source.ArrayPath = SArrayPath.Text?.Trim() ?? ""; t.Source.RowFilter = SFilter.Text?.Trim() ?? ""; t.Source.RowKeyField = MRowEnabled.IsChecked == true ? MKey.Text?.Trim() ?? "" : ""; t.Source.TimeoutSeconds = (int)(STimeout.Value ?? 60);
        t.Target.IocUsername = TIoc.Text?.Trim() ?? ""; t.Target.ProtectedPassword = SecretProtector.Protect(TIocPass.Text ?? "");
        t.Target.ReportCode = (TReportCode.Text ?? "").Split('|')[0].Trim(); t.Target.ReportNameContains = "";
        t.Target.AllPeriods = TPeriodMode.SelectedIndex == 1; t.Source.PeriodBindings = SPeriod.GetItems();
        t.Source.Paging = new PagingConfig
        {
            Enabled = PEnabled.IsChecked == true, PageField = PPage.Text?.Trim() ?? "", SizeField = PSize.Text?.Trim() ?? "",
            PageSize = (int)(PSizeValue.Value ?? 100), TotalField = PTotal.Text?.Trim() ?? "",
            StartPage = (int)(PStart.Value ?? 1), MaxPages = (int)(PMax.Value ?? 200), MaxRecords = (int)(PLimit.Value ?? 0)
        };
        t.Source.Aggregation = new AggregationConfig { Enabled = AEnabled.IsChecked == true, GroupField = AGroup.Text?.Trim() ?? "", Measures = AMeasures.GetItems() };
        t.Mapping.AutoMapByHeaderName = MAuto.IsChecked == true;
        t.Mapping.RowMapEnabled = MRowEnabled.IsChecked == true;
        t.Mapping.KeyField = MRowEnabled.IsChecked == true ? MKey.Text?.Trim() ?? "" : ""; t.Mapping.KeyBy = MKeyBy.SelectedIndex == 1 ? RowMatchKind.ByName : RowMatchKind.ByCode;
        t.Mapping.Fields = Mapping.GetItems(); t.Mapping.RowMaps = MRowEnabled.IsChecked == true ? RowMaps.GetItems() : new();
        t.DynamicRows = new DynamicRowsConfig { Enabled = DEnabled.IsChecked == true, ParentMatch = DParent.Text?.Trim() ?? "", NameField = DNameField.Text?.Trim() ?? "", MaxNewPerRun = (int)(DMax.Value ?? 50) };
        var schedule = (t.Enabled, t.Schedule.Kind, t.Schedule.Day, t.Schedule.DailyTime);
        t.Enabled = TEnabled.IsChecked == true;
        t.Schedule.Kind = (ScheduleKind)Math.Max(0, CKind.SelectedIndex);
        t.Schedule.Day = CDay.IsVisible ? CDay.Text?.Trim() ?? "" : ""; t.Schedule.DailyTime = CDaily.Text?.Trim() ?? "07:00";
        if (schedule != (t.Enabled, t.Schedule.Kind, t.Schedule.Day, t.Schedule.DailyTime)) t.Schedule.Since = DateTime.Now;
        if (t.Schedule.Kind != ScheduleKind.Manual && !TimeOnly.TryParse(t.Schedule.DailyTime, System.Globalization.CultureInfo.InvariantCulture, out _))
            AddLog($"Lưu ý: giờ chạy viết sai ({t.Schedule.DailyTime}), viết dạng HH:mm, ví dụ 07:00. Viết sai thì lịch không chạy.");
        if (t.Schedule.Kind is ScheduleKind.Weekly or ScheduleKind.Monthly && TaskRunner.ScheduledDay(t.Schedule, DateTime.Now) == null)
            AddLog($"Lưu ý: ngày chạy viết sai ({t.Schedule.Day}). Chọn trong danh sách hoặc viết dạng {{period_end}}-5. Viết sai thì lịch không chạy.");
        t.SendDate = CSendDate.Text?.Trim() ?? "";
        if (t.SendDate.Length > 0 && PeriodInfo.CurrentMonth(DateTime.Now).Offset(t.SendDate) == null)
            AddLog($"Lưu ý: 'Ngày trình/gửi' viết sai ({t.SendDate}). Viết dạng {{period_end}}-5; chạy sẽ báo lỗi và không ghi gì.");
        if (t.SendDate.Length > 0 && t.Action == AutoAction.SaveOnly)
            AddLog("Lưu ý: 'Ngày trình/gửi' chỉ có tác dụng khi 'Hành động' (tab Chung) có trình lãnh đạo hoặc gửi báo cáo.");
        if (t.Action != AutoAction.SaveOnly && t.Schedule.Kind != ScheduleKind.Manual && t.Enabled)
            AddLog("Lưu ý: tác vụ này sẽ tự trình/gửi báo cáo theo lịch mà không cần xác nhận.");
        return true;
    }

    private static string SafeUnprotect(string v) { try { return SecretProtector.Unprotect(v); } catch { return ""; } }

    private void RefreshFieldLists()
    {
        var names = SQuery.GetItems().Concat(SForm.GetItems()).Concat(SHeaders.GetItems()).Select(k => k.Name).ToList();
        SPeriod.SetFields(names); PPage.ItemsSource = names; PSize.ItemsSource = names;
    }

    private void Ioc_OnSelectionChanged(object? s, SelectionChangedEventArgs e)
    {
        // Chọn tài khoản đã lưu thì điền sẵn mật khẩu đã lưu của VSR (nếu ô đang trống).
        if (TIoc.SelectedItem is string name && string.IsNullOrEmpty(TIocPass.Text)) TIocPass.Text = TaskRunner.FindSavedPassword(name) ?? "";
    }

    private async void LoadReports_OnClick(object? s, RoutedEventArgs e)
    {
        if (!Collect()) return;
        AddLog("Đang tải danh sách báo cáo cần nhập…");
        try
        {
            var (items, err) = await _runner.LoadReportListAsync(_current!);
            if (items.Count == 0) { AddLog("Không tải được: " + err); return; }
            TReportCode.ItemsSource = items;
            AddLog($"Đã tải {items.Count} báo cáo; bấm vào ô Mã báo cáo để chọn.");
            if (!string.IsNullOrEmpty(err)) AddLog("Lưu ý: " + err);
        }
        catch (Exception ex) { AddLog("Lỗi: " + ex.Message); }
    }

    private void Body_OnSelectionChanged(object? s, SelectionChangedEventArgs e) => UpdateBodyVisibility();
    private void UpdateScheduleVisibility()
    {
        var kind = (ScheduleKind)Math.Max(0, CKind.SelectedIndex);
        CTimePanel.IsVisible = kind != ScheduleKind.Manual; CDay.IsVisible = kind is ScheduleKind.Weekly or ScheduleKind.Monthly;
        if (!CDay.IsVisible) return;
        var days = kind == ScheduleKind.Weekly ? TaskRunner.WeekDays : Enumerable.Range(1, 31).Select(d => d.ToString()).ToArray();
        CDay.ItemsSource = new[] { "{period_end}", "{period_start}" }.Concat(days).ToList();
        // Đổi giữa tuần và tháng thì ngày cũ (vd "Thứ hai") không còn hợp lệ: đặt lại ngày đầu danh sách.
        if (TaskRunner.ScheduledDay(new ScheduleConfig { Kind = kind, Day = CDay.Text ?? "" }, DateTime.Now) == null) CDay.Text = days[0];
    }
    private void UpdateBodyVisibility() { if (SRawBody == null) return; SRawBody.IsVisible = SBody.SelectedIndex == 1; }

    private async void ImportCurl_OnClick(object? s, RoutedEventArgs e)
    {
        var box = new TextBox { AcceptsReturn = true, Height = 320, TextWrapping = Avalonia.Media.TextWrapping.Wrap, PlaceholderText = "Dán lệnh cURL (bash hoặc cmd) vào đây" };
        var ok = new Button { Content = "Nhập", IsDefault = true };
        var cancel = new Button { Content = "Hủy", IsCancel = true };
        var dlg = new Window
        {
            Title = "Import cURL", Width = 720, Height = 440, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel { Margin = new Avalonia.Thickness(16), Spacing = 10, Children = { box,
                new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 8, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right, Children = { cancel, ok } } } }
        };
        ok.Click += (_, _) => dlg.Close(true);
        cancel.Click += (_, _) => dlg.Close(false);
        if (!await dlg.ShowDialog<bool>(this)) return;
        try
        {
            var r = CurlImporter.Parse(box.Text ?? "");
            var c = r.Source;
            SUrl.Text = c.Url; SMethod.SelectedIndex = (int)c.Method; SBody.SelectedIndex = (int)c.Body;
            SQuery.SetItems(c.QueryParams); SForm.SetItems(c.Parameters); SHeaders.SetItems(c.Headers); SRawBody.Text = c.RawBody;
            SAuth.SelectedIndex = (int)c.Auth; SUser.Text = c.Username; SSecret.Text = r.PlainSecret ?? "";
            UpdateBodyVisibility(); RefreshFieldLists();
            AddLog($"Đã nhập cURL: {c.Method} {c.Url} — {c.QueryParams.Count} param, {c.Headers.Count} header, body {c.Body}.");
            foreach (var n in r.Notes) AddLog("  " + n);
        }
        catch (Exception ex) { AddLog("Import cURL lỗi: " + ex.Message); }
    }

    private async void ExportCurl_OnClick(object? s, RoutedEventArgs e)
    {
        if (!Collect()) return;
        List<(string Title, string Command)> steps, windows;
        try
        {
            steps = await CurlExporter.ExportAsync(_current!.Source, DateTime.Now, TestPeriod());
            windows = await CurlExporter.ExportAsync(_current!.Source, DateTime.Now, TestPeriod(), powerShell: true);
        }
        catch (Exception ex) { Response.Text = "Xuất cURL lỗi: " + ex.Message; return; }
        await new CurlExportWindow(steps, windows).ShowDialog(this);
    }

    private async void TestApi_OnClick(object? s, RoutedEventArgs e)
    {
        RefreshFieldLists();
        if (!Collect()) { Response.Text = "Hãy chọn hoặc tạo một tác vụ trước."; return; }
        Response.Text = "Đang gọi API…";
        try
        {
            var cfg = _current!.Source;
            var src = new ConfigurableApiSource(cfg);
            var now = DateTime.Now; var period = TestPeriod();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Dictionary<string, string>? first = null;
            if (cfg.Paging.Enabled)
            {
                first = new(StringComparer.OrdinalIgnoreCase) { [cfg.Paging.PageField] = cfg.Paging.StartPage.ToString() };
                if (!string.IsNullOrWhiteSpace(cfg.Paging.SizeField)) first[cfg.Paging.SizeField] = cfg.Paging.PageSize.ToString();
            }
            var (status, body) = await src.FetchRawAsync(now, period, default, first);
            var sb = new System.Text.StringBuilder($"HTTP {status} — {sw.ElapsedMilliseconds} ms — {body.Length} ký tự (trang đầu)\n");
            sb.Append("---- Yêu cầu đã gửi (so với Postman) ----\n").Append(src.LastRawRequest).Append("\n---- Phản hồi ----\n");
            sb.AppendLine("Tham số đã gửi: " + src.LastRequestSummary);
            var arrayPaths = ConfigurableApiSource.FindArrayPaths(body);
            if (string.IsNullOrWhiteSpace(SArrayPath.Text) && arrayPaths.Count == 1) { SArrayPath.Text = arrayPaths[0]; cfg.ArrayPath = arrayPaths[0]; src = new ConfigurableApiSource(cfg); }
            if (arrayPaths.Count > 0) sb.AppendLine("Mảng tìm thấy: " + string.Join(", ", arrayPaths));
            try
            {
                var rows = src.Parse(body);
                if (!cfg.Pivot.Enabled) rows = Pivot.Apply(rows, cfg.Pivot); // trường tính thêm
                var fields = rows.SelectMany(r => r.Metrics.Keys).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                MKey.ItemsSource = fields; AGroup.ItemsSource = fields; AMeasures.SetFields(fields); DNameField.ItemsSource = fields;
                sb.AppendLine($"Đọc được {rows.Count} bản ghi; {fields.Count} trường: {string.Join(", ", fields)}");
                var filterConds = string.IsNullOrWhiteSpace(cfg.RowFilter) ? null : Aggregator.ParseFilter(cfg.RowFilter, now, period);
                if (filterConds != null) sb.AppendLine($"Điều kiện lọc '{cfg.RowFilter}': {rows.Count(r => filterConds.All(c => c(r.Metrics)))}/{rows.Count} bản ghi của trang này thỏa.");
                if (rows.Count > 0) sb.AppendLine("Bản ghi đầu: " + string.Join("; ", rows[0].Metrics.Take(12).Select(k => $"{k.Key}={k.Value}")));
                if (cfg.Aggregation.Enabled)
                {
                    Response.Text = sb + "Đang lấy toàn bộ dữ liệu để tổng hợp…";
                    var (all, total, pages) = await src.FetchAllRawRowsAsync(now, period);
                    var agg = Aggregator.Apply(all, cfg.Aggregation, now, period);
                    var aggFields = agg.SelectMany(r => r.Metrics.Keys).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                    Mapping.SetApiFields(aggFields); RowMaps.SetApiValues(agg.Select(g => g.UnitName));
                    sb.AppendLine($"== Tổng hợp: {all.Count} bản ghi{(total != null ? $" (API báo {total})" : "")} qua {pages} trang → {agg.Count} nhóm, {sw.Elapsed.TotalSeconds:0.#} giây");
                    foreach (var g in agg.Take(40)) sb.AppendLine("  " + string.Join(" | ", g.Metrics.Select(k => $"{k.Key}={k.Value}")));
                    if (agg.Count > 40) sb.AppendLine($"  … và {agg.Count - 40} nhóm nữa");
                }
                else if (cfg.Pivot.Enabled)
                {
                    var units = Pivot.Apply(rows, cfg.Pivot);
                    Mapping.SetApiFields(units.SelectMany(r => r.Metrics.Keys).Distinct(StringComparer.OrdinalIgnoreCase).ToList());
                    RowMaps.SetApiValues(units.Select(r => r.UnitName));
                    sb.AppendLine($"== Theo đơn vị: {units.Count} dòng (gồm dòng tổng)");
                    foreach (var u in units.Take(40)) sb.AppendLine("  " + string.Join(" | ", u.Metrics.Select(k => $"{k.Key}={k.Value}")));
                    if (units.Count > 40) sb.AppendLine($"  … và {units.Count - 40} dòng nữa");
                }
                else { Mapping.SetApiFields(fields); RowMaps.SetApiValues(rows.Select(r => r.UnitName)); }
            }
            catch (Exception ex) { sb.AppendLine("Không đọc/tổng hợp được: " + ex.Message); }
            sb.AppendLine("----");
            string pretty;
            try { using var d = System.Text.Json.JsonDocument.Parse(body); pretty = System.Text.Json.JsonSerializer.Serialize(d.RootElement, new System.Text.Json.JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }); }
            catch { pretty = body; }
            sb.Append(pretty.Length > 20000 ? pretty[..20000] + "\n… (cắt bớt)" : pretty);
            Response.Text = sb.ToString();
        }
        catch (Exception ex) { Response.Text = "Lỗi: " + ex.Message; }
    }

    private async void Table_OnClick(object? s, RoutedEventArgs e)
    {
        if (Collect()) await new TableWindow(_current!, Persist).ShowDialog(this);
    }

    /// <summary>Kỳ dùng khi gửi thử: tháng hiện tại.</summary>
    private static PeriodInfo TestPeriod() => PeriodInfo.CurrentMonth(DateTime.Now);

    private async void LoadColumns_OnClick(object? s, RoutedEventArgs e)
    {
        if (!Collect()) return;
        MapStatus.Text = "Đang tải cột báo cáo…";
        try
        {
            var (cols, inds, err) = await _runner.LoadColumnsAsync(_current!);
            if (cols.Count == 0) { MapStatus.Text = "Không tải được: " + err; return; }
            Mapping.SetColumns(cols); RowMaps.SetIndicators(inds); DParent.ItemsSource = _runner.LastParents;
            MapStatus.Text = $"Đã tải {cols.Count} cột.";
        }
        catch (Exception ex) { MapStatus.Text = "Lỗi: " + ex.Message; }
    }

    private void Refresh() { var i = TaskList.SelectedIndex; var keep = _current; var copy = _tasks.ToList(); _tasks.Clear(); foreach (var t in copy) _tasks.Add(t); TaskList.SelectedItem = keep; }
    private void Persist() => _store.Save(_tasks);

    private void SaveTask_OnClick(object? s, RoutedEventArgs e) { if (!Collect()) return; Persist(); Refresh(); AddLog("Đã lưu cấu hình."); }
    private void New_OnClick(object? s, RoutedEventArgs e) { var t = new AutoTask(); _tasks.Add(t); Persist(); TaskList.SelectedItem = t; }
    private void Preset_OnClick(object? s, RoutedEventArgs e) { var t = TaskStore.VbcddhPreset(); _tasks.Add(t); Persist(); TaskList.SelectedItem = t; AddLog("Đã thêm mẫu VBCDDH; nhập mật khẩu API, chọn tài khoản IOC và báo cáo đích."); }
    private void Clone_OnClick(object? s, RoutedEventArgs e) { if (_current == null) return; Collect(); var c = _current.Clone(); _tasks.Add(c); Persist(); TaskList.SelectedItem = c; }
    private void Delete_OnClick(object? s, RoutedEventArgs e) { if (_current == null) return; var t = _current; _current = null; _tasks.Remove(t); Persist(); }

    private async void DryRun_OnClick(object? s, RoutedEventArgs e) { if (Collect()) { Persist(); await Execute(_current!, true); } }
    private async void RunNow_OnClick(object? s, RoutedEventArgs e) { if (Collect()) { Persist(); await Execute(_current!, false); } }

    private async Task Execute(AutoTask t, bool dry)
    {
        if (_running) { AddLog("Đang có tác vụ chạy, vui lòng đợi."); return; }
        _running = true;
        try
        {
            AddLog($"== {(dry ? "Chạy thử" : "Chạy")}: {t.Name}");
            var r = await _runner.RunAsync(t, dry);
            foreach (var line in r.Log) AddLog(line);
            if (!dry) { var fresh = _store.Load().FirstOrDefault(x => x.Id == t.Id); if (fresh != null) { t.LastRunAt = fresh.LastRunAt; t.LastRunOk = fresh.LastRunOk; t.LastResult = fresh.LastResult; } }
            LastRun.Text = r.Summary;
        }
        finally { _running = false; }
    }

    private async Task RunDueAsync()
    {
        if (_running) return;
        foreach (var t in _tasks.Where(t => TaskRunner.IsDue(t, DateTime.Now)).ToList())
            await Execute(t, false);
    }

    private void AddLog(string m) => LogBox.Text = string.IsNullOrWhiteSpace(LogBox.Text) ? m : LogBox.Text + Environment.NewLine + m;
}
