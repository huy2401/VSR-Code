using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using VSR.Helpers;
using VSR.Models;
using VSR.Services;

namespace VSR.ViewModels;

/// <summary>Một dòng đơn vị nhận trong danh sách chọn.</summary>
public sealed class AssignmentRecipientRow : ViewModelBase
{
    public const string DataEntry = "Nhập liệu";
    public const string ParentChild = "Tổng hợp cha con";
    public static IReadOnlyList<string> ReportTypes { get; } = new[] { DataEntry, ParentChild };

    public AssignmentRecipientRow(AssignmentOrg org) => Org = org;
    public AssignmentOrg Org { get; }
    public string DisplayText => string.IsNullOrWhiteSpace(Org.Code) ? Org.Name : $"{Org.Name} ({Org.Code})";
    public string SentText => Org.IsSent ? "Đã giao" : "";
    public IReadOnlyList<string> ReportTypeOptions => ReportTypes;

    private bool _isSelected;
    public bool IsSelected { get => _isSelected; set { if (SetProperty(ref _isSelected, value)) SelectionChanged?.Invoke(); } }

    private string _reportType = DataEntry;
    public string ReportType { get => _reportType; set { if (value is DataEntry or ParentChild) SetProperty(ref _reportType, value); } }
    public string ReportTypeId => ReportType == ParentChild ? "3" : "1";

    internal Action? SelectionChanged { get; set; }
}

/// <summary>Tab "Giao báo cáo hàng loạt" hoặc "Thu hồi báo cáo hàng loạt".</summary>
public sealed class ReportAssignmentViewModel : ViewModelBase
{
    public const string AllGroups = "Tất cả nhóm";
    private readonly AuthSession _session;
    private readonly ReportAssignmentService _service;
    private readonly ReportAssigneeDefaults _defaults;
    private List<AssignmentForm> _forms = new();
    private AssignmentPeriodConfig? _periodConfig;
    private int _formVersion;
    private CancellationTokenSource? _runCts;

    public ReportAssignmentViewModel(AuthSession session, bool isRevoke, ReportAssignmentService? service = null,
        ReportAssigneeDefaults? defaults = null)
    {
        _session = session;
        IsRevoke = isRevoke;
        _service = service ?? new ReportAssignmentService();
        _defaults = defaults ?? ReportAssigneeDefaults.Empty;
        var now = DateTime.Now;
        _fromYear = _toYear = now.Year;
        _openAtText = now.ToString("dd/MM/yyyy 00:00:00", CultureInfo.InvariantCulture);
        _closeAtText = now.AddDays(30).ToString("dd/MM/yyyy 23:59:59", CultureInfo.InvariantCulture);
        _dateFrom = _dateTo = now.Date;
    }

    public bool IsRevoke { get; }
    public bool IsAssign => !IsRevoke;
    public string AssignOrgText => string.IsNullOrWhiteSpace(_session.UnitName) ? _session.OrgId : _session.UnitName;
    public string RunButtonText => IsRevoke ? "🗑 Thu hồi báo cáo" : "📤 Giao báo cáo";
    public string RecipientTitle => IsRevoke ? "Đơn vị cần thu hồi" : "Đơn vị nhận báo cáo";

    // ------------------------------------------------------------ Biểu mẫu
    public ObservableCollection<string> Groups { get; } = new() { AllGroups };
    public ObservableCollection<AssignmentForm> FilteredForms { get; } = new();

    private string _selectedGroup = AllGroups;
    public string SelectedGroup
    {
        get => _selectedGroup;
        set { if (SetProperty(ref _selectedGroup, value ?? AllGroups)) RefreshForms(); }
    }

    private string _formSearch = "";
    public string FormSearch { get => _formSearch; set { if (SetProperty(ref _formSearch, value ?? "")) RefreshForms(); } }

    private AssignmentForm? _selectedForm;
    public AssignmentForm? SelectedForm
    {
        get => _selectedForm;
        set
        {
            if (!SetProperty(ref _selectedForm, value)) return;
            OnFormChanged();
        }
    }

    public void SetForms(IEnumerable<AssignmentForm> forms)
    {
        _forms = forms.ToList();
        Groups.Clear();
        Groups.Add(AllGroups);
        foreach (var g in _forms.Select(f => f.Group).Distinct()) Groups.Add(g);
        _selectedGroup = AllGroups;
        OnPropertyChanged(nameof(SelectedGroup));
        RefreshForms();
    }

