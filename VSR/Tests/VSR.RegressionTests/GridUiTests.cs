using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using VSR.Helpers;
using VSR.Models;
using VSR.Services;
using VSR.ViewModels;
using VSR.Views;

internal static class GridUiTests
{
    public static async Task RunAsync()
    {
        var session = HeadlessUnitTestSession.StartNew(typeof(TestApplication));
        try
        {
            await session.Dispatch(() =>
            {
                // Default constructors do not attach the IOC-loading handler in the editor.
                // Detach startup before pumping UI jobs: only synthetic sessions belong in this test.
                var main = new VSR.MainWindow { DataContext = new MainViewModel() };
                var startup = typeof(VSR.MainWindow).GetMethod("OnWindowLoaded", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
                main.Loaded -= startup.CreateDelegate<EventHandler<Avalonia.Interactivity.RoutedEventArgs>>(main);
                if (main.FindControl<DataGrid>("ReportsDataGrid") == null)
                    throw new InvalidOperationException("Main report grid did not load from XAML");
                CheckReportScheduleUi(main);
                CheckAssignmentUi(main);
                CheckStatisticsUi(main);
                main.Close();
                Console.WriteLine("PASS: Main window XAML constructs with composed view models");
    
                var vm = new ReportEditViewModel(new ReportItem(), new AuthSession());
                vm.DynamicHeaders.Add(new ColumnHeaderInfo { FldCode = "FN01", HeaderName = "Text", DataType = "String", ColWidth = 200 });
                vm.DynamicHeaders.Add(new ColumnHeaderInfo { FldCode = "FN02", HeaderName = "Number", DataType = "Real", ColWidth = 160 });
                var row = new IndicatorItem { IndId = "101", IndType = "1", IndCode = "A", IndName = "Fixture" };
                row.SetColumnValue("FN01", "1.234");
                row.SetColumnValue("FN02", "125");
                vm.AllIndicators.Add(row);
                vm.FilteredIndicators.Add(row);
                var window = new ReportEditWindow { DataContext = vm };
                var grid = window.FindControl<DataGrid>("IndicatorsGrid")!;
                var scroll = window.FindControl<ScrollViewer>("GridScrollViewer")!;
                using var interaction = new ReportGridInteraction(window, grid, scroll, () => vm, (_, _) => false, (_, _, _) => { });
                var builder = new ReportGridColumnBuilder(grid, () => vm, interaction);
                builder.Build();
                builder.Build();
                if (grid.Columns.Count != 7)
                    throw new InvalidOperationException("Rebuilding headers duplicated or lost columns");
                var column = (DataGridTemplateColumn)grid.Columns[5];
                var cell = column.CellTemplate!.Build(row)!;
                cell.DataContext = row;
                var text = cell.GetVisualDescendants().OfType<TextBox>().Single();
                if (text.Text != "1.234" || !Equals(text.Cursor, ReportGridCursors.ExcelCellCursor.Value))
                    throw new InvalidOperationException("String cell text or selection cursor changed");
                CheckFixedColumnCursors(grid);
                row.CaptureServerSnapshot(vm.DynamicHeaders.Select(h => h.FldCode));
                var numericCell = ((DataGridTemplateColumn)grid.Columns[6]).CellTemplate!.Build(row)!;
                numericCell.DataContext = row;
                var numericEditor = numericCell.GetVisualDescendants().OfType<TextBox>().Single();
                row.SetColumnValue("FN02", "126");
                var conflicts = IndicatorSaveMerge.Apply(new[] { row }, vm.DynamicHeaders.ToList(),
                    new Dictionary<string, Dictionary<string, string>> { [row.IndId] = new() { ["FN02"] = "127" } });
                if (conflicts.Count != 1 || !numericEditor.IsVisible || numericEditor.BorderBrush is not SolidColorBrush conflictBrush || conflictBrush.Color != Color.Parse("#DC2626"))
                    throw new InvalidOperationException("Editable save conflict did not show a visible red-bordered cell");
                row.ResolveConflictKeepingLocal("FN02");
                if (row.HasConflict("FN02") || numericEditor.BorderBrush is not SolidColorBrush resolvedBrush || resolvedBrush.Color == Color.Parse("#DC2626"))
                    throw new InvalidOperationException("Resolving an editable conflict did not clear its red border");
                Console.WriteLine("PASS: Editable save conflicts visibly turn red and clear after explicit resolution");
                if (numericEditor.TextAlignment != Avalonia.Media.TextAlignment.Right)
                    throw new InvalidOperationException("Numeric cell must be right-aligned (cell-box template uses TextAlignment), got " + numericEditor.TextAlignment);
                Console.WriteLine("PASS: Numeric cells are right-aligned in the compact cell template");
                window.Close();
                Console.WriteLine("PASS: Editor column builder rebuilds safely and preserves string cell content/cursor");
                CheckGroupedHeaderBand();
                CheckGridVirtualizesRows();
                CheckAutoScrollMovesVirtualizedRows();
                CheckVerticalThumbDrag();
                CheckZoomKeepsBandAlignedAndFillsHeight();
                CheckHardLinkedCellIsReadOnly();
                CheckDefaultCellSelectionBackground();
                CheckPasteIntoSelectedCell();
                CheckNumericCellEditing();
                CheckAddingRowKeepsScroll();
                CheckPastedCellsAreMarked();
            }, CancellationToken.None).ConfigureAwait(false);
        }
        finally
        {
            // Dispatch completion can resume inline on the UI thread. Dispose waits
            // for that thread to exit, so always perform disposal on a worker.
            await Task.Run(session.Dispose).ConfigureAwait(false);
        }
    }

    private static void CheckStatisticsUi(VSR.MainWindow main)
    {
        var vm = (MainViewModel)main.DataContext!;
        // Tiêu đề nhóm sidebar = vai trò của tài khoản.
        foreach (var (name, role) in new[] { ("fixture.admin", "ADMIN"), ("fixture.tonghop", "TỔNG HỢP"), ("fixture.nhapdulieu", "NHẬP LIỆU"), ("fixture.guibaocao", "GỬI BÁO CÁO") })
        {
            vm.Session = new AuthSession { Username = name, OrgType = "7", CookieString = "synthetic", Uuid = "synthetic" };
            if (vm.RoleHeaderText != role) throw new InvalidOperationException($"Role header for {name} is '{vm.RoleHeaderText}', expected '{role}'");
        }
        // Chuyển giữa Giao báo cáo / Thống kê / danh sách báo cáo loại trừ nhau.
        vm.Session = new AuthSession { Username = "fixture.tonghop", OrgType = "7", CookieString = "synthetic", Uuid = "synthetic", OrgId = "10", UnitName = "Sở A" };
        vm.IsLoggedIn = true;
        vm.SelectedNavIndex = 2;
        var statsView = main.FindControl<ReportStatisticsView>("StatisticsView")!;
        var list = main.FindControl<DataGrid>("ReportsDataGrid")!;
        vm.ShowStatisticsView();
        Dispatcher.UIThread.RunJobs();
        if (!statsView.IsEffectivelyVisible || list.IsEffectivelyVisible || vm.IsAssignmentViewActive || vm.StatisticsNavFontWeight != "Bold")
            throw new InvalidOperationException("Statistics view must replace the report list");
        vm.ShowAssignmentView();
        if (vm.IsStatisticsViewActive || statsView.IsEffectivelyVisible) throw new InvalidOperationException("Assignment and statistics views must be exclusive");
        vm.ShowStatisticsView();
        vm.SelectedNavIndex = 1;
        Dispatcher.UIThread.RunJobs();
        if (vm.IsStatisticsViewActive || !vm.IsReportContentVisible) throw new InvalidOperationException("Selecting a report tab must leave the statistics view");
        // Chỉ đơn vị hiện tại + đơn vị con trực tiếp.
        const string json = """
        {"total":5,"rows":[
          {"ORG_ID":"1","ORG_NAME":"UBND Tỉnh","ORG_PARENT_NAME":"","TOTAL":9},
          {"ORG_ID":"10","ORG_NAME":"Sở A","ORG_PARENT_NAME":"UBND Tỉnh","TOTAL":"7","ONT_TOTAL":5,"ONT_RATE":"71.43","OVT_TOTAL":2,"UNDUE_TOTAL":0},
          {"ORG_ID":"11","ORG_NAME":"Phòng A1","ORG_PARENT_NAME":"Sở A","TOTAL":3},
          {"ORG_ID":"12","ORG_NAME":"Phòng A2","ORG_PARENT_NAME":"Sở A","TOTAL":4},
          {"ORG_ID":"13","ORG_NAME":"Tổ A1-1","ORG_PARENT_NAME":"Phòng A1","TOTAL":1}]}
        """;
        var (rows, total) = ReportStatisticsService.ParseResponse(json);
        var picked = ReportStatisticsService.SelectFirstLevel(rows, "10", "Sở A");
        if (total != 5 || picked.Count != 3 || !picked[0].IsSelf || picked[0].OrgId != "10" || picked[0].Total != 7 || picked[0].OnTimeRate != 71.43m
            || picked[1].OrgName != "Phòng A1" || picked[2].OrgName != "Phòng A2" || picked.Any(r => r.OrgName is "UBND Tỉnh" or "Tổ A1-1")
            || picked[2].Stt != "3")
            throw new InvalidOperationException("Statistics must keep only the current unit and its direct children: " + string.Join(", ", picked.Select(r => r.OrgName)));
        if (ReportStatisticsService.ToHex("{\"a\":\"é\"}") != "7b2261223a22c3a9227d")
            throw new InvalidOperationException("Statistics post data must be hex-encoded UTF-8 like CommonUtil.toHex");
        var timed = new ReportEditViewModel(new ReportItem { UpdateDate = "08/12/2026 16:52:07", ApprovedDate = "01/01/2026" }, new AuthSession());
        var untimed = new ReportEditViewModel(new ReportItem(), new AuthSession());
        var raised = new List<string>();
        untimed.PropertyChanged += (_, e) => raised.Add(e.PropertyName ?? "");
        untimed.RefreshUpdateTime(new DateTime(2026, 12, 12, 9, 22, 3));
        if (untimed.UpdateTimeText != "12/12/2026 09:22:03" || !untimed.HasUpdateTime || !raised.Contains("UpdateTimeText"))
            throw new InvalidOperationException("Saving must refresh the banner update time immediately");
        untimed = new ReportEditViewModel(new ReportItem(), new AuthSession());
        if (timed.UpdateTimeText != "08/12/2026 16:52:07" || !timed.HasUpdateTime || untimed.HasUpdateTime)
            throw new InvalidOperationException("Editor banner must show the report update time when known");
        // Thông báo giao việc của báo cáo tổng hợp (tên không có chữ "tổng hợp") không được tính vào Nhập liệu.
        var admin = new AuthSession { Username = "hatinh.adm1", OrgType = "7", CookieString = "synthetic", Uuid = "synthetic" };
        var assigned = new NotificationItem { ActionName = "Giao báo cáo", ObjName = "Chỉ tiêu phát triển KTXH", InputGrantId = "555" };
        if (assigned.GetTargetCategoryIndex(admin) != 0) throw new InvalidOperationException("Without a hint the assignment defaults to input");
        assigned.CategoryHint = 4;
        if (assigned.GetTargetCategoryIndex(admin) != 4 || assigned.ReportMatchKey() != "G555")
            throw new InvalidOperationException("A notification for a report known as aggregate must count under Tổng hợp, not Nhập liệu");
        var inputList = new List<ReportItem> { new() { InputGrantId = "1", ObjId = "10", TimeId = "100" }, new() { InputGrantId = "2", ObjId = "20", TimeId = "200" }, new() { InputGrantId = "3", ObjId = "30", TimeId = "300" } };
        var kept = ReportCatalogService.ExcludeAggregate(inputList, new[] { new ReportItem { InputGrantId = "1", ObjId = "10", TimeId = "100" }, new ReportItem { InputGrantId = "9", ObjId = "30", TimeId = "300" } });
        if (kept.Count != 1 || kept[0].InputGrantId != "2" || kept[0].Stt != 1)
            throw new InvalidOperationException("Aggregate reports must not stay in the input list");
        Console.WriteLine("PASS: Role header, statistics view switching and first-level unit filter");
    }

    private static void CheckAssignmentUi(VSR.MainWindow main)
    {
        var vm = (MainViewModel)main.DataContext!;
        var menu = main.FindControl<Border>("AssignmentMenu")!;
        foreach (var name in new[] { "fixture.admin", "fixture.tonghop", "fixture.nhapdulieu", "fixture.guibaocao" })
        {
            vm.Session = new AuthSession { Username = name, OrgType = "7", CookieString = "synthetic", Uuid = "synthetic" };
            Dispatcher.UIThread.RunJobs();
            if (menu.IsVisible != name is "fixture.admin" or "fixture.tonghop")
                throw new InvalidOperationException("Assignment menu is not restricted to Admin/Aggregate: " + name);
        }
        var session = new AuthSession { Username = "fixture.tonghop", OrgType = "7", CookieString = "synthetic", Uuid = "synthetic",
            OrgId = "123", UnitName = "Đơn vị giao", ApiUrl = "http://127.0.0.1:9/ioc/RestService" };
        vm.Session = session;
        vm.IsLoggedIn = true;
        vm.SelectedNavIndex = 2;
        var view = main.FindControl<ReportAssignmentView>("AssignmentView")!;
        var reportList = main.FindControl<DataGrid>("ReportsDataGrid")!;
        if (!view.Attach(session) || view.Attach(session)) throw new InvalidOperationException("Assignment view must attach once per session");
        vm.ShowAssignmentView();
        Dispatcher.UIThread.RunJobs();
        var panels = view.GetLogicalDescendants().OfType<ReportAssignmentPanel>().ToList();
        if (!view.IsEffectivelyVisible || reportList.IsEffectivelyVisible || vm.Navigation.TrackingTabFontWeight != "Normal"
            || vm.AssignmentNavFontWeight != "Bold" || panels.Count != 2
            || panels.Select(p => p.DataContext).OfType<ReportAssignmentViewModel>().Count(v => v.IsRevoke) != 1)
            throw new InvalidOperationException($"Assignment view must replace the report list inside the main window (view {view.IsEffectivelyVisible}, list {reportList.IsEffectivelyVisible}, tab {vm.Navigation.TrackingTabFontWeight}, nav {vm.AssignmentNavFontWeight}, panels {panels.Count})");
        view.Assign!.SetForms(new[] { new VSR.Services.AssignmentForm("10634856", "CTKTXH_TUAN", "Báo cáo tuần", "Tuần", "6") });
        // Nút Giao/Thu hồi nằm trên thanh tiêu đề và đổi theo tab con đang mở.
        var run = view.FindControl<Button>("BtnRun")!;
        var tabs = view.FindControl<TabControl>("Tabs")!;
        Dispatcher.UIThread.RunJobs();
        var assignText = run.Content as string;
        tabs.SelectedIndex = 1;
        Dispatcher.UIThread.RunJobs();
        var revokeText = run.Content as string;
        tabs.SelectedIndex = 0;
        Dispatcher.UIThread.RunJobs();
        if (assignText?.Contains("Giao") != true || revokeText?.Contains("Thu hồi") != true || run.Content as string != assignText)
            throw new InvalidOperationException($"Header run button must follow the assignment tab ({assignText} / {revokeText})");
        if (Environment.GetEnvironmentVariable("VSR_UI_SNAPSHOT") is { Length: > 0 } snapshot)
        {
            main.Width = 1600; main.Height = 960;
            main.Show();
            for (var k = 0; k < 3; k++) { main.UpdateLayout(); Dispatcher.UIThread.RunJobs(); }
            main.CaptureRenderedFrame()?.Save(snapshot);
        }
        // Chọn lại đúng tab đang chọn: rời mục Giao báo cáo, tab được tô sáng lại.
        vm.SelectTrackingTab();
        Dispatcher.UIThread.RunJobs();
        if (view.IsEffectivelyVisible || !reportList.IsEffectivelyVisible || vm.Navigation.TrackingTabFontWeight != "Bold" || view.Session != session)
            throw new InvalidOperationException("Selecting a report tab must return to the report list and keep assignment state");
        vm.ShowAssignmentView();
        vm.Session = new AuthSession { Username = "fixture.nhapdulieu", OrgType = "7", CookieString = "synthetic", Uuid = "synthetic" };
        Dispatcher.UIThread.RunJobs();
        if (vm.IsAssignmentViewActive || view.Session != null || view.Assign != null)
            throw new InvalidOperationException("Switching to an account without permission must close and clear the assignment view");
        Console.WriteLine("PASS: Assignment menu is limited to Admin/Aggregate and opens inside the main window in place of the report list");
    }

    private static void CheckReportScheduleUi(VSR.MainWindow main)
    {
        var vm = (MainViewModel)main.DataContext!;
        var bulk = main.FindControl<Button>("BtnAdjustReportSchedules")!;
        var report = ReportScheduleTests.Report();
        var actionColumn = main.FindControl<DataGrid>("ReportsDataGrid")!.Columns.OfType<DataGridTemplateColumn>().Last();
        var actions = actionColumn.CellTemplate!.Build(report)!;
        actions.DataContext = report;
        ((Panel)main.Content!).Children.Add(actions);
        var extend = actions.GetVisualDescendants().OfType<Button>().Single(b => b.Content is TextBlock { Text: "Gia hạn" });
        foreach (var name in new[] { "fixture.admin", "hatinh.adm1", "fixture.tonghop", "fixture.nhap", "fixture.gui" })
        {
            vm.Session = new AuthSession { Username = name, OrgType = "7", CookieString = "synthetic", Uuid = "synthetic" };
            vm.SelectedNavIndex = 5;
            Dispatcher.UIThread.RunJobs();
            var allowed = name is "fixture.admin" or "hatinh.adm1";
            if (bulk.IsVisible != allowed || extend.IsVisible != allowed)
                throw new InvalidOperationException("Expired schedule buttons are not restricted to Admin: " + name);
            if (allowed)
            {
                vm.IsAdjustingReportSchedule = true;
                Dispatcher.UIThread.RunJobs();
                if (extend.IsEnabled || bulk.IsEnabled) throw new InvalidOperationException("Schedule buttons remain enabled while saving");
                vm.IsAdjustingReportSchedule = false;
                vm.IsLoadingReports = true;
                Dispatcher.UIThread.RunJobs();
                if (extend.IsEnabled || bulk.IsEnabled) throw new InvalidOperationException("Schedule buttons remain enabled while loading");
                vm.IsLoadingReports = false;
            }
            vm.SelectedNavIndex = 3;
            Dispatcher.UIThread.RunJobs();
            if (bulk.IsVisible != allowed || extend.IsVisible != allowed) throw new InvalidOperationException("Approval tab schedule buttons are not restricted to Admin: " + name);
            vm.SelectedNavIndex = 2;
            Dispatcher.UIThread.RunJobs();
            if (bulk.IsVisible || extend.IsVisible) throw new InvalidOperationException("Schedule buttons leaked outside Approval/Expired tabs");
        }

        var dialog = new ReportScheduleDialog(new[] { report });
        try
        {
            dialog.Show();
            Dispatcher.UIThread.RunJobs();
            var start = dialog.FindControl<TextBox>("TxtOpenAt")!;
            var end = dialog.FindControl<TextBox>("TxtCloseAt")!;
            var error = dialog.FindControl<TextBlock>("TxtError")!;
            if (start.Text != report.StartDate || end.Text != report.EndDate + " 23:59:59")
                throw new InvalidOperationException("Schedule dialog did not initialize current report dates");
            start.Text = "31/02/2026";
            if (dialog.TryGetRange(out _, out _) || !error.IsVisible) throw new InvalidOperationException("Invalid schedule input did not show an error");
            start.Text = DateTime.Today.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture);
            if (dialog.TryGetRange(out _, out _)) throw new InvalidOperationException("Expired end time was accepted by schedule dialog");
            end.Text = DateTime.Today.AddDays(2).ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture);
            if (!dialog.TryGetRange(out var parsedStart, out var parsedEnd) || error.IsVisible || parsedStart != DateTime.Today || parsedEnd != DateTime.Today.AddDays(2).AddDays(1).AddSeconds(-1))
                throw new InvalidOperationException("Valid schedule date-only range did not preserve opening/end-of-day values");
            dialog.FindControl<Button>("BtnApplySchedule")!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            if (!dialog.IsConfirmed || dialog.OpenAt != parsedStart || dialog.CloseAt != parsedEnd)
                throw new InvalidOperationException("Schedule dialog confirm did not return chosen date range");
        }
        finally { dialog.Close(); }
        Console.WriteLine("PASS: Expired schedule UI enforces role/tab/busy states and dialog validates/returns selected dates");
    }

    private static void CheckGridVirtualizesRows()
    {
        var vm = new ReportEditViewModel(new ReportItem(), new AuthSession());
        for (var c = 1; c <= 9; c++)
            vm.DynamicHeaders.Add(new ColumnHeaderInfo { FldCode = "F" + c, HeaderName = "C" + c, DataType = "Real", ColWidth = 120 });
        for (var r = 0; r < 94; r++)
        {
            var row = new IndicatorItem { IndId = "r" + r, IndType = "1", IndCode = "R" + r, IndName = "Đơn vị số " + r };
            vm.AllIndicators.Add(row); vm.FilteredIndicators.Add(row);
        }
        var window = new ReportEditWindow { DataContext = vm, Width = 1500, Height = 900 };
        var grid = window.FindControl<DataGrid>("IndicatorsGrid")!;
        var scroll = window.FindControl<ScrollViewer>("GridScrollViewer")!;
        using var interaction = new ReportGridInteraction(window, grid, scroll, () => vm, (_, _) => false, (_, _, _) => { });
        window.Show();
        new ReportGridColumnBuilder(grid, () => vm, interaction).Build();
        window.UpdateLayout();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var rows = grid.GetVisualDescendants().OfType<DataGridRow>().Count();
        if (rows >= 94)
            throw new InvalidOperationException($"Grid realized all {rows} rows: opening a report would build every cell and take seconds");
        window.Close();
        Console.WriteLine($"PASS: Grid virtualizes rows ({rows} of 94 realized) so opening a report does not build every cell");
    }

    private static void CheckZoomKeepsBandAlignedAndFillsHeight()
    {
        var vm = new ReportEditViewModel(new ReportItem(), new AuthSession());
        for (var c = 1; c <= 9; c++)
            vm.DynamicHeaders.Add(new ColumnHeaderInfo { FldCode = "F" + c, HeaderName = "C" + c, DataType = "Real", ColWidth = 120, GroupPath = c <= 3 ? new[] { "A" } : c <= 7 ? new[] { "B" } : new[] { "C" } });
        for (var r = 0; r < 94; r++)
        {
            var row = new IndicatorItem { IndId = "r" + r, IndType = "1", IndCode = "R" + r, IndName = "Đơn vị số " + r };
            vm.AllIndicators.Add(row); vm.FilteredIndicators.Add(row);
        }
        var window = new ReportEditWindow { DataContext = vm, Width = 1500, Height = 900 };
        var grid = window.FindControl<DataGrid>("IndicatorsGrid")!;
        var scroll = window.FindControl<ScrollViewer>("GridScrollViewer")!;
        var zoomHost = window.FindControl<LayoutTransformControl>("GridZoomContainer")!;
        using var interaction = new ReportGridInteraction(window, grid, scroll, () => vm, (_, _) => false, (_, _, _) => { });
        window.Show();
        new ReportGridColumnBuilder(grid, () => vm, interaction).Build();
        foreach (var zoom in new[] { 1.0, 0.5, 1.5 })
        {
            var scale = (ScaleTransform)zoomHost.LayoutTransform!;
            scale.ScaleX = zoom; scale.ScaleY = zoom;
            for (var k = 0; k < 3; k++) { window.UpdateLayout(); Dispatcher.UIThread.RunJobs(); }

            var firstLeaf = grid.GetVisualDescendants().OfType<DataGridColumnHeader>()
                .Where(h => h.IsVisible && h.Bounds.Width > 0)
                .Select(h => h.TranslatePoint(new Point(0, 0), window)!.Value.X).OrderBy(x => x).ElementAt(3);
            var band = window.FindControl<Canvas>("GroupBandCanvas")!;
            var firstGroup = band.Children.OfType<Border>().First().TranslatePoint(new Point(0, 0), window)!.Value.X;
            if (Math.Abs(firstLeaf - firstGroup) > 2)
                throw new InvalidOperationException($"Zoom {zoom}: merged header starts at {firstGroup:F0} but its first column starts at {firstLeaf:F0}");
            var visibleHeight = grid.Bounds.Height * zoom;
            if (zoom <= 1 && Math.Abs(visibleHeight - scroll.Bounds.Height) > scroll.Bounds.Height * 0.05)
                throw new InvalidOperationException($"Zoom {zoom}: grid covers {visibleHeight:F0}px of {scroll.Bounds.Height:F0}px viewport");
        }
        window.Close();
        Console.WriteLine("PASS: Zooming keeps merged header cells aligned with their columns and the grid fills the viewport height");
    }

    private static void CheckAutoScrollMovesVirtualizedRows()
    {
        var vm = new ReportEditViewModel(new ReportItem(), new AuthSession());
        for (var c = 1; c <= 3; c++)
            vm.DynamicHeaders.Add(new ColumnHeaderInfo { FldCode = "F" + c, HeaderName = "C" + c, DataType = "Real", ColWidth = 120 });
        for (var r = 0; r < 94; r++)
        {
            var row = new IndicatorItem { IndId = "r" + r, IndType = "1", IndCode = "R" + r, IndName = "Đơn vị số " + r };
            vm.AllIndicators.Add(row); vm.FilteredIndicators.Add(row);
        }
        var window = new ReportEditWindow { DataContext = vm, Width = 1500, Height = 900 };
        var grid = window.FindControl<DataGrid>("IndicatorsGrid")!;
        var scroll = window.FindControl<ScrollViewer>("GridScrollViewer")!;
        using var interaction = new ReportGridInteraction(window, grid, scroll, () => vm, (_, _) => false, (_, _, _) => { });
        window.Show();
        new ReportGridColumnBuilder(grid, () => vm, interaction).Build();
        for (var k = 0; k < 3; k++) { window.UpdateLayout(); Dispatcher.UIThread.RunJobs(); }
        // Dòng 0 có thể được DataGrid giữ lại làm dòng hiện hành, nên đo bằng dòng cuối cùng đang được vẽ.
        int FirstRow() => grid.GetVisualDescendants().OfType<DataGridRow>().Max(r => r.Index);
        var before = FirstRow();
        interaction.ScrollRowsBy(18 * 15);
        window.UpdateLayout(); Dispatcher.UIThread.RunJobs();
        var down = FirstRow();
        interaction.ScrollRowsBy(-18 * 10);
        window.UpdateLayout(); Dispatcher.UIThread.RunJobs();
        var up = FirstRow();
        if (down <= before || up >= down)
            throw new InvalidOperationException($"Drag-select auto-scroll did not move rows (start {before}, after down {down}, after up {up})");
        window.Close();
        Console.WriteLine("PASS: Drag-select auto-scroll moves the virtualized grid down and up by rows");
    }

    private static void CheckVerticalThumbDrag()
    {
        var vm = new ReportEditViewModel(new ReportItem(), new AuthSession());
        for (var c = 1; c <= 4; c++)
            vm.DynamicHeaders.Add(new ColumnHeaderInfo { FldCode = "F" + c, HeaderName = "C" + c, DataType = "String", ColWidth = 190 });
        var rnd = new Random(3);
        for (var r = 0; r < 60; r++)
        {
            var row = new IndicatorItem { IndId = "r" + r, IndType = "1", IndCode = "R" + r, IndName = "Dự án khu công nghiệp số " + r };
            for (var c = 1; c <= 4; c++) row.SetColumnValue("F" + c, string.Join(" ", Enumerable.Repeat("Hồ sơ thủ tục đã hoàn thành", rnd.Next(1, 14))));
            vm.AllIndicators.Add(row); vm.FilteredIndicators.Add(row);
        }
        var window = new ReportEditWindow { DataContext = vm, Width = 1200, Height = 780 };
        var grid = window.FindControl<DataGrid>("IndicatorsGrid")!;
        var scroll = window.FindControl<ScrollViewer>("GridScrollViewer")!;
        using var interaction = new ReportGridInteraction(window, grid, scroll, () => vm, (_, _) => false, (_, _, _) => { });
        window.Show();
        new ReportGridColumnBuilder(grid, () => vm, interaction).Build();
        for (var k = 0; k < 3; k++) { window.UpdateLayout(); Dispatcher.UIThread.RunJobs(); }
        var bar = window.FindControl<Avalonia.Controls.Primitives.ScrollBar>("GridVerticalScrollBar")!;
        var thumb = bar.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.Thumb>().First();
        int Top() => grid.GetVisualDescendants().OfType<DataGridRow>().Where(r => r.IsVisible && r.Bounds.Bottom > 0).Min(r => r.Index);
        Point Center() => thumb.TranslatePoint(new Point(thumb.Bounds.Width / 2, thumb.Bounds.Height / 2), window)!.Value;
        void Drag(double dy)
        {
            var p = Center();
            window.MouseDown(p, MouseButton.Left);
            for (var i = 1; i <= 10; i++) { window.MouseMove(p + new Point(0, dy * i / 10), RawInputModifiers.LeftMouseButton); window.UpdateLayout(); Dispatcher.UIThread.RunJobs(); }
            window.MouseUp(p + new Point(0, dy), MouseButton.Left);
            window.UpdateLayout(); Dispatcher.UIThread.RunJobs();
        }
        bool InsideWindow() => bar.IsEffectivelyVisible
            && bar.TranslatePoint(new Point(bar.Bounds.Width, bar.Bounds.Height), window)!.Value is var corner
            && corner.X <= window.Bounds.Width + 0.5 && corner.Y <= window.Bounds.Height + 0.5;
        if (!InsideWindow()) throw new InvalidOperationException("Vertical scrollbar is outside the visible window");
        var start = Top();
        Drag(400);
        var down = Top();
        Drag(-150);
        var up1 = Top();
        Drag(-400);
        var up2 = Top();
        if (!(down > start && up1 < down && up2 < up1 && Math.Abs(bar.Value - grid.VerticalScrollBarValue()) < 1))
            throw new InvalidOperationException($"Dragging the vertical scrollbar did not move rows (start {start}, down {down}, up {up1}, {up2})");
        // Phóng to 200%: thanh cuộn vẫn nằm trong cửa sổ và vẫn kéo được.
        typeof(ReportEditWindow).GetMethod("ApplyZoom", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(window, new object[] { 2.0 });
        for (var k = 0; k < 3; k++) { window.UpdateLayout(); Dispatcher.UIThread.RunJobs(); }
        var zoomStart = Top();
        Drag(300);
        if (!InsideWindow() || Top() <= zoomStart) throw new InvalidOperationException("Vertical scrollbar is not usable when zoomed in");
        // Lăn chuột trên lưới: thanh cuộn ngoài cập nhật theo.
        var before = bar.Value;
        window.MouseWheel(grid.TranslatePoint(new Point(200, 200), window)!.Value, new Vector(0, -3));
        window.UpdateLayout(); Dispatcher.UIThread.RunJobs();
        if (bar.Value <= before) throw new InvalidOperationException("Outer vertical scrollbar does not follow mouse-wheel scrolling");
        if (Environment.GetEnvironmentVariable("VSR_UI_SNAPSHOT_GRID") is { Length: > 0 } shot) window.CaptureRenderedFrame()?.Save(shot);
        Console.WriteLine("PASS: Vertical scrollbar stays inside the window at any zoom, drags rows up/down and follows the mouse wheel");
        window.Close();
    }

    private static double VerticalScrollBarValue(this DataGrid grid) =>
        grid.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.ScrollBar>().First(b => b.Name == "PART_VerticalScrollbar").Value;

    private static void CheckGroupedHeaderBand()
    {
        var vm = new ReportEditViewModel(new ReportItem(), new AuthSession());
        void Add(string fld, string name, params string[] path) =>
            vm.DynamicHeaders.Add(new ColumnHeaderInfo { FldCode = fld, HeaderName = name, DataType = "Real", ColWidth = 100, GroupPath = path });
        Add("F1", "Tổng số", "Tiếp nhận"); Add("F2", "Kỳ trước", "Tiếp nhận"); Add("F3", "Trong kỳ", "Tiếp nhận");
        Add("F4", "Trước hạn", "Đã xử lý"); Add("F5", "Đúng hạn", "Đã xử lý");
        var window = new ReportEditWindow { DataContext = vm, Width = 1400, Height = 500 };
        window.Show();
        var grid = window.FindControl<DataGrid>("IndicatorsGrid")!;
        var scroll = window.FindControl<ScrollViewer>("GridScrollViewer")!;
        using var interaction = new ReportGridInteraction(window, grid, scroll, () => vm, (_, _) => false, (_, _, _) => { });
        new ReportGridColumnBuilder(grid, () => vm, interaction).Build();
        window.UpdateLayout();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        var band = grid.Parent is Grid host ? host.Children.OfType<Canvas>().SingleOrDefault() : null;
        if (band == null) throw new InvalidOperationException("Group band overlay was not attached to the grid");
        var cells = band.Children.OfType<Border>().ToList();
        var labels = cells.Select(c => ((TextBlock)c.Child!).Text).ToList();
        if (!labels.SequenceEqual(new[] { "Tiếp nhận", "Đã xử lý" }))
            throw new InvalidOperationException("Group band must merge columns into one cell per group, got: " + string.Join("|", labels));
        if (Math.Abs(cells[0].Width - 300) > 6 || Math.Abs(cells[1].Width - 200) > 6)
            throw new InvalidOperationException($"Merged group cells must span their columns' widths, got {cells[0].Width}/{cells[1].Width}");
        if (!grid.Classes.Contains("grouped-header-1"))
            throw new InvalidOperationException("Header row was not made two-tier tall");
        window.Close();
        Console.WriteLine("PASS: Multi-level header draws merged group cells over their columns in a two-tier header");
    }

    private static void CheckHardLinkedCellIsReadOnly()
    {
        var vm = new ReportEditViewModel(new ReportItem(), new AuthSession());
        vm.DynamicHeaders.Add(new ColumnHeaderInfo { FldCode = "FC01", AttrCode = "NQ70_01", HeaderName = "Phương pháp", DataType = "String" });
        vm.DynamicHeaders.Add(new ColumnHeaderInfo { FldCode = "FN01", AttrCode = "NQ70_02", HeaderName = "Giá trị", DataType = "Real" });
        var row = new IndicatorItem { IndId = "6088943", IndType = "1", GroupId = "1", IndName = "Sản lượng điện" };
        row.SetColumnValue("FC01", "Tổng sản lượng điện thương phẩm thực tế bán ra");
        row.SetColumnValue("FN01", "163,143");
        row.SetDefaultColumnValue("FC01", row.GetColumnValue("FC01"));
        vm.AllIndicators.Add(row);
        vm.FilteredIndicators.Add(row);

        var grid = new DataGrid { ItemsSource = vm.FilteredIndicators, AutoGenerateColumns = false };
        for (var i = 0; i < 5; i++) grid.Columns.Add(new DataGridTextColumn());
        var scroll = new ScrollViewer { Content = grid };
        var host = new Window { Content = scroll, Width = 1100, Height = 350 };
        using var interaction = new ReportGridInteraction(host, grid, scroll, () => vm, (_, _) => false, (_, _, _) => { });
        new ReportGridColumnBuilder(grid, () => vm, interaction).Build();
        try
        {
            host.Show();
            Dispatcher.UIThread.RunJobs();
            var readOnlyCell = ((DataGridTemplateColumn)grid.Columns[5]).CellTemplate!.Build(row)!;
            readOnlyCell.DataContext = row;
            var readOnlyEditor = readOnlyCell.GetVisualDescendants().OfType<TextBox>().Single();
            var readOnlyText = readOnlyCell.GetVisualDescendants().OfType<TextBlock>().First(t => t.Text?.Contains("Tổng sản lượng") == true);
            if (readOnlyEditor.IsVisible || !readOnlyText.IsVisible || row.IsCellEditable("FC01"))
                throw new InvalidOperationException("Hard-linked IOC cell was still editable or its fixed value was hidden");
            if (((Border)readOnlyCell).Background is not SolidColorBrush fixedBrush || fixedBrush.Color != Color.Parse("#E2E8F0"))
                throw new InvalidOperationException("Default cell did not have a gray background");

            var editableCell = ((DataGridTemplateColumn)grid.Columns[6]).CellTemplate!.Build(row)!;
            editableCell.DataContext = row;
            var editableEditor = editableCell.GetVisualDescendants().OfType<TextBox>().Single();
            if (!editableEditor.IsVisible || !row.IsCellEditable("FN01"))
                throw new InvalidOperationException("Normal cell beside hard-linked IOC cell became read-only");

            var clear = ReportClipboard.PlanClear(new[] { row }, new[] { "FC01", "FN01" });
            if (clear.Any(e => e.ColKey == "FC01") || clear.Count(e => e.ColKey == "FN01") != 1)
                throw new InvalidOperationException("Clear selection did not preserve the hard-linked IOC cell");

            var paste = ReportClipboard.PlanPaste("thay đổi\t200", new[] { row }, new[] { "FC01", "FN01" }, vm.DynamicHeaders.ToList(), 0, 0);
            if (paste.Edits.Any(e => e.ColKey == "FC01") || paste.Edits.Count(e => e.ColKey == "FN01") != 1)
                throw new InvalidOperationException("Clipboard paste did not skip the hard-linked IOC cell");

            row.SetDefaultColumnValue("FN01", "");
            if (editableEditor.IsVisible || row.GetColumnValue("FN01") != ""
                || ((Border)editableCell).Background is not SolidColorBrush blankBrush || blankBrush.Color != Color.Parse("#E2E8F0")
                || interaction.ActiveCellBoxes.ContainsKey((row, "FN01")))
                throw new InvalidOperationException("Blank default kept an editor, lost its gray background or remained an active input");
        }
        finally { host.Close(); }
        Console.WriteLine("PASS: IOC hard-linked cell stays visible/read-only while adjacent data remains editable; clear/paste skip the locked cell");
    }

    private static void CheckDefaultCellSelectionBackground()
    {
        var vm = new ReportEditViewModel(new ReportItem(), new AuthSession());
        vm.DynamicHeaders.Add(new ColumnHeaderInfo { FldCode = "FN01", HeaderName = "Giá trị", DataType = "Real", ColWidth = 180 });
        vm.DynamicHeaders.Add(new ColumnHeaderInfo { FldCode = "FN02", HeaderName = "Ngưỡng cảnh báo", DataType = "Real", ColWidth = 180 });
        var rows = Enumerable.Range(0, 3).Select(i => new IndicatorItem { IndId = "locked-" + i, IndName = "Chỉ tiêu " + i }).ToArray();
        for (var i = 0; i < rows.Length; i++)
        {
            rows[i].SetColumnValue("FN01", "10");
            rows[i].SetDefaultColumnValue("FN02", i == 0 ? "" : i == 1 ? "0" : "123,4");
            vm.AllIndicators.Add(rows[i]);
            vm.FilteredIndicators.Add(rows[i]);
        }
        var grid = new DataGrid { ItemsSource = vm.FilteredIndicators, AutoGenerateColumns = false };
        for (var i = 0; i < 5; i++) grid.Columns.Add(new DataGridTextColumn { Binding = new Avalonia.Data.Binding("IndName") });
        var scroll = new ScrollViewer { Content = grid };
        var host = new Window { Content = scroll, Width = 1200, Height = 400 };
        using var interaction = new ReportGridInteraction(host, grid, scroll, () => vm, (_, _) => false, (_, _, _) => { });
        new ReportGridColumnBuilder(grid, () => vm, interaction).Build();
        try
        {
            host.Show();
            Dispatcher.UIThread.RunJobs();
            Border Cell(IndicatorItem row, string field) => grid.GetVisualDescendants().OfType<Border>()
                .Single(b => b.DataContext == row && Equals(b.Tag, field));
            Point Position(Border cell) => cell.TranslatePoint(new Point(cell.Bounds.Width / 2, cell.Bounds.Height / 2), host)!.Value;
            void CheckGrayCells()
            {
                foreach (var row in rows)
                {
                    var cell = Cell(row, "FN02");
                    if (cell.Background is not SolidColorBrush brush || brush.Color != Color.Parse("#E2E8F0")
                        || cell.GetVisualDescendants().OfType<TextBox>().Single().IsVisible || row.IsCellEditable("FN02"))
                        throw new InvalidOperationException("Selecting/deselecting a range removed the default cell's gray background or opened its editor");
                }
            }
            CheckGrayCells();
            var start = Position(Cell(rows[0], "FN01"));
            var end = Position(Cell(rows[2], "FN02"));
            host.MouseDown(start, MouseButton.Left);
            host.MouseMove(end, RawInputModifiers.LeftMouseButton);
            host.MouseUp(end, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
            if (!interaction.IsInSelectedCellRange(rows[0], "FN01") || !interaction.IsInSelectedCellRange(rows[2], "FN02"))
                throw new InvalidOperationException("Fixture did not select a rectangle containing both editable and default cells");
            CheckGrayCells();
            foreach (var row in rows)
            {
                if (Cell(row, "FN02").BorderBrush is not SolidColorBrush selectedBrush || selectedBrush.Color != Color.Parse("#2563EB"))
                    throw new InvalidOperationException("Selected default cell lost its selection outline");
            }
            var editable = Cell(rows[0], "FN01").GetVisualDescendants().OfType<TextBox>().Single();
            if (editable.Background is not SolidColorBrush editableBrush || editableBrush.Color != Color.Parse("#DBEAFE"))
                throw new InvalidOperationException("Editable selected cell lost its blue background");

            host.MouseDown(start, MouseButton.Left);
            host.MouseUp(start, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
            CheckGrayCells();
            if (interaction.IsInSelectedCellRange(rows[2], "FN02") || Cell(rows[2], "FN02").BorderThickness != new Thickness(0))
                throw new InvalidOperationException("Deselecting a default cell retained the old selection outline");

            var lockedPosition = Position(Cell(rows[1], "FN02"));
            host.MouseDown(lockedPosition, MouseButton.Left);
            host.MouseUp(lockedPosition, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
            if (!interaction.IsSingleSelectedCell(rows[1], "FN02"))
                throw new InvalidOperationException("Fixture did not single-select a default cell");
            CheckGrayCells();
        }
        finally { host.Close(); }
        Console.WriteLine("PASS: Blank, zero and numeric default cells remain gray during range selection, deselection and single selection; editable selection stays blue");
    }

    private static void CheckPasteIntoSelectedCell()
    {
        var source = new[] { "12.675,473", "485,248", "12.190,225", "3.428,703", "8.761,552", "", "6.508,055", "51,3", "227,217", "46,8", "6.280,838", "51,5", "1.087,149", "31,7", "5.193,689", "59,3" };
        var clipboardText = string.Join("\r\n", source) + "\r\n";
        var vm = new ReportEditViewModel(new ReportItem(), new AuthSession());
        vm.DynamicHeaders.Add(new ColumnHeaderInfo { FldCode = "FN01", HeaderName = "Giá trị", DataType = "Real", DecimalDigits = 3 });
        vm.DynamicHeaders.Add(new ColumnHeaderInfo { FldCode = "FN02", HeaderName = "Ngưỡng", DataType = "Real" });
        var previous = new IndicatorItem { IndId = "previous", IndName = "Dòng đã chọn trước đó" };
        previous.SetColumnValue("FN01", "999");
        vm.AllIndicators.Add(previous);
        for (int i = 0; i < source.Length; i++)
        {
            var row = new IndicatorItem { IndId = "paste-" + i, IndName = "Dòng " + i, IndType = i == 5 ? "2" : "1" };
            row.SetColumnValue("FN02", "88");
            vm.AllIndicators.Add(row);
        }
        foreach (var row in vm.AllIndicators) vm.FilteredIndicators.Add(row);
        var grid = new DataGrid { ItemsSource = vm.FilteredIndicators, AutoGenerateColumns = false, SelectionMode = DataGridSelectionMode.Single };
        for (var i = 0; i < 5; i++) grid.Columns.Add(new DataGridTextColumn { Binding = new Avalonia.Data.Binding("IndName") });
        var scroll = new ScrollViewer { Content = grid };
        var host = new Window { Content = scroll, Width = 1400, Height = 900 };
        var toasts = new List<(string Text, bool Error)>();
        using var interaction = new ReportGridInteraction(host, grid, scroll, () => vm, (_, _) => false,
            (message, error, _) => toasts.Add((message, error)), () => Task.FromResult<string?>(clipboardText));
        new ReportGridColumnBuilder(grid, () => vm, interaction).Build();
        try
        {
            host.Show();
            Dispatcher.UIThread.RunJobs();
            grid.SelectedItem = previous;
            var target = vm.AllIndicators[1];
            var editor = grid.GetVisualDescendants().OfType<TextBox>().Single(t => t.DataContext == target && Equals(t.Tag, "FN01"));
            var position = editor.TranslatePoint(new Point(editor.Bounds.Width / 2, editor.Bounds.Height / 2), host)!.Value;
            host.MouseDown(position, MouseButton.Left);
            host.MouseUp(position, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
            if (editor.IsFocused || !interaction.IsSingleSelectedCell(target, "FN01"))
                throw new InvalidOperationException("Fixture did not select the destination cell in grid selection mode");
            host.KeyPress(Key.V, RawInputModifiers.Control, PhysicalKey.V, null);
            Dispatcher.UIThread.RunJobs();
            for (int i = 0; i < source.Length; i++)
            {
                var row = vm.AllIndicators[i + 1];
                if (row.GetColumnValue("FN01") != source[i])
                    throw new InvalidOperationException($"Ctrl+V missed the blue-selected cell or shifted its rows: row={i}, expected='{source[i]}', actual='{row.GetColumnValue("FN01")}'");
                if (i != 5 && row.GetColumnValue("FN02") != "88")
                    throw new InvalidOperationException("One-column paste overwrote the adjacent column");
            }
            if (previous.GetColumnValue("FN01") != "999" || !toasts.Any(t => !t.Error && t.Text.Contains("15")))
                throw new InvalidOperationException("Paste targeted stale DataGrid selection or did not report the changed cell count");
            if (!vm.Undo() || vm.AllIndicators.Skip(1).Any(r => r.GetColumnValue("FN01") != ""))
                throw new InvalidOperationException("Pasting a vertical Excel range was not a single undo operation");
            if (!vm.Redo() || target.GetColumnValue("FN01") != source[0])
                throw new InvalidOperationException("Redo did not restore the pasted Excel range");

            host.KeyPress(Key.V, RawInputModifiers.Control, PhysicalKey.V, null);
            if (toasts.Last().Text.Contains("thành công") || !toasts.Last().Text.Contains("trùng"))
                throw new InvalidOperationException("Unchanged paste falsely reported data changes");

            clipboardText = "777,125";
            grid.SelectedItem = null;
            var second = vm.AllIndicators[2];
            var secondEditor = grid.GetVisualDescendants().OfType<TextBox>().Single(t => t.DataContext == second && Equals(t.Tag, "FN01"));
            var secondPosition = secondEditor.TranslatePoint(new Point(10, 10), host)!.Value;
            host.MouseDown(secondPosition, MouseButton.Left);
            host.MouseUp(secondPosition, MouseButton.Left);
            host.KeyPress(Key.V, RawInputModifiers.Control, PhysicalKey.V, null);
            if (second.GetColumnValue("FN01") != clipboardText || target.GetColumnValue("FN01") != source[0])
                throw new InvalidOperationException("Cell paste without DataGrid row selection used the first row instead");

            var adjacentEditor = grid.GetVisualDescendants().OfType<TextBox>().Single(t => t.DataContext == second && Equals(t.Tag, "FN02"));
            adjacentEditor.Focus();
            Dispatcher.UIThread.RunJobs();
            host.KeyPress(Key.V, RawInputModifiers.Control, PhysicalKey.V, null);
            grid.Focus();
            if (second.GetColumnValue("FN02") != clipboardText)
                throw new InvalidOperationException("Pasting into an active editor ignored its field");

            var group = vm.AllIndicators[6];
            var groupCell = grid.GetVisualDescendants().OfType<Border>().Single(b => b.DataContext == group && Equals(b.Tag, "FN01"));
            var groupPosition = groupCell.TranslatePoint(new Point(10, 10), host)!.Value;
            host.MouseDown(groupPosition, MouseButton.Left);
            host.MouseUp(groupPosition, MouseButton.Left);
            host.KeyPress(Key.V, RawInputModifiers.Control, PhysicalKey.V, null);
            if (!toasts.Last().Error || toasts.Last().Text.Contains("thành công") || group.GetColumnValue("FN01") != "")
                throw new InvalidOperationException("Read-only paste falsely reported success or modified a group");

            // A reverse drag must paste from the rectangle's upper-left corner.
            clipboardText = "10,25\t20,75\r\n30,5\t40,5\r\n";
            var bottomRight = adjacentEditor.TranslatePoint(new Point(10, 10), host)!.Value;
            host.MouseDown(bottomRight, MouseButton.Left);
            host.MouseMove(position, RawInputModifiers.LeftMouseButton);
            host.MouseUp(position, MouseButton.Left);
            if (!interaction.IsInSelectedCellRange(target, "FN01") || !interaction.IsInSelectedCellRange(second, "FN02"))
                throw new InvalidOperationException("Fixture did not hold the mouse button while selecting the rectangle");
            host.KeyPress(Key.V, RawInputModifiers.Control, PhysicalKey.V, null);
            if (target.GetColumnValue("FN01") != "10,25" || target.GetColumnValue("FN02") != "20,75"
                || second.GetColumnValue("FN01") != "30,5" || second.GetColumnValue("FN02") != "40,5")
                throw new InvalidOperationException("Reverse rectangular selection pasted at the wrong corner");
        }
        finally { host.Close(); }
        Console.WriteLine("PASS: Clicking a cell then Ctrl+V pastes the Excel range at the blue selection, preserves decimals/group alignment and undoes as one batch");
    }

    private static void CheckAddingRowKeepsScroll()
    {
        var vm = new ReportEditViewModel(new ReportItem(), new AuthSession());
        vm.DynamicHeaders.Add(new ColumnHeaderInfo { FldCode = "F1", HeaderName = "C1", DataType = "String", ColWidth = 200 });
        for (var r = 0; r < 94; r++)
        {
            var row = new IndicatorItem { IndId = "r" + r, IndType = "1", IndCode = r + "_x", IndName = "Dự án " + r, AllowAddRow = true };
            row.SetColumnValue("F1", string.Join(" ", Enumerable.Repeat("Thi công đạt khoảng", 1 + r % 7)));
            vm.AllIndicators.Add(row); vm.FilteredIndicators.Add(row);
        }
        vm.IsActionColumnVisible = true;
        vm.RecalculateAllRowHeights();
        var window = new ReportEditWindow { DataContext = vm, Width = 1200, Height = 780 };
        var grid = window.FindControl<DataGrid>("IndicatorsGrid")!;
        var scroll = window.FindControl<ScrollViewer>("GridScrollViewer")!;
        using var interaction = new ReportGridInteraction(window, grid, scroll, () => vm, (_, _) => false, (_, _, _) => { });
        window.Show();
        new ReportGridColumnBuilder(grid, () => vm, interaction).Build();
        void Pump() { for (var k = 0; k < 4; k++) { window.UpdateLayout(); Dispatcher.UIThread.RunJobs(); } }
        Pump();
        grid.ScrollIntoView(vm.FilteredIndicators[60], null);
        Pump();
        List<DataGridRow> Visible() => grid.GetVisualDescendants().OfType<DataGridRow>()
            .Where(r => r.IsVisible && r.TranslatePoint(new Point(0, 0), grid) is { Y: >= 0 } p && p.Y + r.Bounds.Height <= grid.Bounds.Height)
            .OrderBy(r => r.Index).ToList();
        var shown = Visible();
        var parent = (IndicatorItem)shown[shown.Count / 2].DataContext!;
        var anchor = shown[0].DataContext;
        var anchorY = shown[0].TranslatePoint(new Point(0, 0), grid)!.Value.Y;
        var plus = shown[shown.Count / 2].GetVisualDescendants().OfType<Button>().First(b => b.IsVisible);
        plus.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Pump();
        var added = vm.AllIndicators.Single(i => i.IsNewSubIndicator);
        var after = Visible();
        var anchorRow = after.FirstOrDefault(r => r.DataContext == anchor);
        if (anchorRow == null || Math.Abs(anchorRow.TranslatePoint(new Point(0, 0), grid)!.Value.Y - anchorY) > 2
            || after.All(r => r.DataContext != added) || vm.FilteredIndicators.IndexOf(added) != vm.FilteredIndicators.IndexOf(parent) + 1)
            throw new InvalidOperationException($"Adding a sub row moved the scroll position or hid the new row (first visible now {after.FirstOrDefault()?.Index})");
        vm.DeleteSubIndicator(added);
        Pump();
        if (!vm.FilteredIndicators.SequenceEqual(vm.AllIndicators) || Visible().All(r => r.DataContext != anchor))
            throw new InvalidOperationException("Deleting the sub row moved the scroll position");
        window.Close();
        Console.WriteLine("PASS: Adding and deleting a sub row keeps the grid scroll position and shows the new row");
    }

    private static void CheckPastedCellsAreMarked()
    {
        var vm = new ReportEditViewModel(new ReportItem(), new AuthSession());
        vm.DynamicHeaders.Add(new ColumnHeaderInfo { FldCode = "F1", HeaderName = "C1", DataType = "String", ColWidth = 200 });
        vm.DynamicHeaders.Add(new ColumnHeaderInfo { FldCode = "F2", HeaderName = "C2", DataType = "String", ColWidth = 200 });
        var row = new IndicatorItem { IndId = "-1", IsSubInd = true, IndType = "1", IndName = "Cũ" };
        row.SetColumnValue("F2", "giữ nguyên");
        vm.AllIndicators.Add(row); vm.FilteredIndicators.Add(row);
        var window = new ReportEditWindow { DataContext = vm, Width = 1500, Height = 600 };
        var grid = window.FindControl<DataGrid>("IndicatorsGrid")!;
        var scroll = window.FindControl<ScrollViewer>("GridScrollViewer")!;
        using var interaction = new ReportGridInteraction(window, grid, scroll, () => vm, (_, _) => false, (_, _, _) => { });
        window.Show();
        new ReportGridColumnBuilder(grid, () => vm, interaction).Build();
        void Pump() { for (var k = 0; k < 3; k++) { window.UpdateLayout(); Dispatcher.UIThread.RunJobs(); } }
        Pump();
        TextBox Editor(string tag) => grid.GetVisualDescendants().OfType<TextBox>().Single(t => t.DataContext == row && Equals(t.Tag, tag) && t.IsEffectivelyVisible);
        bool Green(string tag) => Editor(tag).BorderBrush is ISolidColorBrush b && b.Color == Color.Parse("#16A34A");
        // Dán từ cột Tên: Tên và F1 đổi, F2 trùng giá trị cũ nên không đánh dấu.
        vm.IsUnitColumnVisible = false;
        vm.IsSttColumnVisible = false;
        if (vm.PasteFromClipboard("Mới\tnội dung\tgiữ nguyên", row, "IndName") != 2)
            throw new InvalidOperationException("Paste fixture did not change exactly two cells");
        Pump();
        if (!Green("IndName") || !Green("F1") || Green("F2"))
            throw new InvalidOperationException($"Pasted cells are not marked like aggregated cells (name {Green("IndName")}, F1 {Green("F1")}, F2 {Green("F2")})");
        Editor("F1").Focus(); Pump();
        grid.Focus(); Pump();
        if (!Green("F1")) throw new InvalidOperationException("Leaving a pasted cell removed its mark");
        if (Environment.GetEnvironmentVariable("VSR_UI_SNAPSHOT_PASTE") is { Length: > 0 } shot) window.CaptureRenderedFrame()?.Save(shot);
        vm.Undo(); Pump();
        if (Green("IndName") || Green("F1")) throw new InvalidOperationException("Undoing a paste kept the changed-cell mark");
        vm.Redo(); Pump();
        if (!Green("IndName") || !Green("F1")) throw new InvalidOperationException("Redoing a paste did not restore the mark");
        window.Close();
        Console.WriteLine("PASS: Cells changed by paste are marked green, keep the mark after editing focus and follow undo/redo");
    }

    private static void CheckNumericCellEditing()
    {
        var vm = new ReportEditViewModel(new ReportItem(), new AuthSession());
        vm.DynamicHeaders.Add(new ColumnHeaderInfo
        {
            FldCode = "FN01", HeaderName = "Number", DataType = "Real", DecimalDigits = 4, ColWidth = 180
        });
        var row = new IndicatorItem { IndId = "104", IndType = "1", IndName = "Numeric fixture" };
        row.SetColumnValue("FN01", "104");
        vm.AllIndicators.Add(row);
        vm.FilteredIndicators.Add(row);
        var grid = new DataGrid { ItemsSource = vm.FilteredIndicators, AutoGenerateColumns = false };
        for (var i = 0; i < 5; i++)
            grid.Columns.Add(new DataGridTextColumn { Binding = new Avalonia.Data.Binding("IndName") });
        var scroll = new ScrollViewer { Content = grid };
        var host = new Window { Content = scroll, Width = 1200, Height = 400 };
        using var interaction = new ReportGridInteraction(host, grid, scroll, () => vm, (_, _) => false, (_, _, _) => { });
        new ReportGridColumnBuilder(grid, () => vm, interaction).Build();
        try
        {
            host.Show();
            Dispatcher.UIThread.RunJobs();
            var editor = grid.GetVisualDescendants().OfType<TextBox>().Single(t => Equals(t.Tag, "FN01"));
            foreach (var (original, edit, committed) in new[]
            {
                ("104", "104", "104,2"),
                ("1.104", "1104", "1.104,2"),
                ("-104", "-104", "-104,2")
            })
            {
                row.SetColumnValue("FN01", original);
                Dispatcher.UIThread.RunJobs();
                var end = editor.TranslatePoint(new Point(editor.Bounds.Width - 9, editor.Bounds.Height / 2), host)!.Value;
                for (var click = 0; click < 2; click++)
                {
                    host.MouseDown(end, MouseButton.Left);
                    host.MouseUp(end, MouseButton.Left);
                    // The second click must place the caret before the next input,
                    // even when background dispatcher callbacks have not run yet.
                    if (click == 0) Dispatcher.UIThread.RunJobs();
                }
                if (!editor.IsFocused || editor.CaretIndex != edit.Length || editor.SelectionStart != editor.SelectionEnd)
                    throw new InvalidOperationException($"Double-click at end of {original} misplaced caret: focused={editor.IsFocused}, caret={editor.CaretIndex}, selection={editor.SelectionStart}:{editor.SelectionEnd}");
                host.KeyTextInput(",");
                if (editor.Text != edit + "," || editor.CaretIndex != edit.Length + 1)
                    throw new InvalidOperationException($"Appending decimal separator changed text/caret: '{editor.Text}', caret={editor.CaretIndex}");
                Dispatcher.UIThread.RunJobs();
                host.KeyTextInput("2");
                Dispatcher.UIThread.RunJobs();
                if (editor.Text != edit + ",2" || editor.CaretIndex != edit.Length + 2)
                    throw new InvalidOperationException($"Appending decimal digit failed: '{editor.Text}', caret={editor.CaretIndex}");
                grid.Focus();
                if (row.GetColumnValue("FN01") != committed)
                    throw new InvalidOperationException($"Decimal edit was not committed as {committed}");
                if (!vm.Undo(out _, out _) || row.GetColumnValue("FN01") != original)
                    throw new InvalidOperationException("Undo did not restore the original numeric cell");
                if (!vm.Redo(out _, out _) || row.GetColumnValue("FN01") != committed)
                    throw new InvalidOperationException("Redo did not restore the decimal edit");
            }

            row.SetColumnValue("FN01", "104");
            editor.Focus();
            Dispatcher.UIThread.RunJobs();
            host.KeyPress(Key.F2, RawInputModifiers.None, PhysicalKey.F2, null);
            host.KeyTextInput(",");
            host.KeyTextInput("2345");
            host.KeyTextInput("6");
            host.KeyTextInput(",");
            host.KeyTextInput("a");
            if (editor.Text != "104,2345")
                throw new InvalidOperationException("Keyboard editing or numeric precision/character validation regressed");
            grid.Focus();
            if (row.GetColumnValue("FN01") != "104,2345")
                throw new InvalidOperationException("Keyboard decimal edit was not committed");
        }
        finally { host.Close(); }
        Console.WriteLine("PASS: Double-click places the numeric caret before typing; decimal edits preserve grouping, signs, undo/redo and precision limits");
    }

    private static void CheckFixedColumnCursors(DataGrid grid)
    {
        var row = new IndicatorItem
        {
            IndId = "-1", IsSubInd = true, IndType = "1", IndCode = "NEW",
            IndName = "Chỉ tiêu mới", IndUnit = "Tấn"
        };
        var panel = new StackPanel();
        var selectionTarget = new Button { Content = "Leave editor", Focusable = true };
        panel.Children.Add(selectionTarget);
        var editors = new List<TextBox>();
        foreach (var index in new[] { 1, 2, 3, 4 })
        {
            var cell = ((DataGridTemplateColumn)grid.Columns[index]).CellTemplate!.Build(row)!;
            cell.DataContext = row;
            panel.Children.Add(cell);
            editors.Add(cell.GetVisualDescendants().OfType<TextBox>().Single());
        }
        var host = new Window { Content = panel, Width = 700, Height = 500 };
        try
        {
            host.Show();
            Dispatcher.UIThread.RunJobs();
            selectionTarget.Focus();
            foreach (var editor in editors)
            {
                var field = editor.Tag?.ToString() ?? "unknown";
                CheckCursor(editor, ReportGridCursors.ExcelCellCursor.Value, field + " before editing");
                var position = editor.TranslatePoint(new Point(10, 10), host)!.Value;
                host.MouseMove(position);
                CheckCursor(editor, ReportGridCursors.ExcelCellCursor.Value, field + " on hover");
                editor.Focus();
                CheckCursor(editor, ReportGridCursors.CellTextCursor.Value, field + " while editing");
                selectionTarget.Focus();
                CheckCursor(editor, ReportGridCursors.ExcelCellCursor.Value, field + " after editing");
                editor.DataContext = new IndicatorItem { IsSubInd = true, IndType = "1", IndName = "Reused row" };
                CheckCursor(editor, ReportGridCursors.ExcelCellCursor.Value, field + " after reuse");
            }
        }
        finally { host.Close(); }
        Console.WriteLine("PASS: All four fixed columns show cross on hover, I-beam during editing and cross after blur/reuse");
    }

    private static void CheckCursor(TextBox editor, Cursor expected, string context)
    {
        var children = editor.GetVisualDescendants().OfType<InputElement>().ToArray();
        if (children.Length == 0) throw new InvalidOperationException("TextBox theme was not applied: " + context);
        if (!Equals(editor.Cursor, expected) || children.Any(child => !Equals(child.Cursor, expected)))
            throw new InvalidOperationException("Wrong cursor on editor or theme child: " + context + "; focused=" + editor.IsFocused
                + "; editor=" + Equals(editor.Cursor, expected) + "; children="
                + string.Join(",", children.Where(child => !Equals(child.Cursor, expected)).Select(child => child.GetType().Name)));
    }
}

public sealed class TestApplication : Application
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<TestApplication>()
        .UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });

    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        Styles.Add(new StyleInclude(new Uri("avares://VSR.RegressionTests/"))
        {
            Source = new Uri("avares://Avalonia.Controls.DataGrid/Themes/Fluent.xaml")
        });
    }
}
