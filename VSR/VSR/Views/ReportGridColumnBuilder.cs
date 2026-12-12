using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using VSR.Helpers;
using VSR.Services;
using VSR.Models;
using VSR.ViewModels;

namespace VSR.Views;

internal sealed class ReportGridColumnBuilder
{
    private readonly DataGrid IndicatorsGrid;
    private readonly Func<ReportEditViewModel?> _viewModel;
    private readonly ReportGridInteraction _interaction;
    private ReportEditViewModel? ViewModel => _viewModel();

    private const double GroupBandRowHeight = 30;
    private Canvas? _groupBand;
    private string _groupBandSignature = string.Empty;
    private double[] _bandWidths = Array.Empty<double>();
    private int _groupBandDepth;

    /// <summary>Header cột lá; khi có nhóm cha, nội dung nằm ở nửa dưới, nửa trên dành cho dải nhóm gộp ô.</summary>
    private static Control BuildColumnHeader(ColumnHeaderInfo col, string colName, int groupDepth)
    {
        var leaf = new TextBlock
        {
            Text = colName,
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            FontWeight = FontWeight.SemiBold,
            FontSize = 12
        };
        if (groupDepth == 0) return leaf;
        return new Border { Margin = new Thickness(0, groupDepth * GroupBandRowHeight, 0, 0), Child = leaf };
    }

    /// <summary>Gắn dải nhóm (ô gộp nhiều cột) lên phần trên của header và cập nhật khi cột đổi kích thước.</summary>
    private void EnsureGroupBand()
    {
        if (_groupBand != null) return;
        // Canvas được khai báo sẵn trong XAML cạnh DataGrid, bên trong khung zoom. Không di chuyển DataGrid
        // lúc chạy: LayoutTransformControl gắn transform vào phần tử con, đổi con sẽ làm lưới bị co hai lần.
        _groupBand = (IndicatorsGrid.Parent as Panel)?.Children.OfType<Canvas>().FirstOrDefault();
        if (_groupBand == null) return;
        IndicatorsGrid.LayoutUpdated += (_, _) => RefreshGroupBand();
    }

    private void RefreshGroupBand()
    {
        var band = _groupBand;
        var headers = ViewModel?.DynamicHeaders;
        if (band == null || headers == null) return;
        var depth = _groupBandDepth;
        const int fixedColumns = 5;
        // Chạy ở mỗi lần bố trí (kể cả khi cuộn): chỉ so độ rộng cột, không cấp phát chuỗi hay dựng lại ô.
        var columnCount = IndicatorsGrid.Columns.Count;
        if (_bandWidths.Length != columnCount) { _bandWidths = new double[columnCount]; _groupBandSignature = string.Empty; }
        var changed = _groupBandSignature.Length == 0;
        for (var i = 0; i < columnCount; i++)
        {
            var w = IndicatorsGrid.Columns[i].IsVisible ? Math.Round(IndicatorsGrid.Columns[i].ActualWidth) : 0;
            if (w != _bandWidths[i]) { _bandWidths[i] = w; changed = true; }
        }
        if (!changed) return;
        _groupBandSignature = "built";
        if (depth == 0) { band.Children.Clear(); return; }

        var lefts = new List<double>(columnCount);
        var widths = new List<double>(columnCount);
        double x = 0;
        for (var i = 0; i < columnCount; i++)
        {
            lefts.Add(x); widths.Add(_bandWidths[i]); x += _bandWidths[i];
        }

        band.Children.Clear();
        band.Height = depth * GroupBandRowHeight;
        band.Width = x;
        var line = CellBrushes.Get("#CBD5E1");
        // Nền đặc cùng màu header để che các đường kẻ dọc của header lá chạy xuyên qua dải nhóm.
        var headerBrush = IndicatorsGrid.GetVisualDescendants().OfType<DataGridColumnHeader>()
            .Select(h => h.Background).FirstOrDefault(b => b is ISolidColorBrush sb && sb.Color.A == 255)
            ?? IndicatorsGrid.Background ?? Brushes.White;
        for (var level = 0; level < depth; level++)
        {
            var i = 0;
            while (i < headers.Count)
            {
                var path = headers[i].GroupPath;
                if (path.Count <= level) { i++; continue; }
                var j = i;
                while (j + 1 < headers.Count && headers[j + 1].GroupPath.Count > level
                       && headers[j + 1].GroupPath.Take(level + 1).SequenceEqual(path.Take(level + 1)))
                    j++;
                var colFrom = fixedColumns + i;
                var colTo = fixedColumns + j;
                if (colTo < lefts.Count)
                {
                    var left = lefts[colFrom];
                    var width = lefts[colTo] + widths[colTo] - left;
                    if (width > 0)
                    {
                        var cell = new Border
                        {
                            Width = width,
                            Height = GroupBandRowHeight,
                            Background = headerBrush,
                            BorderBrush = line,
                            BorderThickness = new Thickness(0, 0, 1, 1),
                            Child = new TextBlock
                            {
                                Text = path[level],
                                FontWeight = FontWeight.SemiBold,
                                FontSize = 12,
                                TextAlignment = TextAlignment.Center,
                                HorizontalAlignment = HorizontalAlignment.Center,
                                VerticalAlignment = VerticalAlignment.Center,
                                TextTrimming = TextTrimming.CharacterEllipsis
                            }
                        };
                        Canvas.SetLeft(cell, left);
                        Canvas.SetTop(cell, level * GroupBandRowHeight);
                        band.Children.Add(cell);
                    }
                }
                i = j + 1;
            }
        }
    }