    /// <summary>Làm mới danh sách biểu mẫu và đơn vị nhận, giữ nguyên nhóm, biểu mẫu, kỳ và đơn vị đang chọn.</summary>
    public async Task ReloadAsync(IReadOnlyList<AssignmentForm> forms)
    {
        var group = SelectedGroup;
        var objId = SelectedForm?.ObjId;
        var keep = Recipients.Count == 0 ? null : Recipients.Where(r => r.IsSelected).ToDictionary(r => r.Org.OrgId, r => r.ReportType);
        var periodId = _periodId;
        var (fromIndex, toIndex) = (_fromIndex, _toIndex);
        SetForms(forms);
        if (forms.Any(f => f.Group == group)) SelectedGroup = group;
        var form = forms.FirstOrDefault(f => f.ObjId == objId);
        if (form == null) { SelectedForm = null; return; }
        _selectedForm = form;
        _periodId = periodId;
        (_fromIndex, _toIndex) = (fromIndex, toIndex);
        OnPropertyChanged(nameof(SelectedForm)); OnPropertyChanged(nameof(PeriodId));
        OnPropertyChanged(nameof(FromIndex)); OnPropertyChanged(nameof(ToIndex));
        OnPropertyChanged(nameof(Kind)); OnPropertyChanged(nameof(KindText));
        await LoadRecipientsAsync(++_formVersion, form, loadConfig: Kind is not null, keepSelection: keep);
    }

    private void RefreshForms()
    {
        var keep = SelectedForm;
        var q = FormSearch.Trim();
        FilteredForms.Clear();
        foreach (var f in _forms.Where(f => (SelectedGroup == AllGroups || f.Group == SelectedGroup)
                     && (q.Length == 0 || f.DisplayText.Contains(q, StringComparison.CurrentCultureIgnoreCase))))
            FilteredForms.Add(f);
        if (keep != null && !FilteredForms.Contains(keep)) SelectedForm = null;
    }

    // ------------------------------------------------------------ Kỳ
    public AssignmentPeriodKind? Kind => SelectedForm?.Kind;
    public string KindText => SelectedForm == null ? "—"
        : Kind is { } k ? ReportAssignmentPeriods.KindName(k)
        : SelectedForm.SubmitType == "1" ? "Đột xuất (chưa hỗ trợ hàng loạt — giao trên web IOC)" : $"Không xác định (SUBMIT_TYPE={SelectedForm.SubmitType})";
    public bool IsDayKind => Kind == AssignmentPeriodKind.Day;
    public bool IsIndexedKind => Kind is { } k && ReportAssignmentPeriods.MaxIndex(k, 2026) > 1;
    public bool IsYearKind => Kind is { } k && k != AssignmentPeriodKind.Day;
    public string IndexLabel => Kind is { } k ? ReportAssignmentPeriods.IndexName(k) : "";
    public decimal IndexMaximum => Kind is AssignmentPeriodKind.Week ? 53 : Kind is { } k ? ReportAssignmentPeriods.MaxIndex(k, 2026) : 1;

    private string _periodId = "";
    public string PeriodId { get => _periodId; set { if (SetProperty(ref _periodId, value?.Trim() ?? "")) _ = ReloadPeriodConfigAsync(); } }

    private string _periodConfigText = "";
    public string PeriodConfigText { get => _periodConfigText; private set => SetProperty(ref _periodConfigText, value); }

    private decimal? _fromYear, _toYear, _fromIndex = 1, _toIndex = 1;
    public decimal? FromYear { get => _fromYear; set { if (SetProperty(ref _fromYear, value)) UpdatePreview(); } }
    public decimal? ToYear { get => _toYear; set { if (SetProperty(ref _toYear, value)) UpdatePreview(); } }
    public decimal? FromIndex { get => _fromIndex; set { if (SetProperty(ref _fromIndex, value)) UpdatePreview(); } }
    public decimal? ToIndex { get => _toIndex; set { if (SetProperty(ref _toIndex, value)) UpdatePreview(); } }

    private DateTime? _dateFrom, _dateTo;
    public DateTime? DateFrom { get => _dateFrom; set { if (SetProperty(ref _dateFrom, value)) UpdatePreview(); } }
    public DateTime? DateTo { get => _dateTo; set { if (SetProperty(ref _dateTo, value)) UpdatePreview(); } }

    private string _previewText = "";
    public string PreviewText { get => _previewText; private set => SetProperty(ref _previewText, value); }

    private string _openAtText, _closeAtText;
    public string OpenAtText { get => _openAtText; set => SetProperty(ref _openAtText, value ?? ""); }
    public string CloseAtText { get => _closeAtText; set => SetProperty(ref _closeAtText, value ?? ""); }

