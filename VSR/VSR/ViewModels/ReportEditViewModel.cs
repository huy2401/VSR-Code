using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using VSR.Helpers;
using VSR.Models;
using VSR.Services;

namespace VSR.ViewModels;

public class ReportEditViewModel : ViewModelBase
{
    private readonly VSR.Services.IndicatorReadService _indicatorReadService = new();
    private readonly VSR.Services.IndicatorWriteService _indicatorWriteService = new();
    private readonly VSR.Services.ReportAggregationService _reportAggregationService = new();
    private readonly VSR.Services.ReportOrganizationService _reportOrganizationService = new();
    private readonly VSR.Services.ReportWorkflowService _reportWorkflowService = new();

    private bool _isLoading;
    private bool _isSaving;
    private string _statusMessage = string.Empty;
    private bool _hasError;
    private string _filterText = string.Empty;
    private string _topIndId = "5924953";
    private string _attrId = "953157";
    private string _submitType = "2";
    private readonly List<IndicatorItem> _deletedSubIndicators = new();

    public ReportItem Report { get; }
    public AuthSession Session { get; }

    public string WindowTitle => Report.IsAggregateCategory
        ? $"Tổng Hợp Báo Cáo - {Report.ObjName} ({Report.TimeName})"
        : $"Nhập Liệu Báo Cáo - {Report.ObjName} ({Report.TimeName})";

    public bool IsAggregateCategory => Report.IsAggregateCategory;
    public bool IsInputCategory => !Report.IsAggregateCategory;