    public ReportGridColumnBuilder(DataGrid grid, Func<ReportEditViewModel?> viewModel, ReportGridInteraction interaction)
    {
        IndicatorsGrid = grid;
        _viewModel = viewModel;
        _interaction = interaction;
    }

    public void Build()
    {
        if (ViewModel == null) return;
        _interaction.ActiveCellBoxes.Clear();

        // Cập nhật ẩn/hiện và độ rộng các cột cơ bản theo cấu hình API
        // Cột 0: Thao tác | Cột 1: STT | Cột 2: Mã chỉ tiêu | Cột 3: Tên chỉ tiêu | Cột 4: Đơn vị tính
        if (IndicatorsGrid.Columns.Count > 0 && IndicatorsGrid.Columns[0] is DataGridColumn colAction)
        {
            colAction.IsVisible = ViewModel.IsActionColumnVisible;
            colAction.Width = new DataGridLength(76);
        }
        if (IndicatorsGrid.Columns.Count > 1 && IndicatorsGrid.Columns[1] is DataGridColumn colStt)
        {
            colStt.IsVisible = ViewModel.IsSttColumnVisible;
            colStt.Width = new DataGridLength(ViewModel.SttColumnWidth > 30 ? ViewModel.SttColumnWidth : 65);
        }
        if (IndicatorsGrid.Columns.Count > 2 && IndicatorsGrid.Columns[2] is DataGridColumn colCode)
        {
            colCode.IsVisible = ViewModel.IsCodeColumnVisible;
            colCode.Width = new DataGridLength(ViewModel.CodeColumnWidth > 30 ? ViewModel.CodeColumnWidth : 180);
        }
        if (IndicatorsGrid.Columns.Count > 3 && IndicatorsGrid.Columns[3] is DataGridColumn colIndName)
        {
            // Độ rộng cột fix theo đúng kích thước lấy ra từ API, không tự co giãn
            colIndName.Width = new DataGridLength(ViewModel.NameColumnWidth > 50 ? ViewModel.NameColumnWidth : 400);
        }
        if (IndicatorsGrid.Columns.Count > 4 && IndicatorsGrid.Columns[4] is DataGridColumn colUnit)
        {
            colUnit.IsVisible = ViewModel.IsUnitColumnVisible;
            colUnit.Width = new DataGridLength(ViewModel.UnitColumnWidth > 30 ? ViewModel.UnitColumnWidth : 110);
        }

        // Giữ lại 5 cột cơ bản cố định (Thao tác, STT, Mã chỉ tiêu, Tên chỉ tiêu, Đơn vị tính)
        while (IndicatorsGrid.Columns.Count > 5)
        {
            IndicatorsGrid.Columns.RemoveAt(IndicatorsGrid.Columns.Count - 1);
        }

        foreach (var col in ViewModel.DynamicHeaders)
        {
            var colKey = col.FldCode;
            var colName = col.HeaderName;

            var headerText = BuildColumnHeader(col, colName, ViewModel.DynamicHeaders.Max(h => h.GroupPath.Count));

            var column = new DataGridTemplateColumn
            {
                Header = headerText,
                Width = new DataGridLength(col.ColWidth > 60 ? col.ColWidth : (col.IsStringColumn ? 220 : 160)),
                MinWidth = 100,
                CanUserResize = true,
                CanUserSort = false,
                CellTemplate = new FuncDataTemplate<IndicatorItem>((_, namescope) =>
                {
                    var cellBorder = new Border
                    {
                        Tag = colKey,
                        CornerRadius = new CornerRadius(4),
                        Padding = new Thickness(2),
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        VerticalAlignment = VerticalAlignment.Stretch
                    };

                    var container = new Grid
                    {
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        VerticalAlignment = VerticalAlignment.Stretch
                    };
                    cellBorder.Child = container;

                    var dashText = new TextBlock
                    {
                        Text = "-",
                        Foreground = CellBrushes.Get("#64748B"),
                        HorizontalAlignment = HorizontalAlignment.Left,
                        VerticalAlignment = VerticalAlignment.Center,
                        TextWrapping = TextWrapping.Wrap,
                        FontWeight = FontWeight.Normal,
                        IsVisible = false
                    };

                    var tb = new TextBox
                    {
                        HorizontalContentAlignment = HorizontalAlignment.Left,
                        VerticalContentAlignment = VerticalAlignment.Center,
                        FontWeight = FontWeight.SemiBold,
                        Foreground = CellBrushes.Get("#1E40AF"),
                        Background = CellBrushes.Get("#FFFFFF"),
                        BorderBrush = CellBrushes.Get("#CBD5E1"),
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(4),
                        Padding = col.IsStringColumn ? new Thickness(6, 4, 6, 18) : new Thickness(6, 4),
                        MinHeight = 30,
                        VerticalAlignment = VerticalAlignment.Stretch,
                        TextWrapping = TextWrapping.Wrap,
                        AcceptsReturn = false,
                        Focusable = true,
                        IsHitTestVisible = true,
                        IsVisible = false,
                        Tag = colKey
                    };
                    tb.Classes.Add("cell-box");
                    ScrollViewer.SetVerticalScrollBarVisibility(tb, ScrollBarVisibility.Disabled);
                    ScrollViewer.SetHorizontalScrollBarVisibility(tb, ScrollBarVisibility.Disabled);

                    ReportCellCursorBehavior.SetEnabled(tb, true);

                    var characterCounter = new TextBlock
                    {
                        HorizontalAlignment = HorizontalAlignment.Right,
                        VerticalAlignment = VerticalAlignment.Bottom,
                        Margin = new Thickness(0, 0, 5, 3),
                        FontSize = 10,
                        FontWeight = FontWeight.SemiBold,
                        Background = CellBrushes.Get("#FFFFFF"),
                        Foreground = CellBrushes.Get("#64748B"),
                        IsHitTestVisible = false,
                        IsVisible = false
                    };

                    void UpdateCharacterCounter()
                    {
                        if (!col.IsStringColumn || !tb.IsVisible)
                        {
                            characterCounter.IsVisible = false;
                            return;
                        }

                        var valueLength = (tb.Text ?? string.Empty).Length;
                        var isOverLimit = valueLength > col.MaxLength;
                        characterCounter.Text = $"{valueLength}/{col.MaxLength}";
                        characterCounter.Foreground = CellBrushes.Get(isOverLimit ? "#DC2626" : "#64748B");
                        tb.Foreground = CellBrushes.Get(isOverLimit ? "#DC2626" : "#1E40AF");
                        characterCounter.IsVisible = true;
                    }

                    container.Children.Add(dashText);
                    container.Children.Add(tb);
                    container.Children.Add(characterCounter);

                    bool isUpdatingFromDataContext = false;
                    IndicatorItem? currentItem = null;
                    string initialValueOnFocus = string.Empty;
                    bool isCellInEditMode = false;

                    void RegisterActiveBox(IndicatorItem? item)
                    {
                        if (item != null && item.IsCellEditable(colKey))
                        {
                            _interaction.ActiveCellBoxes[(item, colKey)] = tb;
                        }
                    }

                    void UnregisterActiveBox(IndicatorItem? item)
                    {
                        if (item != null)
                        {
                            _interaction.ActiveCellBoxes.Remove((item, colKey));
                        }
                    }

                    void OnItemPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
                    {
                        if (e.PropertyName == $"Col_{colKey}" || e.PropertyName == $"ReadOnly_{colKey}" || e.PropertyName == $"Conflict_{colKey}" || e.PropertyName == $"Ext_{colKey}" || e.PropertyName == nameof(IndicatorItem.Value) || string.IsNullOrEmpty(e.PropertyName))
                        {
                            UpdateCell(currentItem);
                        }
                    }

                    void UpdateCell(IndicatorItem? item)
                    {
                        if (item == null)
                        {
                            dashText.IsVisible = false;
                            tb.IsVisible = false;
                            characterCounter.IsVisible = false;
                            if (!tb.IsFocused) initialValueOnFocus = string.Empty;
                            return;
                        }

                        var val = item.GetColumnValue(colKey) ?? string.Empty;
                        bool isNum = VietnameseNumberHelper.IsNumericValue(val);
                        var hasConflict = item.HasConflict(colKey);

                        if (!item.IsCellEditable(colKey))
                        {
                            UnregisterActiveBox(item);
                            dashText.IsVisible = true;
                            tb.IsVisible = false;
                            characterCounter.IsVisible = false;

                            bool isRangeSelected = _interaction.IsInSelectedCellRange(item, colKey) || _interaction.IsSingleSelectedCell(item, colKey);
                            if (isRangeSelected && !hasConflict)
                            {
                                cellBorder.Background = CellBrushes.Get(item.IsCellReadOnly(colKey) ? "#E2E8F0" : "#DBEAFE");
                                cellBorder.BorderBrush = CellBrushes.Get("#2563EB");
                                cellBorder.BorderThickness = new Thickness(1.5);
                            }
                            else
                            {
                                cellBorder.Background = item.IsCellReadOnly(colKey)
                                    ? CellBrushes.Get("#E2E8F0") : Brushes.Transparent;
                                cellBorder.BorderBrush = Brushes.Transparent;
                                cellBorder.BorderThickness = new Thickness(0);
                            }
                            ToolTip.SetTip(cellBorder, item.IsCellReadOnly(colKey)
                                ? "Giá trị mặc định theo thiết kế báo cáo, không được thay đổi." : null);

                            if (item.IsHeader)
                            {
                                dashText.Text = "-";
                                dashText.FontWeight = FontWeight.Normal;
                                dashText.Foreground = CellBrushes.Get("#64748B");
                                dashText.HorizontalAlignment = HorizontalAlignment.Center;
                                dashText.Margin = new Thickness(0);
                            }
                            else if (!string.IsNullOrWhiteSpace(val) && val != "-")
                            {
                                dashText.Text = val;
                                dashText.FontWeight = item.IsCellReadOnly(colKey) ? FontWeight.Normal : FontWeight.SemiBold;
                                dashText.Foreground = CellBrushes.Get(item.IsCellReadOnly(colKey) ? "#334155" : "#1E40AF");
                                dashText.HorizontalAlignment = isNum ? HorizontalAlignment.Right : HorizontalAlignment.Left;
                                dashText.Margin = isNum ? new Thickness(0, 0, 8, 0) : new Thickness(8, 0, 0, 0);
                            }
                            else
                            {
                                dashText.Text = "";
                                dashText.IsVisible = false;
                            }
                            if (!tb.IsFocused) initialValueOnFocus = string.Empty;
                        }
                        else
                        {
                            ToolTip.SetTip(cellBorder, null);
                            cellBorder.Background = Brushes.Transparent;
                            cellBorder.BorderBrush = Brushes.Transparent;
                            cellBorder.BorderThickness = new Thickness(0);

                            dashText.IsVisible = false;
                            tb.IsVisible = true;
                            tb.HorizontalContentAlignment = isNum ? HorizontalAlignment.Right : HorizontalAlignment.Left;
                            // Mẫu ô gọn (TextBox.cell-box) căn chữ theo TextAlignment của TextPresenter.
                            tb.TextAlignment = isNum ? TextAlignment.Right : TextAlignment.Left;
                            bool isRangeSelected = _interaction.IsInSelectedCellRange(item, colKey) || _interaction.IsSingleSelectedCell(item, colKey);
                            bool isExtUpdated = item.IsExternallyUpdated(colKey);
                            if (isRangeSelected && !hasConflict)
                            {
                                tb.BorderBrush = CellBrushes.Get("#2563EB");
                                tb.Background = CellBrushes.Get("#DBEAFE");
                                tb.BorderThickness = new Thickness(1.5);
                            }
                            else
                            {
                                tb.BorderBrush = CellBrushes.Get(hasConflict ? "#DC2626" : (isExtUpdated ? "#16A34A" : "#CBD5E1"));
                                tb.Background = CellBrushes.Get(hasConflict ? "#FEF2F2" : (isExtUpdated ? "#F0FDF4" : "#FFFFFF"));
                                tb.BorderThickness = new Thickness(isExtUpdated ? 1.5 : 1);
                            }
                            ToolTip.SetTip(tb, hasConflict
                                ? "Xung đột với dữ liệu của người khác. Nhấn đúp vào để chọn giá trị cần giữ."
                                : (isExtUpdated ? "Số liệu mới được cập nhật từ tổng hợp / máy chủ / dán" : null));

                            if (!tb.IsFocused)
                            {
                                isUpdatingFromDataContext = true;
                                tb.Text = val;
                                isUpdatingFromDataContext = false;
                                initialValueOnFocus = val;
                            }
                            else if (tb.Text != val)
                            {
                                // Cập nhật từ Undo/Redo khi ô đang focus
                                isUpdatingFromDataContext = true;
                                tb.Text = val;
                                isUpdatingFromDataContext = false;
                                initialValueOnFocus = val;
                                tb.SelectAll();
                            }
                            RegisterActiveBox(item);
                            UpdateCharacterCounter();
                        }
                    }

                    cellBorder.DataContextChanged += (s, e) =>
                    {
                        if (currentItem != null)
                        {
                            currentItem.PropertyChanged -= OnItemPropertyChanged;
                            UnregisterActiveBox(currentItem);
                        }
                        currentItem = cellBorder.DataContext as IndicatorItem;
                        if (currentItem != null)
                        {
                            currentItem.PropertyChanged += OnItemPropertyChanged;
                        }
                        UpdateCell(currentItem);
                    };

                    tb.GotFocus += (s, e) =>
                    {
                        _interaction.ActiveField = colKey;
                        // Viền xanh đậm rõ nét khi đang chọn ô, giữ nguyên độ dày 1px để không làm dịch chuyển chữ
                        tb.BorderBrush = CellBrushes.Get("#2563EB");
                        tb.BorderThickness = new Thickness(1);
                        isCellInEditMode = _interaction.FocusedByMouse;

                        if (container.DataContext is IndicatorItem item)
                        {
                            if (item.HasConflict(colKey))
                            {
                                tb.BorderBrush = CellBrushes.Get("#DC2626");
                                return;
                            }
                            initialValueOnFocus = item.GetColumnValue(colKey) ?? string.Empty;
                            RegisterActiveBox(item);

                            // Khi người dùng nhấn chuột vào để nhập: Dấu "." phân cách phần nghìn tự động biến mất (Tương tự Excel)
                            if (col.IsNumericColumn && !string.IsNullOrEmpty(initialValueOnFocus))
                            {
                                int maxDec = col.DecimalDigits >= 0 ? col.DecimalDigits : 4;
                                var unformatted = VietnameseNumberHelper.ToEditNumberString(initialValueOnFocus, maxDec);
                                if (tb.Text != unformatted)
                                {
                                    isUpdatingFromDataContext = true;
                                    tb.Text = unformatted;
                                    isUpdatingFromDataContext = false;
                                }
                            }
                        }
                        // SelectAll chỉ khi focus từ bàn phím (Tab/Arrow) như Excel;
                        // Khi focus từ double-click chuột, ReportGridInteraction đặt caret tại vị trí click.
                        if (!_interaction.FocusedByMouse)
                        {
                            Dispatcher.UIThread.Post(() => tb.SelectAll());
                        }
                        _interaction.FocusedByMouse = false;
                    };

                    void CommitValue()
                    {
                        if (container.DataContext is IndicatorItem item && item.IsCellEditable(colKey))
                        {
                            var oldVal = initialValueOnFocus;
                            var rawInput = tb.Text ?? "";
                            var formatted = col.IsStringColumn ? rawInput
                                : string.IsNullOrWhiteSpace(rawInput) ? "" : VietnameseNumberHelper.FormatVietnameseNumber(rawInput);
                            item.SetColumnValue(colKey, formatted);
                            isUpdatingFromDataContext = true;
                            tb.Text = formatted;
                            isUpdatingFromDataContext = false;

                            if (oldVal != formatted)
                            {
                                ViewModel?.RecordSingleEdit(item, colKey, oldVal, formatted);
                                initialValueOnFocus = formatted;
                                ViewModel?.RecalculateRowHeight(item);
                            }

                            ViewModel?.RecalculateFormulas();
                        }
                    }

                    tb.LostFocus += (s, e) =>
                    {
                        // Khôi phục viền mặc định hoặc viền vùng chọn khi rời ô
                        if (container.DataContext is IndicatorItem itm && (_interaction.IsInSelectedCellRange(itm, colKey) || _interaction.IsSingleSelectedCell(itm, colKey)))
                        {
                            tb.BorderBrush = CellBrushes.Get("#2563EB");
                            tb.Background = CellBrushes.Get("#DBEAFE");
                            tb.BorderThickness = new Thickness(1.5);
                        }
                        else
                        {
                            // Giữ viền xanh lá của ô mới thay đổi (dán / tổng hợp) sau khi rời ô.
                            bool marked = container.DataContext is IndicatorItem markedItem && markedItem.IsExternallyUpdated(colKey);
                            tb.BorderBrush = CellBrushes.Get(marked ? "#16A34A" : "#CBD5E1");
                            tb.Background = CellBrushes.Get(marked ? "#F0FDF4" : "#FFFFFF");
                            tb.BorderThickness = new Thickness(marked ? 1.5 : 1);
                        }
                        isCellInEditMode = false;

                        CommitValue();
                        if (container.DataContext is IndicatorItem conflicted && conflicted.HasConflict(colKey))
                            UpdateCell(conflicted);
                    };

                    tb.PropertyChanged += (s, e) =>
                    {
                        if (e.Property.Name == nameof(TextBox.Text))
                        {
                            UpdateCharacterCounter();
                            if (isUpdatingFromDataContext) return;

                            isCellInEditMode = true;
                            if (!col.IsStringColumn)
                            {
                                var raw = tb.Text ?? "";
                                string sanitized;
                                if (col.IsIntegerColumn)
                                {
                                    sanitized = VietnameseNumberHelper.SanitizeIntegerString(raw, maxDigits: 15);
                                }
                                else
                                {
                                    int maxDec = col.DecimalDigits >= 0 ? col.DecimalDigits : 4;
                                    sanitized = VietnameseNumberHelper.SanitizeRealString(raw, maxIntegerDigits: 15, maxDecimalDigits: maxDec);
                                }

                                if (sanitized != raw)
                                {
                                    isUpdatingFromDataContext = true;
                                    int oldCaret = tb.CaretIndex;
                                    tb.Text = sanitized;
                                    tb.CaretIndex = Math.Min(oldCaret, sanitized.Length);
                                    isUpdatingFromDataContext = false;
                                }
                            }
                        }
                    };

                    // Chặn triệt để ký tự chữ và ký tự không hợp lệ ở mức Tunneling event trước khi TextBox xử lý
                    tb.AddHandler(InputElement.TextInputEvent, (s, e) =>
                    {
                        isCellInEditMode = true;
                        if (col.IsStringColumn || string.IsNullOrEmpty(e.Text)) return;

                        var currentText = tb.Text ?? "";
                        int selStart = tb.SelectionStart;
                        int selEnd = tb.SelectionEnd;
                        int selMin = Math.Min(selStart, selEnd);
                        int selLen = Math.Abs(selEnd - selStart);

                        string newText;
                        if (selLen > 0 && selMin <= currentText.Length)
                        {
                            newText = currentText.Remove(selMin, Math.Min(selLen, currentText.Length - selMin)).Insert(selMin, e.Text);
                        }
                        else
                        {
                            int caret = Math.Clamp(tb.CaretIndex, 0, currentText.Length);
                            newText = currentText.Insert(caret, e.Text);
                        }

                        if (col.IsIntegerColumn)
                        {
                            // Số nguyên: Chỉ cho nhập số (Tối đa 15 ký tự)
                            if (!VietnameseNumberHelper.IsValidIntegerInput(newText, maxDigits: 15))
                            {
                                e.Handled = true;
                            }
                        }
                        else // Số thực
                        {
                            // Số thực: Chỉ cho nhập số và dấu "," (Tối đa 15 ký tự phần nguyên, phần thập phân tối đa = Cấu hình số thập phân)
                            int maxDec = col.DecimalDigits >= 0 ? col.DecimalDigits : 4;
                            if (!VietnameseNumberHelper.IsValidRealInput(newText, maxIntegerDigits: 15, maxDecimalDigits: maxDec))
                            {
                                e.Handled = true;
                            }
                        }
                    }, RoutingStrategies.Tunnel);

                    tb.AddHandler(InputElement.PointerPressedEvent, (s, e) =>
                    {
                        if (e.ClickCount >= 2)
                        {
                            if (container.DataContext is IndicatorItem conflictItem && conflictItem.HasConflict(colKey))
                            {
                                ShowConflictChoice(tb, conflictItem, colKey);
                                e.Handled = true;
                                return;
                            }
                            // Every double-click enters editing, including an already focused cell.
                            isCellInEditMode = true;
                        }
                    }, RoutingStrategies.Tunnel);

                    tb.AddHandler(InputElement.KeyDownEvent, (s, e) =>
                    {
                        if (col.IsNumericColumn && e.Key == Key.Space)
                        {
                            e.Handled = true;
                            return;
                        }

                        if (e.Key == Key.Enter)
                        {
                            e.Handled = true;
                            CommitValue();
                            isCellInEditMode = false;
                            if (container.DataContext is IndicatorItem item)
                            {
                                var delta = (e.KeyModifiers & KeyModifiers.Shift) != 0 ? -1 : 1;
                                _interaction.NavigateCell(item, colKey, delta, 0);
                            }
                        }
                        else if (e.Key == Key.Tab)
                        {
                            e.Handled = true;
                            CommitValue();
                            isCellInEditMode = false;
                            if (container.DataContext is IndicatorItem item)
                            {
                                var delta = (e.KeyModifiers & KeyModifiers.Shift) != 0 ? -1 : 1;
                                _interaction.NavigateCell(item, colKey, 0, delta);
                            }
                        }
                        else if (e.Key == Key.Up)
                        {
                            e.Handled = true;
                            CommitValue();
                            isCellInEditMode = false;
                            if (container.DataContext is IndicatorItem item)
                            {
                                _interaction.NavigateCell(item, colKey, -1, 0);
                            }
                        }
                        else if (e.Key == Key.Down)
                        {
                            e.Handled = true;
                            CommitValue();
                            isCellInEditMode = false;
                            if (container.DataContext is IndicatorItem item)
                            {
                                _interaction.NavigateCell(item, colKey, 1, 0);
                            }
                        }
                        else if (e.Key == Key.Left)
                        {
                            // Nếu đang có vùng chọn text (như khi vừa focus từ bàn phím), cho phép Left/Right bỏ chọn và di chuyển con trỏ tự nhiên
                            if (tb.SelectionStart != tb.SelectionEnd)
                            {
                                int start = Math.Min(tb.SelectionStart, tb.SelectionEnd);
                                tb.SelectionStart = start;
                                tb.SelectionEnd = start;
                                tb.CaretIndex = start;
                                isCellInEditMode = true;
                                e.Handled = true;
                            }
                            else if (tb.CaretIndex == 0 && !isCellInEditMode)
                            {
                                e.Handled = true;
                                CommitValue();
                                isCellInEditMode = false;
                                if (container.DataContext is IndicatorItem item)
                                {
                                    _interaction.NavigateCell(item, colKey, 0, -1);
                                }
                            }
                            else
                            {
                                // Ở giữa chuỗi: cho TextBox tự di chuyển con trỏ nháy
                                isCellInEditMode = true;
                            }
                        }
                        else if (e.Key == Key.Right)
                        {
                            // Nếu đang có vùng chọn text, cho phép Left/Right bỏ chọn và di chuyển con trỏ tự nhiên
                            if (tb.SelectionStart != tb.SelectionEnd)
                            {
                                int end = Math.Max(tb.SelectionStart, tb.SelectionEnd);
                                tb.SelectionStart = end;
                                tb.SelectionEnd = end;
                                tb.CaretIndex = end;
                                isCellInEditMode = true;
                                e.Handled = true;
                            }
                            else if (tb.CaretIndex == (tb.Text?.Length ?? 0) && !isCellInEditMode)
                            {
                                e.Handled = true;
                                CommitValue();
                                isCellInEditMode = false;
                                if (container.DataContext is IndicatorItem item)
                                {
                                    _interaction.NavigateCell(item, colKey, 0, 1);
                                }
                            }
                            else
                            {
                                // Ở giữa chuỗi: cho TextBox tự di chuyển con trỏ nháy
                                isCellInEditMode = true;
                            }
                        }
                        else if (e.Key == Key.Escape)
                        {
                            e.Handled = true;
                            isUpdatingFromDataContext = true;
                            tb.Text = initialValueOnFocus;
                            if (container.DataContext is IndicatorItem item)
                            {
                                item.SetColumnValue(colKey, initialValueOnFocus);
                            }
                            isUpdatingFromDataContext = false;
                            ViewModel?.RecalculateFormulas();
                            isCellInEditMode = false;
                            tb.SelectAll();
                        }
                        else if (e.Key == Key.F2)
                        {
                            e.Handled = true;
                            isCellInEditMode = true;
                            tb.SelectionStart = tb.Text?.Length ?? 0;
                            tb.SelectionEnd = tb.Text?.Length ?? 0;
                            tb.CaretIndex = tb.Text?.Length ?? 0;
                        }
                        else if (e.Key == Key.Delete || (e.Key == Key.Back && !isCellInEditMode && (tb.SelectionEnd - tb.SelectionStart >= (tb.Text?.Length ?? 0))))
                        {
                            e.Handled = true;
                            if (container.DataContext is IndicatorItem item && item.IsCellEditable(colKey))
                            {
                                var oldVal = initialValueOnFocus;
                                isUpdatingFromDataContext = true;
                                tb.Text = "";
                                item.SetColumnValue(colKey, "");
                                isUpdatingFromDataContext = false;

                                if (!string.IsNullOrEmpty(oldVal))
                                {
                                    ViewModel?.RecordSingleEdit(item, colKey, oldVal, "");
                                    initialValueOnFocus = "";
                                }
                                ViewModel?.RecalculateFormulas();
                                isCellInEditMode = false;
                                tb.SelectAll();
                            }
                        }
                        else if (e.Key == Key.Z && (e.KeyModifiers & KeyModifiers.Control) != 0)
                        {
                            e.Handled = true;
                            if ((e.KeyModifiers & KeyModifiers.Shift) != 0)
                            {
                                if (ViewModel != null && ViewModel.Redo(out var affItem, out var affCol))
                                {
                                    if (affItem != null && !string.IsNullOrEmpty(affCol))
                                    {
                                        _interaction.FocusCell(affItem, affCol);
                                    }
                                }
                            }
                            else
                            {
                                if (isCellInEditMode && tb.Text != initialValueOnFocus)
                                {
                                    isUpdatingFromDataContext = true;
                                    tb.Text = initialValueOnFocus;
                                    if (container.DataContext is IndicatorItem item)
                                    {
                                        item.SetColumnValue(colKey, initialValueOnFocus);
                                    }
                                    isUpdatingFromDataContext = false;
                                    ViewModel?.RecalculateFormulas();
                                    isCellInEditMode = false;
                                    tb.SelectAll();
                                }
                                else
                                {
                                    if (ViewModel != null && ViewModel.Undo(out var affItem, out var affCol))
                                    {
                                        if (affItem != null && !string.IsNullOrEmpty(affCol))
                                        {
                                            _interaction.FocusCell(affItem, affCol);
                                        }
                                    }
                                }
                            }
                        }
                        else if (e.Key == Key.Y && (e.KeyModifiers & KeyModifiers.Control) != 0)
                        {
                            e.Handled = true;
                            if (ViewModel != null && ViewModel.Redo(out var affItem, out var affCol))
                            {
                                if (affItem != null && !string.IsNullOrEmpty(affCol))
                                {
                                    _interaction.FocusCell(affItem, affCol);
                                }
                            }
                        }
                        else
                        {
                            if (!isCellInEditMode && e.Key != Key.LeftShift && e.Key != Key.RightShift && e.Key != Key.LeftCtrl && e.Key != Key.RightCtrl && e.Key != Key.LeftAlt && e.Key != Key.RightAlt)
                            {
                                isCellInEditMode = true;
                            }
                        }
                    }, RoutingStrategies.Tunnel);

                    tb.PointerPressed += (s, e) =>
                    {
                        _interaction.ActiveField = colKey;
                        if (tb.IsFocused)
                        {
                            isCellInEditMode = true;
                        }
                        tb.Focus();
                    };

                    // Cập nhật giá trị ban đầu nếu DataContext đã có sẵn
                    currentItem = cellBorder.DataContext as IndicatorItem;
                    if (currentItem != null)
                    {
                        currentItem.PropertyChanged += OnItemPropertyChanged;
                    }
                    UpdateCell(currentItem);

                    return cellBorder;
                })
            };

            IndicatorsGrid.Columns.Add(column);
        }

        var depth = ViewModel.DynamicHeaders.Count == 0 ? 0 : ViewModel.DynamicHeaders.Max(h => h.GroupPath.Count);
        for (var level = 1; level <= 3; level++)
            IndicatorsGrid.Classes.Set("grouped-header-" + level, Math.Min(depth, 3) == level);
        _groupBandDepth = depth;
        EnsureGroupBand();
        _groupBandSignature = string.Empty;
        RefreshGroupBand();
    }