    private bool _isAuto, _sendNotification;
    public bool IsAuto { get => _isAuto; set => SetProperty(ref _isAuto, value); }
    public bool SendNotification { get => _sendNotification; set => SetProperty(ref _sendNotification, value); }

    public (List<AssignmentPeriod> Periods, string Error) BuildPeriods()
    {
        if (SelectedForm == null) return (new(), "Chưa chọn biểu mẫu.");
        if (Kind is not { } kind) return (new(), $"Kiểu kỳ \"{KindText}\" chưa hỗ trợ giao/thu hồi hàng loạt.");
        var range = new AssignmentPeriodRange((int)(FromYear ?? 0), (int)(FromIndex ?? 0), (int)(ToYear ?? 0), (int)(ToIndex ?? 0),
            DateFrom ?? default, DateTo ?? default);
        return ReportAssignmentPeriods.Generate(kind, range, _periodConfig);
    }

    private void UpdatePreview()
    {
        if (SelectedForm == null) { PreviewText = ""; return; }
        var (periods, error) = BuildPeriods();
        if (error.Length > 0) { PreviewText = "⚠️ " + error; return; }
        string Describe(AssignmentPeriod p) => $"{p.Label} (dữ liệu từ {p.InputFr} đến {p.InputTo})";
        PreviewText = periods.Count == 1 ? $"1 kỳ: {Describe(periods[0])}"
            : $"{periods.Count} kỳ: {Describe(periods[0])} … {Describe(periods[^1])}";
    }

    // ------------------------------------------------------------ Đơn vị nhận
    public ObservableCollection<AssignmentRecipientRow> Recipients { get; } = new();
    public ObservableCollection<AssignmentRecipientRow> FilteredRecipients { get; } = new();

    private string _recipientSearch = "";
    public string RecipientSearch { get => _recipientSearch; set { if (SetProperty(ref _recipientSearch, value ?? "")) RefreshRecipients(); } }

    public string SelectionSummary => $"Đã chọn {Recipients.Count(r => r.IsSelected)}/{Recipients.Count} đơn vị";

    private void RefreshRecipients()
    {
        var q = RecipientSearch.Trim();
        FilteredRecipients.Clear();
        foreach (var r in Recipients.Where(r => q.Length == 0 || r.DisplayText.Contains(q, StringComparison.CurrentCultureIgnoreCase)))
            FilteredRecipients.Add(r);
    }

    /// <summary>Chọn/bỏ chọn các đơn vị đang hiển thị (theo ô tìm kiếm).</summary>
    public void SetAllSelected(bool selected)
    {
        foreach (var r in FilteredRecipients) r.IsSelected = selected;
    }

    // ------------------------------------------------------------ Trạng thái & nhật ký
    public ObservableCollection<string> Logs { get; } = new();

    private bool _isBusy;
    public bool IsBusy { get => _isBusy; private set { if (SetProperty(ref _isBusy, value)) OnPropertyChanged(nameof(IsIdle)); } }
    public bool IsIdle => !IsBusy;

    private bool _isLoading;
    public bool IsLoading { get => _isLoading; private set => SetProperty(ref _isLoading, value); }

    private string _statusText = "";
    public string StatusText { get => _statusText; private set => SetProperty(ref _statusText, value); }

    public void Log(string message) => Logs.Add($"[{DateTime.Now:HH:mm:ss}] {message}");

    // ------------------------------------------------------------ Tải theo biểu mẫu
    private async void OnFormChanged()
    {
        var version = ++_formVersion;
        Recipients.Clear();
        FilteredRecipients.Clear();
        _periodConfig = null;
        PeriodConfigText = "";
        OnPropertyChanged(nameof(Kind)); OnPropertyChanged(nameof(KindText)); OnPropertyChanged(nameof(IsDayKind));
        OnPropertyChanged(nameof(IsIndexedKind)); OnPropertyChanged(nameof(IsYearKind)); OnPropertyChanged(nameof(IndexLabel));
        OnPropertyChanged(nameof(IndexMaximum)); OnPropertyChanged(nameof(SelectionSummary));
        if (SelectedForm is not { } form) { PreviewText = ""; return; }
        _periodId = Kind is { } k ? ReportAssignmentPeriods.DefaultPeriodId(k) : "";
        OnPropertyChanged(nameof(PeriodId));
        if (Kind is AssignmentPeriodKind.Week or AssignmentPeriodKind.Month or AssignmentPeriodKind.TwoMonths or AssignmentPeriodKind.Quarter or AssignmentPeriodKind.HalfYear)
        {
            var current = CurrentIndex(Kind.Value, DateTime.Today);
            _fromIndex = _toIndex = current;
            OnPropertyChanged(nameof(FromIndex)); OnPropertyChanged(nameof(ToIndex));
        }
        UpdatePreview();
        await LoadRecipientsAsync(version, form, loadConfig: Kind is not null, keepSelection: null);
    }