    public string ReportTitle => $"{Report.ObjName} - {Report.TimeName}";
    public string ObjName => Report.ObjName;
    public string TimeName => Report.TimeName;
    public string TimeId => Report.TimeId;
    public string OrgName => !string.IsNullOrWhiteSpace(Report.ReportOrgName) ? Report.ReportOrgName : (!string.IsNullOrWhiteSpace(Report.OrgName) ? Report.OrgName : (!string.IsNullOrWhiteSpace(Session.UnitName) ? Session.UnitName : string.Empty));
    public string ReportOrgName => !string.IsNullOrWhiteSpace(Report.ReportOrgName) ? Report.ReportOrgName : OrgName;
    public string SenderOrgName => !string.IsNullOrWhiteSpace(Report.SenderOrgName) ? Report.SenderOrgName : (!string.IsNullOrWhiteSpace(Session.UnitName) ? Session.UnitName : string.Empty);
    /// <summary>Thời gian cập nhật báo cáo (UPDATE_DATE/SND_DATE từ IOC), dạng dd/MM/yyyy HH:mm:ss.</summary>
    /// <summary>IOC vừa ghi updatedate khi nhận trạng thái sau khi lưu: cập nhật ngay trên banner (không cần mở lại).</summary>
    internal void RefreshUpdateTime(DateTime time)
    {
        Report.UpdateDate = time.ToString("dd/MM/yyyy HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);
        OnPropertyChanged(nameof(UpdateTimeText));
        OnPropertyChanged(nameof(HasUpdateTime));
    }

    public string UpdateTimeText => !string.IsNullOrWhiteSpace(Report.UpdateDate) ? Report.UpdateDate : Report.ApprovedDate;
    public bool HasUpdateTime => !string.IsNullOrWhiteSpace(UpdateTimeText);
    public string PeriodTypeName => Report.PeriodTypeName;
    public string StatusName => Report.DisplayStatusName;
    public string StatusBadgeBackground => Report.StatusBadgeBackground;
    public string StatusBadgeForeground => Report.StatusBadgeForeground;

    public async Task<List<AssignedUnitStatus>> GetAssignedUnitsStatusAsync()
    {
        return await _reportOrganizationService.GetAssignedUnitsStatusAsync(Session, Report);
    }

    public ObservableCollection<IndicatorItem> AllIndicators { get; } = new();
    public ObservableCollection<IndicatorItem> FilteredIndicators { get; } = new();
    public ObservableCollection<ColumnHeaderInfo> DynamicHeaders { get; } = new();

    public event Action? HeadersLoaded;

    private bool _isActionColumnVisible;
    public bool IsActionColumnVisible
    {
        get => _isActionColumnVisible;
        set => SetProperty(ref _isActionColumnVisible, value);
    }

    private bool _isUnitColumnVisible = true;
    public bool IsUnitColumnVisible
    {
        get => _isUnitColumnVisible;
        set => SetProperty(ref _isUnitColumnVisible, value);
    }

    private bool _isSttColumnVisible = true;
    public bool IsSttColumnVisible
    {
        get => _isSttColumnVisible;
        set => SetProperty(ref _isSttColumnVisible, value);
    }

    private bool _isCodeColumnVisible;
    public bool IsCodeColumnVisible
    {
        get => _isCodeColumnVisible;
        set => SetProperty(ref _isCodeColumnVisible, value);
    }

    private double _nameColumnWidth = 400;
    public double NameColumnWidth
    {
        get => _nameColumnWidth;
        set => SetProperty(ref _nameColumnWidth, value);
    }

    private double _sttColumnWidth = 65;
    public double SttColumnWidth
    {
        get => _sttColumnWidth;
        set => SetProperty(ref _sttColumnWidth, value);
    }

    private double _codeColumnWidth = 180;
    public double CodeColumnWidth
    {
        get => _codeColumnWidth;
        set => SetProperty(ref _codeColumnWidth, value);
    }

    private double _unitColumnWidth = 110;
    public double UnitColumnWidth
    {
        get => _unitColumnWidth;
        set => SetProperty(ref _unitColumnWidth, value);
    }

    public bool IsLoading
    {
        get => _isLoading;
        set => SetProperty(ref _isLoading, value);
    }

    public bool IsSaving
    {
        get => _isSaving;
        set => SetProperty(ref _isSaving, value);
    }

    private bool _isAggregating;
    public bool IsAggregating
    {
        get => _isAggregating;
        set => SetProperty(ref _isAggregating, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    public bool HasError
    {
        get => _hasError;
        set => SetProperty(ref _hasError, value);
    }

    public string FilterText
    {
        get => _filterText;
        set
        {
            if (SetProperty(ref _filterText, value))
            {
                ApplyFilter();
            }
        }
    }

    public int TotalCount => AllIndicators.Count;
    public int EditableCount => AllIndicators.Count(i => i.IsEditable &&
        (DynamicHeaders.Count == 0 || DynamicHeaders.Any(h => i.IsCellEditable(h.FldCode))));
    public int FilledCount => AllIndicators.Count(i => i.IsEditable &&
        (DynamicHeaders.Count == 0
            ? !string.IsNullOrWhiteSpace(i.Value)
            : DynamicHeaders.Any(h => i.IsCellEditable(h.FldCode)
                && !string.IsNullOrWhiteSpace(i.GetColumnValue(h.FldCode))
                && i.GetColumnValue(h.FldCode) != "-")));

    private readonly EditHistory _history = new();

    public void RecordSingleEdit(IndicatorItem item, string key, string oldValue, string newValue)
    {
        _history.RecordSingleEdit(item, key, oldValue, newValue);
        NotifyStatsChanged();
    }

    private void RecordBatchEdit(EditHistory.UndoBatch batch)
    {
        _history.RecordBatchEdit(batch);
        NotifyStatsChanged();
    }

    public bool Undo(out IndicatorItem? item, out string? key)
    {
        if (!_history.Undo(out item, out key)) return false;
        RecalculateFormulas();
        NotifyStatsChanged();
        return true;
    }

    public bool Redo(out IndicatorItem? item, out string? key)
    {
        if (!_history.Redo(out item, out key)) return false;
        RecalculateFormulas();
        NotifyStatsChanged();
        return true;
    }

    public bool Undo() => Undo(out _, out _);
    public bool Redo() => Redo(out _, out _);

    public (int Filled, int Unfilled, int Total) GetCellCounts()
    {
        var editableIndicators = AllIndicators.Where(i => i.IsEditable).ToList();
        int totalCells = 0;
        int filledCells = 0;

        foreach (var ind in editableIndicators)
        {
            if (DynamicHeaders.Count > 0)
            {
                foreach (var h in DynamicHeaders)
                {
                    if (!ind.IsCellEditable(h.FldCode)) continue;
                    totalCells++;
                    var val = ind.GetColumnValue(h.FldCode);
                    if (!string.IsNullOrWhiteSpace(val) && val != "-")
                    {
                        filledCells++;
                    }
                }
            }
            else
            {
                totalCells++;
                if (!string.IsNullOrWhiteSpace(ind.Value) && ind.Value != "-")
                {
                    filledCells++;
                }
            }
        }

        int unfilledCells = Math.Max(0, totalCells - filledCells);
        return (filledCells, unfilledCells, totalCells);
    }

    /// <summary>
    /// Trả về danh sách các key cột hiện đang hiển thị trên bảng (theo thứ tự: STT, Mã, Tên, ĐVT, cột động).
    /// Chỉ các cột không bị ẩn mới được đưa vào — đảm bảo Ctrl+C không sao chép dữ liệu cột ẩn.
    /// </summary>
    public List<string> GetVisibleColumnKeys()
    {
        var keys = new List<string>();

        // Cột tĩnh – thêm đúng thứ tự hiển thị, chỉ khi đang hiển thị
        if (IsSttColumnVisible)   keys.Add("STT");
        if (IsCodeColumnVisible)  keys.Add("IndCode");
        // Cột Tên chỉ tiêu luôn hiển thị (không có toggle ẩn)
        keys.Add("IndName");
        if (IsUnitColumnVisible)  keys.Add("IndUnit");

        // Các cột động: bỏ qua những cột bị ẩn theo cấu hình từ server
        foreach (var h in DynamicHeaders)
        {
            if (!h.IsHidden && h.IsVisible)
                keys.Add(h.FldCode);
        }

        return keys;
    }

    public ReportEditViewModel(ReportItem report, AuthSession session)
    {
        Report = report;
        Session = session;
    }

    public async Task InitializeAsync()
    {
        await LoadIndicatorsAsync();
    }

    public async Task LoadIndicatorsAsync()
    {
        IsLoading = true;
        HasError = false;
        StatusMessage = "Đang tải cấu trúc cột và danh sách chỉ tiêu từ IOC Hà Tĩnh (FNC003_S315 / P105)...";

        var loadClock = System.Diagnostics.Stopwatch.StartNew();
        var (indicators, headers, attrId, topIndId, submitType, isUnitVisible, isSttVisible, isCodeVisible, nameWidth, sttWidth, codeWidth, unitWidth, error) = await _indicatorReadService.GetReportIndicatorsAsync(Session, Report);
        ReportQueryDiagnostics.Trace($"GetReportIndicatorsAsync total {loadClock.ElapsedMilliseconds}ms");

        IsLoading = false;

        if (string.IsNullOrEmpty(error))
        {
            _attrId = attrId;
            _topIndId = topIndId;
            _submitType = submitType;
            IsUnitColumnVisible = isUnitVisible;
            IsSttColumnVisible = isSttVisible;
            IsCodeColumnVisible = isCodeVisible;
            NameColumnWidth = nameWidth;
            SttColumnWidth = sttWidth;
            CodeColumnWidth = codeWidth;
            UnitColumnWidth = unitWidth;

            DynamicHeaders.Clear();
            foreach (var h in headers)
            {
                DynamicHeaders.Add(h);
            }

            AllIndicators.Clear();
            _deletedSubIndicators.Clear();
            foreach (var item in indicators)
            {
                item.CaptureServerSnapshot(headers.Select(header => header.FldCode));
                AllIndicators.Add(item);
            }

            ReportQueryDiagnostics.Trace($"rows added at {loadClock.ElapsedMilliseconds}ms");
            RecalculateAllRowHeights();
            ReportQueryDiagnostics.Trace($"row heights at {loadClock.ElapsedMilliseconds}ms");
            IsActionColumnVisible = AllIndicators.Any(i => i.AllowAddRow || i.IsSubInd);

            StatusMessage = string.Empty;
            RecalculateFormulas();
            ReportQueryDiagnostics.Trace($"formulas at {loadClock.ElapsedMilliseconds}ms");
            ApplyFilter();
            NotifyStatsChanged();
            ReportQueryDiagnostics.Trace($"filter/stats at {loadClock.ElapsedMilliseconds}ms");
            HeadersLoaded?.Invoke();
        }
        else
        {
            HasError = true;
            StatusMessage = $"Lỗi: {error}";
        }
    }

    /// <summary>
    /// Lấy chỉ tiêu và dữ liệu từ kỳ trước (FNC003_P105 của pre_time_id)
    /// </summary>
    public async Task GetPrePeriodDataAsync()
    {
        if (IsLoading) return;

        IsLoading = true;
        HasError = false;
        StatusMessage = "Đang lấy dữ liệu và chỉ tiêu từ kỳ trước...";

        var (preIndicators, preHeaders, preTimeId, error) = await _indicatorReadService.GetPrePeriodIndicatorsAsync(Session, Report, _attrId, _topIndId, _submitType);

        IsLoading = false;

        if (string.IsNullOrEmpty(error) && preIndicators.Count > 0)
        {
            int matched = 0;

            // Match by IndCode first, fallback to IndId, then IndName + IndUnit
            foreach (var ind in AllIndicators.Where(i => i.IsEditable))
            {
                var pre = preIndicators.FirstOrDefault(p => p.IndCode == ind.IndCode && !string.IsNullOrWhiteSpace(p.IndCode)) ??
                          preIndicators.FirstOrDefault(p => p.IndId == ind.IndId && !string.IsNullOrWhiteSpace(p.IndId)) ??
                          preIndicators.FirstOrDefault(p => VietnameseNumberHelper.CleanSearchKey(p.IndName) == VietnameseNumberHelper.CleanSearchKey(ind.IndName) &&
                                                           VietnameseNumberHelper.CleanSearchKey(p.IndUnit) == VietnameseNumberHelper.CleanSearchKey(ind.IndUnit)) ??
                          preIndicators.FirstOrDefault(p => VietnameseNumberHelper.CleanSearchKey(p.IndName) == VietnameseNumberHelper.CleanSearchKey(ind.IndName));

                if (pre != null)
                {
                    bool indMatched = false;
                    foreach (var col in DynamicHeaders)
                    {
                        if (!ind.IsCellEditable(col.FldCode)) continue;
                        var v = pre.GetColumnValue(col.FldCode);
                        if (ReportValueCodec.HasValue(col, v))
                        {
                            ind.SetColumnValue(col.FldCode, col.IsStringColumn ? v : VietnameseNumberHelper.FormatVietnameseNumber(v));
                            indMatched = true;
                        }
                    }
                    if (indMatched) matched++;
                }
            }

            RecalculateAllRowHeights();
            RecalculateFormulas();
            HasError = false;
            StatusMessage = $"Đã lấy dữ liệu từ kỳ trước ({preTimeId}): Điền {matched}/{EditableCount} chỉ tiêu.";
            NotifyStatsChanged();
            ApplyFilter();
        }
        else
        {
            HasError = true;
            StatusMessage = !string.IsNullOrEmpty(error)
                ? $"Không lấy được dữ liệu kỳ trước ({preTimeId}): {error}"
                : $"Không tìm thấy dữ liệu của kỳ trước ({preTimeId}) trên hệ thống IOC.";
        }
    }

    /// <summary>
    /// Xử lý dán nhiều ô dữ liệu theo chiều dọc và chiều ngang như Excel (hỗ trợ cả cột Tên chỉ tiêu, STT, Mã, ĐVT và các cột số liệu)
    /// </summary>
    public int PasteFromClipboard(string clipboardText, IndicatorItem? startIndicator, string targetFldCode = "")
    {
        if (string.IsNullOrWhiteSpace(clipboardText))
        {
            HasError = true;
            StatusMessage = "Clipboard không có dữ liệu để dán.";
            return 0;
        }

        int startIndex = startIndicator == null ? -1 : FilteredIndicators.IndexOf(startIndicator);
        var visibleCols = GetVisibleColumnKeys();
        int startColIdx = visibleCols.FindIndex(k => k.Equals(targetFldCode, StringComparison.OrdinalIgnoreCase));
        if (startIndex < 0 || startColIdx < 0)
        {
            HasError = true;
            StatusMessage = "Hãy chọn ô bắt đầu dán trên bảng.";
            return 0;
        }

        var (edits, pastedCount) = ReportClipboard.PlanPaste(clipboardText, FilteredIndicators.ToList(),
            visibleCols, DynamicHeaders.ToList(), startIndex, startColIdx);
        if (edits.Count == 0)
        {
            HasError = pastedCount == 0;
            StatusMessage = pastedCount == 0
                ? "Không có ô được phép nhập trong vùng dán."
                : "Dữ liệu trong vùng dán đã trùng với dữ liệu hiện có.";
            return 0;
        }

        var batch = new EditHistory.UndoBatch();
        foreach (var edit in edits)
        {
            edit.Item.SetColumnValue(edit.ColKey, edit.NewValue);
            batch.Records.Add(new EditHistory.CellEditRecord
            {
                Item = edit.Item, ColKey = edit.ColKey, OldValue = edit.OldValue, NewValue = edit.NewValue,
                Highlight = true, WasHighlighted = edit.Item.IsExternallyUpdated(edit.ColKey)
            });
            // Cùng kiểu đánh dấu (viền xanh lá) như sau khi Tổng hợp.
            edit.Item.MarkExternallyUpdated(edit.ColKey);
        }

        if (batch.Records.Count > 0)
        {
            RecordBatchEdit(batch);
        }

        RecalculateAllRowHeights();
        RecalculateFormulas();
        HasError = false;
        StatusMessage = $"Đã dán thành công {edits.Count} ô dữ liệu từ Excel.";
        NotifyStatsChanged();
        return edits.Count;
    }

    /// <summary>
    /// Xóa dữ liệu trong vùng ô được chọn. Toàn bộ thay đổi được ghi thành một
    /// thao tác để Ctrl+Z có thể khôi phục cả vùng trong một lần.
    /// </summary>
    public int ClearCells(IReadOnlyList<IndicatorItem> rows, IReadOnlyList<string> columns)
    {
        var edits = ReportClipboard.PlanClear(rows, columns);
        if (edits.Count == 0) return 0;

        var batch = new EditHistory.UndoBatch();
        foreach (var edit in edits)
        {
            edit.Item.SetColumnValue(edit.ColKey, edit.NewValue);
            batch.Records.Add(new EditHistory.CellEditRecord
            {
                Item = edit.Item,
                ColKey = edit.ColKey,
                OldValue = edit.OldValue,
                NewValue = edit.NewValue
            });
        }

        RecordBatchEdit(batch);
        foreach (var row in rows.Distinct()) RecalculateRowHeight(row);
        RecalculateFormulas();
        StatusMessage = $"Đã xóa dữ liệu trong {edits.Count} ô.";
        NotifyStatsChanged();
        return edits.Count;
    }

    /// <summary>
    /// Tính toán các chỉ tiêu CÓ CÔNG THỨC (FORMULA từ server) hoặc chỉ tiêu có loại tính toán đặc thù (IND_TYPE 3: SUM, 4: AVG, 5: MAX, 6: MIN)
    /// Tuyệt đối KHÔNG tự động cộng dồn/tính toán lên các chỉ tiêu/nhóm chỉ tiêu nếu server không khai báo FORMULA.
    /// </summary>
    public void RecalculateFormulas()
    {
        IndicatorFormulaEngine.RecalculateParentSums(AllIndicators.ToList(), DynamicHeaders.ToList());
        IndicatorFormulaEngine.ApplyColumnFormulas(AllIndicators.ToList(), DynamicHeaders.ToList());
        NotifyStatsChanged();
    }

    public async Task<bool> SaveToServerAsync()
    {
        if (IsSaving) return false;

        var invalidStringValues = AllIndicators
            .Where(indicator => indicator.IsEditable)
            .SelectMany(indicator => DynamicHeaders
                .Where(header => header.IsStringColumn && indicator.IsCellEditable(header.FldCode))
                .Select(header => new
                {
                    Indicator = indicator,
                    Header = header,
                    Value = indicator.GetColumnValue(header.FldCode) ?? string.Empty
                }))
            .Where(value => value.Value.Length > value.Header.MaxLength)
            .Take(3)
            .ToList();

        if (invalidStringValues.Count > 0)
        {
            HasError = true;
            var details = string.Join("; ", invalidStringValues.Select(value =>
                $"{value.Indicator.IndName} – {value.Header.HeaderName}: {value.Value.Length}/{value.Header.MaxLength}"));
            StatusMessage = $"❌ Không thể lưu: dữ liệu chuỗi vượt số ký tự tối đa ({details}).";
            return false;
        }

        IsSaving = true;
        HasError = false;

        // Nếu có attrId thì thực hiện Fetch-before-Save Merge để tránh ghi đè dữ liệu người khác
        if (!string.IsNullOrWhiteSpace(_attrId))
            StatusMessage = "Đang kiểm tra dữ liệu mới nhất từ server trước khi lưu...";
        else
            StatusMessage = "Đang lưu dữ liệu báo cáo lên hệ thống IOC (FNC003_P220)...";

        var (success, msg) = await _indicatorWriteService.SaveReportDataAsync(Session, Report, AllIndicators.ToList(), DynamicHeaders.ToList(), _topIndId, _attrId, _deletedSubIndicators.ToList());

        // Gửi kèm trạng thái "Đang nhập liệu, tổng hợp" để IOC cập nhật updatedate.
        var stateError = string.Empty;
        if (success && ReportWorkflowService.CanMarkEntering(Report))
        {
            var state = await _reportWorkflowService.MarkEnteringAsync(Session, Report);
            if (!state.Success) stateError = state.Message;
            else RefreshUpdateTime(DateTime.Now);
        }

        IsSaving = false;

        // Merge can update untouched cells even when saving stops for conflicts.
        RecalculateAllRowHeights();
        NotifyStatsChanged();

        if (success)
        {
            _deletedSubIndicators.Clear();
            HasError = false;
            StatusMessage = $"✅ {msg}";

            // ── Bảo toàn baseline + phát hiện ô do người khác cập nhật ───────────────────────
            // Snapshot giá trị TẤT CẢ ô trước reload để:
            //   1. Khôi phục baseline cho ô A vừa lưu (tránh conflict bị bỏ qua).
            //   2. Phát hiện ô không được A sửa nhưng có giá trị mới sau reload
            //      (tức là người dùng B vừa lưu) → đánh dấu viền xanh thông báo.
            var preSaveSnapshot = new IndicatorSnapshotIndex<Dictionary<string, string>>(AllIndicators,
                ind => DynamicHeaders.ToDictionary(
                    h => h.FldCode,
                    h => ind.GetColumnValue(h.FldCode),
                    StringComparer.OrdinalIgnoreCase));

            // Ô A vừa sửa và lưu (sẽ được restore baseline sau reload)
            var justSavedSnapshot = new IndicatorSnapshotIndex<Dictionary<string, string>>(AllIndicators,
                ind => DynamicHeaders
                    .Where(h => ind.IsCellModified(h.FldCode))
                    .ToDictionary(h => h.FldCode, h => ind.GetColumnValue(h.FldCode), StringComparer.OrdinalIgnoreCase));
            // ────────────────────────────────────────────────────────────────────────────

            // Reload để nhận cấu trúc mới (bao gồm IndId được IOC cấp cho chỉ tiêu con mới)
            await LoadIndicatorsAsync();

            // ── Khôi phục baseline + đánh dấu ô do người khác cập nhật ─────────────────────
            foreach (var ind in AllIndicators)
            {
                preSaveSnapshot.TryGetValue(ind, out var preValues);
                justSavedSnapshot.TryGetValue(ind, out var savedCells);

                foreach (var h in DynamicHeaders)
                {
                    var fldCode = h.FldCode;
                    if (savedCells != null && savedCells.TryGetValue(fldCode, out var savedValue))
                    {
                        // Ô A đã lưu: khôi phục giá trị và baseline về đúng giá trị A lưu.
                        ind.RestoreSavedCellValue(fldCode, savedValue);
                    }
                    else if (ind.IsEditable && preValues != null)
                    {
                        // Ô A không sửa: nếu reload mang lại giá trị khác → người khác đã cập nhật.
                        var preSaveVal = preValues.TryGetValue(fldCode, out var pv) ? pv : string.Empty;
                        var postReloadVal = ind.GetColumnValue(fldCode);
                        var preNorm = ReportValueCodec.ForSave(h, preSaveVal);
                        var postNorm = ReportValueCodec.ForSave(h, postReloadVal);
                        if (!string.Equals(preNorm, postNorm, StringComparison.Ordinal)
                            && !string.IsNullOrWhiteSpace(postReloadVal))
                        {
                            ind.MarkExternallyUpdated(fldCode);
                        }
                    }
                }
            }
            // ────────────────────────────────────────────────────────────────────────────

            NotifyStatsChanged();
            if (stateError.Length > 0)
                StatusMessage = $"⚠️ Đã lưu số liệu nhưng chưa gửi được trạng thái 'Đang nhập liệu, tổng hợp': {stateError}";
            return true;
        }
        else
        {
            HasError = true;
            StatusMessage = $"❌ {msg}";
            return false;
        }
    }

    public async Task<(bool Success, string Message)> SubmitReportToLeaderAsync(string opinion)
    {
        if (IsSaving) return (false, "Đang lưu dữ liệu");
        return await _reportWorkflowService.SubmitReportToLeaderAsync(Session, Report, opinion);
    }

    /// <summary>
    /// Tổng hợp số liệu trực tiếp từ các Stored Procedure của IOC (FNC006_S200 + FNC003_P105)
    /// </summary>
    /// <param name="onlyApproved">True: chỉ lấy các báo cáo đã duyệt (Status 4); False: lấy tất cả báo cáo hợp lệ (khác Status 1 'Đã giao')</param>
    public async Task<(bool Success, string Message)> AggregateReportAsync(bool onlyApproved = false)
    {
        if (IsSaving || IsLoading || IsAggregating)
            return (false, "Hệ thống đang bận xử lý tác vụ khác");
        if (!Report.IsAggregateCategory)
            return (false, "Chỉ được tổng hợp báo cáo thuộc mục Tổng hợp.");

        IsAggregating = true;
        IsLoading = true;
        HasError = false;
        var modeText = onlyApproved ? "báo cáo đã duyệt" : "tất cả báo cáo";
        StatusMessage = $"⚡ Đang lấy dữ liệu và tổng hợp {modeText} từ API IOC...";

        try
        {
            // Snapshot dữ liệu trước khi tổng hợp để phát hiện và tô viền xanh các ô có số liệu mới
            var preAggSnapshot = new IndicatorSnapshotIndex<Dictionary<string, string>>(AllIndicators,
                ind => DynamicHeaders.ToDictionary(
                    h => h.FldCode,
                    h => ind.GetColumnValue(h.FldCode) ?? string.Empty,
                    StringComparer.OrdinalIgnoreCase));

            var (success, msg, updatedInds, updatedHeaders, updatedTop) = await _reportAggregationService.AggregateReportAsync(
                Session, Report, AllIndicators.ToList(), DynamicHeaders.ToList(), _topIndId, onlyApproved);

            if (success)
            {
                // The user chose aggregation to replace local, unsaved edits.
                // Discard pending row changes only after IOC confirms the save;
                // otherwise keep the editor and its undo history intact.
                _deletedSubIndicators.Clear();
                _history.Clear();
                AllIndicators.Clear();
                foreach (var ind in updatedInds) AllIndicators.Add(ind);
                DynamicHeaders.Clear();
                foreach (var header in updatedHeaders) DynamicHeaders.Add(header);
                _topIndId = updatedTop;
                RecalculateFormulas();
                RecalculateAllRowHeights();
                IsActionColumnVisible = AllIndicators.Any(i => i.AllowAddRow || i.IsSubInd);
                HeadersLoaded?.Invoke();

                // So sánh dữ liệu trước và sau tổng hợp: Ô nào có thay đổi giá trị -> đánh dấu viền xanh thông báo
                foreach (var ind in AllIndicators)
                {
                    preAggSnapshot.TryGetValue(ind, out var preValues);

                    foreach (var h in DynamicHeaders)
                    {
                        var fldCode = h.FldCode;
                        ind.ClearConflict(fldCode); // Xóa sạch xung đột nếu có trước đó

                        var preVal = preValues != null && preValues.TryGetValue(fldCode, out var pv) ? pv : string.Empty;
                        var postVal = ind.GetColumnValue(fldCode) ?? string.Empty;

                        var preNorm = ReportValueCodec.ForSave(h, preVal);
                        var postNorm = ReportValueCodec.ForSave(h, postVal);

                        if (!string.Equals(preNorm, postNorm, StringComparison.Ordinal) && !string.IsNullOrWhiteSpace(postVal))
                        {
                            ind.MarkExternallyUpdated(fldCode);
                        }
                    }
                }

                NotifyStatsChanged();
                ApplyFilter();
                HasError = false;
                StatusMessage = $"✅ {msg}";
                return (true, msg);
            }
            else
            {
                HasError = true;
                StatusMessage = $"❌ {msg}";
                return (false, msg);
            }
        }
        catch (Exception ex)
        {
            HasError = true;
            StatusMessage = $"❌ Lỗi tổng hợp: {ex.Message}";
            return (false, ex.Message);
        }
        finally
        {
            IsAggregating = false;
            IsLoading = false;
        }
    }

    /// <summary>
    /// Thêm một chỉ tiêu con động dưới nhóm chỉ tiêu cha (ALLOW_ADD_ROW)
    /// </summary>
    public IndicatorItem? AddSubIndicator(IndicatorItem currentItem)
    {
        if (currentItem == null) return null;
        var newSub = SubIndicatorFactory.AddSubIndicator(AllIndicators, currentItem, Report, Session);
        if (newSub == null) return null;

        RecalculateRowHeight(newSub);
        IsActionColumnVisible = AllIndicators.Any(i => i.AllowAddRow || i.IsSubInd);
        SyncFilteredRows(newSub);
        NotifyStatsChanged();
        StatusMessage = currentItem.IsSubInd
            ? "Đã thêm một dòng chỉ tiêu mới bên dưới."
            : "Đã thêm một dòng chỉ tiêu mới ở cuối nhóm.";
        return newSub;
    }

    /// <summary>
    /// Tính toán chiều cao chuẩn xác cho tất cả các dòng dựa trên toàn bộ các cột dữ liệu của dòng đó.
    /// Giúp chiều cao dòng vừa vặn 100% với nội dung và KHÔNG BAO GIỜ bị thay đổi/co dãn khi kéo thanh cuộn ngang.
    /// </summary>
    public void RecalculateAllRowHeights()
    {
        double nameColWidth = NameColumnWidth > 50 ? NameColumnWidth : 400;

        foreach (var ind in AllIndicators)
        {
            RecalculateRowHeight(ind, nameColWidth);
        }
    }

    public void RecalculateRowHeight(IndicatorItem ind, double? overrideNameColWidth = null) =>
        IndicatorRowLayout.Measure(ind, DynamicHeaders, overrideNameColWidth ?? NameColumnWidth);

    /// <summary>
    /// Xóa một chỉ tiêu con được thêm động
    /// </summary>
    public void DeleteSubIndicator(IndicatorItem subItem)
    {
        if (subItem == null || !subItem.IsSubInd) return;

        // Nếu chỉ tiêu đã tồn tại trên server (không phải mới tạo chưa lưu) -> lưu vào danh sách chờ xóa
        if (!subItem.IsNewSubIndicator && !string.IsNullOrWhiteSpace(subItem.IndId) && subItem.IndId != "-1")
        {
            if (!_deletedSubIndicators.Any(x => x.IndId == subItem.IndId))
            {
                _deletedSubIndicators.Add(subItem);
            }
        }

        AllIndicators.Remove(subItem);

        IsActionColumnVisible = AllIndicators.Any(i => i.AllowAddRow || i.IsSubInd);
        SyncFilteredRows();
        RecalculateFormulas();
        NotifyStatsChanged();
        StatusMessage = $"Đã xóa dòng chỉ tiêu ({subItem.IndCode}).";
    }

    private void ApplyFilter()
    {
        FilteredIndicators.Clear();
        foreach (var ind in AllIndicators.Where(MatchesFilter))
            FilteredIndicators.Add(ind);
    }

    private bool MatchesFilter(IndicatorItem ind)
    {
        var term = FilterText?.Trim().ToLower() ?? "";
        return string.IsNullOrWhiteSpace(term) ||
            (ind.IndName?.ToLower().Contains(term) ?? false) ||
            (ind.IndCode?.ToLower().Contains(term) ?? false) ||
            (ind.SttDisplay?.ToLower().Contains(term) ?? false) ||
            (ind.IndUnit?.ToLower().Contains(term) ?? false);
    }

    /// <summary>
    /// Cập nhật danh sách hiển thị bằng cách chỉ chèn/xóa dòng thay đổi. Xóa trắng rồi nạp lại (ApplyFilter)
    /// làm DataGrid nhảy thanh cuộn về đầu. alwaysShow: dòng vừa thêm vẫn hiện dù đang lọc.
    /// </summary>
    private void SyncFilteredRows(IndicatorItem? alwaysShow = null)
    {
        var target = AllIndicators.Where(i => ReferenceEquals(i, alwaysShow) || MatchesFilter(i)).ToList();
        var keep = target.ToHashSet();
        for (var i = FilteredIndicators.Count - 1; i >= 0; i--)
            if (!keep.Contains(FilteredIndicators[i])) FilteredIndicators.RemoveAt(i);
        for (var i = 0; i < target.Count; i++)
            if (i >= FilteredIndicators.Count || !ReferenceEquals(FilteredIndicators[i], target[i]))
                FilteredIndicators.Insert(i, target[i]);
    }

    private void NotifyStatsChanged()
    {
        OnPropertyChanged(nameof(TotalCount));
        OnPropertyChanged(nameof(EditableCount));
        OnPropertyChanged(nameof(FilledCount));
    }

    /// <summary>
    /// Xuất toàn bộ dữ liệu bảng hiện tại ra file Excel (.xlsx).
    /// Không gọi máy chủ, nên vẫn xuất được số liệu người dùng đang nhập khi phiên đăng nhập đã hết hạn.
    /// </summary>
    public Task<(bool Success, string Message)> ExportToExcelAsync(string filePath) =>
        ReportExcelExporter.ExportAsync(filePath, AllIndicators.ToList(), DynamicHeaders.ToList());

    /// <summary>
    /// Nhập dữ liệu từ file Excel vào bảng báo cáo hiện tại (Hỗ trợ định dạng cũ, định dạng mới có Mã chỉ tiêu cha, và tự động tạo chỉ tiêu con)
    /// </summary>
    public async Task<(bool Success, string Message, int MatchedCount)> ImportFromExcelAsync(string filePath)
    {
        var result = await ReportExcelImporter.ImportAsync(filePath, AllIndicators, DynamicHeaders, Report, Session);
        RecalculateAllRowHeights();
        IsActionColumnVisible = AllIndicators.Any(i => i.AllowAddRow || i.IsSubInd);
        RecalculateFormulas();
        NotifyStatsChanged();
        SyncFilteredRows();
        return result;
    }
}