    private void ShowConflictChoice(Control target, IndicatorItem item, string colKey)
    {
        var serverValue = item.GetConflictingServerValue(colKey);
        var localValue = item.GetColumnValue(colKey) ?? string.Empty;
        var panel = new StackPanel { Spacing = 8, Margin = new Thickness(12), Width = 310 };
        panel.Children.Add(new TextBlock
        {
            Text = "Dữ liệu đã được người khác thay đổi.",
            TextWrapping = TextWrapping.Wrap,
            FontWeight = FontWeight.SemiBold
        });
        panel.Children.Add(new TextBlock { Text = $"Dữ liệu người khác: {serverValue}", TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(new TextBlock { Text = $"Dữ liệu của bạn: {localValue}", TextWrapping = TextWrapping.Wrap });

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        var keepServer = new Button { Content = "Lấy dữ liệu người khác", Classes = { "secondary" } };
        var keepLocal = new Button { Content = "Lấy dữ liệu của tôi", Classes = { "primary" } };
        actions.Children.Add(keepServer);
        actions.Children.Add(keepLocal);
        panel.Children.Add(actions);

        var flyout = new Flyout { Content = panel, Placement = PlacementMode.Bottom };
        keepServer.Click += (_, _) =>
        {
            item.ResolveConflictKeepingServer(colKey);
            flyout.Hide();
        };
        keepLocal.Click += (_, _) =>
        {
            item.ResolveConflictKeepingLocal(colKey);
            flyout.Hide();
        };
        flyout.ShowAt(target);
    }

}