    /// <summary>Tải đơn vị nhận (và cấu hình kỳ). keepSelection: giữ lựa chọn cũ khi làm mới sau khi chạy.</summary>
    private async Task LoadRecipientsAsync(int version, AssignmentForm form, bool loadConfig, Dictionary<string, string>? keepSelection)
    {
        IsLoading = true;
        StatusText = "Đang tải đơn vị nhận...";
        try
        {
            var configTask = loadConfig ? _service.LoadPeriodConfigAsync(_session, _periodId) : Task.FromResult((_periodConfig, ""));
            var orgs = await _service.LoadRecipientsAsync(_session, form.ObjId);
            var config = await configTask;
            if (version != _formVersion) return;
            if (loadConfig) ApplyPeriodConfig(config.Item1, config.Item2);
            var defaults = IsRevoke || keepSelection != null ? null : _defaults.GetUnits(form.Code, _session.UnitName, _session.OrgId);
            Recipients.Clear();
            foreach (var org in orgs)
            {
                var row = new AssignmentRecipientRow(org)
                {
                    // Giao: chọn sẵn đơn vị đã được giao (hoặc theo config.json). Thu hồi: không chọn sẵn.
                    IsSelected = keepSelection != null ? keepSelection.ContainsKey(org.OrgId)
                        : !IsRevoke && (defaults != null ? defaults.Any(u => ReportAssigneeDefaults.Matches(org, u)) : org.IsSent),
                };
                if (keepSelection != null && keepSelection.TryGetValue(org.OrgId, out var type)) row.ReportType = type;
                row.SelectionChanged = () => OnPropertyChanged(nameof(SelectionSummary));
                Recipients.Add(row);
            }
            RefreshRecipients();
            OnPropertyChanged(nameof(SelectionSummary));
            StatusText = $"{orgs.Count} đơn vị nhận, {orgs.Count(o => o.IsSent)} đơn vị đã được giao."
                + (defaults != null ? " Đã chọn theo config.json." : "");
        }
        catch (Exception ex)
        {
            if (version != _formVersion) return;
            StatusText = "❌ " + IocResponse.FormatExceptionError(ex, "Không tải được đơn vị nhận");
            Log(StatusText);
        }
        finally { if (version == _formVersion) IsLoading = false; }
    }

    internal static int CurrentIndex(AssignmentPeriodKind kind, DateTime today) => kind switch
    {
        AssignmentPeriodKind.Week => ISOWeek.GetWeekOfYear(today),
        AssignmentPeriodKind.Quarter => (today.Month + 2) / 3,
        AssignmentPeriodKind.HalfYear => today.Month <= 6 ? 1 : 2,
        _ => today.Month
    };

    private async Task ReloadPeriodConfigAsync()
    {
        var version = _formVersion;
        if (SelectedForm == null || PeriodId.Length == 0) { ApplyPeriodConfig(null, "chưa nhập mã kỳ"); return; }
        var (config, problem) = await _service.LoadPeriodConfigAsync(_session, PeriodId);
        if (version == _formVersion) ApplyPeriodConfig(config, problem);
    }

    private void ApplyPeriodConfig(AssignmentPeriodConfig? config, string problem)
    {
        _periodConfig = config;
        PeriodConfigText = Kind == null ? ""
            : config == null ? "⚠️ Không đọc được cấu hình kỳ (FNC001_S18) — ngày bắt đầu/kết thúc tính theo mặc định. Xem lý do trong nhật ký."
            : $"Cấu hình kỳ {PeriodId}: ngày {config.StartDay}, tháng {config.StartMonth}, năm {config.StartYear}.";
        if (Kind != null && config == null && problem.Length > 0) Log($"⚠️ Cấu hình kỳ {PeriodId} (FNC001_S18): {problem}");
        UpdatePreview();
    }

    // ------------------------------------------------------------ Thực hiện
    /// <summary>Kiểm tra dữ liệu, trả về (yêu cầu đã sẵn sàng, mô tả để xác nhận) hoặc lỗi.</summary>
    public (Func<CancellationToken, Task<AssignmentRunResult>>? Run, string Summary, string Error) Prepare()
    {
        if (!_session.IsAssignmentAllowed) return (null, "", ReportAssignmentService.PermissionMessage);
        if (SelectedForm is not { } form) return (null, "", "Chưa chọn biểu mẫu.");
        var (periods, error) = BuildPeriods();
        if (error.Length > 0) return (null, "", error);
        if (PeriodId.Length == 0 || !PeriodId.All(char.IsAsciiDigit)) return (null, "", "Mã kỳ (PERIOD_ID) không hợp lệ.");
        var selected = Recipients.Where(r => r.IsSelected).ToList();
        if (selected.Count == 0) return (null, "", IsRevoke ? "Chưa chọn đơn vị cần thu hồi." : "Chưa chọn đơn vị nhận.");
        var periodText = periods.Count == 1 ? periods[0].Label : $"{periods.Count} kỳ ({periods[0].Label} → {periods[^1].Label})";

        if (IsRevoke)
        {
            var request = new RevokeRequest(form, PeriodId, periods, selected.Select(r => r.Org.OrgId).ToList());
            return (ct => _service.RevokeAsync(_session, request, Log, ct),
                $"Thu hồi biểu mẫu \"{form.DisplayText}\"\n{periodText}\nĐơn vị: {selected.Count}\n\nSố liệu đã nhập của các kỳ này ở đơn vị bị thu hồi sẽ bị xóa trên IOC.", "");
        }
        if (!ReportScheduleInput.TryParse(OpenAtText, false, out var openAt)) return (null, "", "Thời gian mở không đúng dạng dd/MM/yyyy HH:mm:ss.");
        if (!ReportScheduleInput.TryParse(CloseAtText, true, out var closeAt)) return (null, "", "Thời gian đóng không đúng dạng dd/MM/yyyy HH:mm:ss.");
        if (closeAt <= openAt) return (null, "", "Thời gian đóng phải sau thời gian mở.");
        var assign = new AssignmentRequest(form, Kind!.Value, PeriodId, periods,
            selected.Select(r => new AssignmentTarget(r.Org.OrgId, r.ReportTypeId)).ToList(), openAt, closeAt, IsAuto, SendNotification);
        var parentChild = selected.Count(r => r.ReportTypeId == "3");
        return (ct => _service.AssignAsync(_session, assign, Log, ct),
            $"Giao biểu mẫu \"{form.DisplayText}\"\n{periodText}\nĐơn vị nhận: {selected.Count}"
            + (parentChild > 0 ? $" ({parentChild} đơn vị Tổng hợp cha con)" : "")
            + $"\nMở {openAt:dd/MM/yyyy HH:mm:ss} — Đóng {closeAt:dd/MM/yyyy HH:mm:ss}"
            + (IsAuto ? "\nTự động giao kỳ sau" : "") + (SendNotification ? "\nGửi thông báo SMS/Email" : "")
            + "\n\nĐơn vị đã được giao kỳ nào thì chỉ sửa thời gian mở/đóng của kỳ đó, không giao lại.", "");
    }

    public async Task RunAsync(Func<CancellationToken, Task<AssignmentRunResult>> run)
    {
        if (IsBusy) return;
        IsBusy = true;
        _runCts = new CancellationTokenSource();
        try
        {
            var result = await run(_runCts.Token);
            StatusText = $"Hoàn tất: thành công {result.Success}/{result.Total}" + (result.Failed > 0 ? $", thất bại {result.Failed}." : ".");
        }
        catch (OperationCanceledException) when (_runCts.IsCancellationRequested) { Log("⛔ Đã dừng theo yêu cầu."); StatusText = "Đã dừng."; }
        catch (Exception ex)
        {
            var message = ex is AssignmentAbortException ? ex.Message : IocResponse.FormatExceptionError(ex);
            Log("❌ Dừng: " + message);
            StatusText = "❌ " + message;
        }
        finally
        {
            _runCts.Dispose();
            _runCts = null;
            IsBusy = false;
        }
        // Làm mới cột "Đã giao", giữ nguyên lựa chọn.
        if (SelectedForm is { } form)
        {
            var keep = Recipients.Where(r => r.IsSelected).ToDictionary(r => r.Org.OrgId, r => r.ReportType);
            await LoadRecipientsAsync(_formVersion, form, loadConfig: false, keepSelection: keep);
        }
    }

    public void Cancel() => _runCts?.Cancel();
}
