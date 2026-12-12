using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using VSRtool.Models;
using VSRtool.Services;

namespace VSRtool.ViewModels;

public class RevokeReportViewModel : ViewModelBase
{
    private readonly ApiService _apiService;
    private AuthSession? _session;
    private CancellationTokenSource? _cts;
    private CancellationTokenSource? _recipientLoadCts;
    private int _recipientLoadVersion;
    private bool _isSettingSharedData;
    private bool _areOrganizationsLoaded;
    private bool _isLoadingOrganizations;
    private string _recipientStatusText = "Chọn đơn vị giao để tải danh sách đơn vị thu hồi.";

    // Report selection
    private ObservableCollection<string> _categories = new();
    private string _selectedCategory = "Tất cả";
    private ObservableCollection<ReportItem> _allReports = new();
    private ObservableCollection<ReportItem> _filteredReports = new();
    private ReportItem? _selectedReport;

    // Organizations
    private ObservableCollection<OrgItem> _allOrganizations = new();
    private ObservableCollection<OrgItem> _organizations = new();
    private ObservableCollection<OrgItem> _assignOrganizations = new();
    private OrgItem? _selectedAssignOrg;
    private string _selectedOrgsText = string.Empty;
    private string _orgSearchText = string.Empty;

    // Period selection (9 period types matching AssignReportViewModel)
    private ObservableCollection<string> _periodTypes = new()
    {
        "Báo cáo ngày",
        "Báo cáo tuần",
        "Báo cáo tháng",
        "Báo cáo quý",
        "Báo cáo 6 tháng",
        "Báo cáo năm",
        "Đột xuất",
        "2 Tháng",
        "9 Tháng"
    };
    private string _selectedPeriodType = "Báo cáo tháng";
    private bool _isSendNotification = false;

    // Dynamic Range inputs
    private DateTimeOffset _dateFrom = DateTimeOffset.Now;
    private DateTimeOffset _dateTo = DateTimeOffset.Now;

    private int _weekYear = DateTime.Now.Year;
    private int _weekFrom = 1;
    private int _weekTo = 5;

    private int _monthYear = DateTime.Now.Year;
    private int _monthFrom = DateTime.Now.Month;
    private int _monthTo = DateTime.Now.Month;

    private int _quarterYear = DateTime.Now.Year;
    private int _quarterFrom = 1;
    private int _quarterTo = 4;

    private int _halfYearYear = DateTime.Now.Year;
    private ObservableCollection<string> _halfYearOptions = new() { "6 tháng đầu năm", "6 tháng cuối năm", "Cả 2 kỳ" };
    private string _selectedHalfYearOption = "6 tháng cuối năm";

    private int _yearFrom = DateTime.Now.Year;
    private int _yearTo = DateTime.Now.Year;

    // Activity Log & Status
    private string _logText = string.Empty;
    private bool _isRunning = false;
    private bool _isLoadingData = false;

    public RevokeReportViewModel(ApiService apiService)
    {
        _apiService = apiService;
    }

    #region Properties

    public ObservableCollection<string> Categories
    {
        get => _categories;
        set => SetProperty(ref _categories, value);
    }

    public string SelectedCategory
    {
        get => _selectedCategory;
        set
        {
            if (SetProperty(ref _selectedCategory, value))
            {
                FilterReports();
            }
        }
    }

    public ObservableCollection<ReportItem> FilteredReports
    {
        get => _filteredReports;
        set => SetProperty(ref _filteredReports, value);
    }

    public ReportItem? SelectedReport
    {
        get => _selectedReport;
        set
        {
            if (SetProperty(ref _selectedReport, value))
            {
                OnSelectedReportChanged();
            }
        }
    }

    public string OrgSearchText
    {
        get => _orgSearchText;
        set
        {
            if (SetProperty(ref _orgSearchText, value))
            {
                FilterOrganizations();
            }
        }
    }

    public ObservableCollection<OrgItem> Organizations
    {
        get => _organizations;
        set => SetProperty(ref _organizations, value);
    }

    public ObservableCollection<OrgItem> AssignOrganizations
    {
        get => _assignOrganizations;
        set => SetProperty(ref _assignOrganizations, value);
    }

    public OrgItem? SelectedAssignOrg
    {
        get => _selectedAssignOrg;
        set
        {
            if (SetProperty(ref _selectedAssignOrg, value))
                RefreshRecipientOrganizations();
        }
    }

    public Task RecipientOrganizationsLoadTask { get; private set; } = Task.CompletedTask;

    public bool IsLoadingOrganizations
    {
        get => _isLoadingOrganizations;
        private set
        {
            if (SetProperty(ref _isLoadingOrganizations, value))
                OnPropertyChanged(nameof(CanStartRevoke));
        }
    }

    public string RecipientStatusText
    {
        get => _recipientStatusText;
        private set => SetProperty(ref _recipientStatusText, value);
    }

    public bool CanStartRevoke => !IsRunning && !IsLoadingData && !IsLoadingOrganizations
        && _areOrganizationsLoaded && _session?.IsAuthenticated == true
        && SelectedReport != null && SelectedAssignOrg != null && _allOrganizations.Count > 0;

    public string SelectedOrgsText
    {
        get => _selectedOrgsText;
        set => SetProperty(ref _selectedOrgsText, value);
    }

    public ObservableCollection<string> PeriodTypes
    {
        get => _periodTypes;
        set => SetProperty(ref _periodTypes, value);
    }

    public string SelectedPeriodType
    {
        get => _selectedPeriodType;
        set => SetProperty(ref _selectedPeriodType, value);
    }

    public bool IsSendNotification
    {
        get => _isSendNotification;
        set => SetProperty(ref _isSendNotification, value);
    }

    public DateTimeOffset DateFrom
    {
        get => _dateFrom;
        set => SetProperty(ref _dateFrom, value);
    }

    public DateTimeOffset DateTo
    {
        get => _dateTo;
        set => SetProperty(ref _dateTo, value);
    }

    public int WeekYear
    {
        get => _weekYear;
        set => SetProperty(ref _weekYear, value);
    }

    public int WeekFrom
    {
        get => _weekFrom;
        set => SetProperty(ref _weekFrom, value);
    }

    public int WeekTo
    {
        get => _weekTo;
        set => SetProperty(ref _weekTo, value);
    }

    public int MonthYear
    {
        get => _monthYear;
        set => SetProperty(ref _monthYear, value);
    }

    public int MonthFrom
    {
        get => _monthFrom;
        set => SetProperty(ref _monthFrom, value);
    }

    public int MonthTo
    {
        get => _monthTo;
        set => SetProperty(ref _monthTo, value);
    }

    public int QuarterYear
    {
        get => _quarterYear;
        set => SetProperty(ref _quarterYear, value);
    }

    public int QuarterFrom
    {
        get => _quarterFrom;
        set => SetProperty(ref _quarterFrom, value);
    }

    public int QuarterTo
    {
        get => _quarterTo;
        set => SetProperty(ref _quarterTo, value);
    }

    public int HalfYearYear
    {
        get => _halfYearYear;
        set => SetProperty(ref _halfYearYear, value);
    }

    public ObservableCollection<string> HalfYearOptions
    {
        get => _halfYearOptions;
        set => SetProperty(ref _halfYearOptions, value);
    }

    public string SelectedHalfYearOption
    {
        get => _selectedHalfYearOption;
        set => SetProperty(ref _selectedHalfYearOption, value);
    }

    public int YearFrom
    {
        get => _yearFrom;
        set => SetProperty(ref _yearFrom, value);
    }

    public int YearTo
    {
        get => _yearTo;
        set => SetProperty(ref _yearTo, value);
    }

    public string LogText
    {
        get => _logText;
        set => SetProperty(ref _logText, value);
    }

    public bool IsRunning
    {
        get => _isRunning;
        set
        {
            if (SetProperty(ref _isRunning, value))
                OnPropertyChanged(nameof(CanStartRevoke));
        }
    }

    public bool IsLoadingData
    {
        get => _isLoadingData;
        set
        {
            if (SetProperty(ref _isLoadingData, value))
                OnPropertyChanged(nameof(CanStartRevoke));
        }
    }

    #endregion

    public void SetSharedData(AuthSession session, List<ReportItem> reports, List<OrgItem> orgs)
    {
        _isSettingSharedData = true;
        try
        {
            _session = session;
            ReplaceRecipientOrganizations(Array.Empty<OrgItem>());
            _allReports = new ObservableCollection<ReportItem>(reports);

            var cats = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Tất cả" };
            foreach (var r in reports)
            {
                if (!string.IsNullOrWhiteSpace(r.Category))
                    cats.Add(r.Category);
            }
            Categories = new ObservableCollection<string>(cats.OrderBy(c => c == "Tất cả" ? "" : c));
            SelectedCategory = "Tất cả";
            FilterReports();

            var localOrgs = orgs.Select(o => new OrgItem
            {
                OrgId = o.OrgId,
                OrgCode = o.OrgCode,
                OrgName = o.OrgName,
                IsSelected = false
            }).ToList();

            var accountOrg = localOrgs.FirstOrDefault(o => !string.IsNullOrWhiteSpace(session.OrgId) && string.Equals(o.OrgId, session.OrgId, StringComparison.OrdinalIgnoreCase))
                             ?? localOrgs.FirstOrDefault(o => o.OrgName.Equals("Tỉnh Hà Tĩnh", StringComparison.OrdinalIgnoreCase) || o.OrgId == "3105323")
                             ?? localOrgs.FirstOrDefault();

            if (accountOrg != null && localOrgs.IndexOf(accountOrg) > 0)
            {
                localOrgs.Remove(accountOrg);
                localOrgs.Insert(0, accountOrg);
            }

            AssignOrganizations = new ObservableCollection<OrgItem>(localOrgs);
            SelectedAssignOrg = accountOrg ?? localOrgs.FirstOrDefault();

            WriteLog($"✅ Tải hoàn tất: {reports.Count} biểu mẫu, {localOrgs.Count} đơn vị giao.");
        }
        finally
        {
            _isSettingSharedData = false;
        }
        RefreshRecipientOrganizations();
    }

    public async Task InitializeAsync(AuthSession session)
    {
        _session = session;
        IsLoadingData = true;
        WriteLog("Đang tải danh sách biểu mẫu và đơn vị phục vụ thu hồi báo cáo...");

        try
        {
            var reports = await _apiService.FetchReportsAsync(session);
            var orgs = await _apiService.FetchOrganizationsAsync(session);
            SetSharedData(session, reports, orgs);
            await RecipientOrganizationsLoadTask;
        }
        catch (Exception ex)
        {
            WriteLog($"❌ Lỗi khởi tạo dữ liệu: {ex.Message}");
        }
        finally
        {
            IsLoadingData = false;
        }
    }

    private void FilterOrganizations()
    {
        if (string.IsNullOrWhiteSpace(OrgSearchText))
        {
            Organizations = new ObservableCollection<OrgItem>(_allOrganizations);
        }
        else
        {
            var q = OrgSearchText.Trim();
            Organizations = new ObservableCollection<OrgItem>(
                _allOrganizations.Where(o => 
                    o.OrgName.Contains(q, StringComparison.OrdinalIgnoreCase) || 
                    o.OrgCode.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    o.DisplayText.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    OrgHelper.CleanOrgName(o.OrgName).Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    OrgHelper.IsOrgMatch(o, q)));
        }
    }

    private void FilterReports()
    {
        if (SelectedCategory == "Tất cả" || string.IsNullOrWhiteSpace(SelectedCategory))
        {
            FilteredReports = new ObservableCollection<ReportItem>(_allReports);
        }
        else
        {
            FilteredReports = new ObservableCollection<ReportItem>(_allReports.Where(r => r.Category.Equals(SelectedCategory, StringComparison.OrdinalIgnoreCase)));
        }

        SelectedReport = FilteredReports.FirstOrDefault();
    }

    private void OnSelectedReportChanged()
    {
        if (SelectedReport == null)
        {
            RefreshRecipientOrganizations();
            return;
        }

        // Period mapping based directly on official SUBMIT_TYPE from FNC001_S01 (matching AssignReportViewModel)
        SelectedPeriodType = (SelectedReport.SubmitType?.Trim()) switch
        {
            "5" => "Báo cáo ngày",
            "6" => "Báo cáo tuần",
            "2" => "Báo cáo tháng",
            "3" => "Báo cáo quý",
            "8" => "Báo cáo 6 tháng",
            "4" or "10" => "Báo cáo năm",
            "1" => "Đột xuất",
            "7" => "2 Tháng",
            "9" => "9 Tháng",
            _ => !string.IsNullOrWhiteSpace(SelectedReport.PeriodTypeName) ? SelectedReport.PeriodTypeName : "Báo cáo tháng"
        };

        RefreshRecipientOrganizations();
    }

    private void RefreshRecipientOrganizations()
    {
        if (!_isSettingSharedData)
            RecipientOrganizationsLoadTask = LoadRecipientOrganizationsAsync();
    }

    private async Task LoadRecipientOrganizationsAsync()
    {
        var version = ++_recipientLoadVersion;
        _recipientLoadCts?.Cancel();
        var loadCts = new CancellationTokenSource();
        _recipientLoadCts = loadCts;
        var session = _session;
        var reportId = SelectedReport?.ObjId;
        var assignOrg = SelectedAssignOrg;

        _areOrganizationsLoaded = false;
        IsLoadingOrganizations = true;
        ReplaceRecipientOrganizations(Array.Empty<OrgItem>());

        try
        {
            if (session == null || !session.IsAuthenticated || string.IsNullOrWhiteSpace(reportId)
                || assignOrg == null || string.IsNullOrWhiteSpace(assignOrg.OrgId))
            {
                RecipientStatusText = "Chọn biểu mẫu báo cáo và đơn vị giao để tải danh sách đơn vị thu hồi.";
                return;
            }

            var assignOrgId = assignOrg.OrgId;
            RecipientStatusText = $"Đang tải đơn vị thu hồi của {assignOrg.CleanName}...";
            WriteLog($"🔄 Đang tải đơn vị thu hồi theo đơn vị giao: {assignOrg.CleanName}.");
            var reportOrgs = await _apiService.FetchOrganizationsForReportAsync(session, reportId, assignOrgId, loadCts.Token);

            if (version != _recipientLoadVersion || loadCts.IsCancellationRequested
                || !ReferenceEquals(session, _session) || !session.IsAuthenticated
                || SelectedAssignOrg?.OrgId != assignOrgId || SelectedReport?.ObjId != reportId)
                return;

            var knownOrgs = AssignOrganizations.GroupBy(o => o.OrgId, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
            var recipients = reportOrgs.Where(o => !string.IsNullOrWhiteSpace(o.OrgId))
                .GroupBy(o => o.OrgId, StringComparer.OrdinalIgnoreCase)
                .Select(g =>
                {
                    var org = g.First();
                    knownOrgs.TryGetValue(org.OrgId, out var known);
                    return new OrgItem
                    {
                        OrgId = org.OrgId,
                        OrgName = string.IsNullOrWhiteSpace(org.OrgName) ? known?.OrgName ?? org.OrgId : org.OrgName,
                        OrgCode = string.IsNullOrWhiteSpace(org.OrgCode) ? known?.OrgCode ?? "" : org.OrgCode,
                        IsSelected = false
                    };
                }).ToList();

            ReplaceRecipientOrganizations(recipients);
            _areOrganizationsLoaded = true;
            RecipientStatusText = recipients.Count == 0
                ? $"Không có đơn vị thu hồi cho {assignOrg.CleanName} với biểu mẫu đang chọn."
                : $"{assignOrg.CleanName}: {recipients.Count} đơn vị thu hồi.";
            WriteLog($"✅ {RecipientStatusText}");
        }
        catch (OperationCanceledException) when (loadCts.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (version == _recipientLoadVersion)
            {
                RecipientStatusText = "Không tải được đơn vị thu hồi. Đổi đơn vị giao hoặc bấm Tải lại để thử lại.";
                WriteLog($"❌ Lỗi tải đơn vị thu hồi: {ex.Message}");
            }
        }
        finally
        {
            if (version == _recipientLoadVersion)
            {
                _recipientLoadCts = null;
                IsLoadingOrganizations = false;
                OnPropertyChanged(nameof(CanStartRevoke));
            }
            loadCts.Dispose();
        }
    }

    private void ReplaceRecipientOrganizations(IEnumerable<OrgItem> recipients)
    {
        foreach (var org in _allOrganizations)
            org.PropertyChanged -= OnRecipientPropertyChanged;
        _allOrganizations = new ObservableCollection<OrgItem>(recipients);
        foreach (var org in _allOrganizations)
            org.PropertyChanged += OnRecipientPropertyChanged;
        FilterOrganizations();
        UpdateSelectedOrgsText();
    }

    private void OnRecipientPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(OrgItem.IsSelected)) UpdateSelectedOrgsText();
    }

    public void SelectAllOrgs()
    {
        foreach (var org in Organizations) org.IsSelected = true;
        UpdateSelectedOrgsText();
    }

    public void DeselectAllOrgs()
    {
        foreach (var org in Organizations) org.IsSelected = false;
        UpdateSelectedOrgsText();
    }

    private void UpdateSelectedOrgsText()
    {
        var selected = _allOrganizations.Where(o => o.IsSelected).Select(o => o.OrgName).ToList();
        SelectedOrgsText = selected.Count == 0 ? "Tất cả các đơn vị nhận (hoặc lọc theo đơn vị)" : string.Join(", ", selected);
    }

    public void ClearLog()
    {
        LogText = string.Empty;
    }

    public void WriteLog(string message)
    {
        var time = DateTime.Now.ToString("HH:mm:ss");
        LogText += $"[{time}] {message}\n";
    }

    public async Task StartRevokeAsync()
    {
        if (IsRunning) return;
        var session = _session;
        var report = SelectedReport;
        if (session == null || report == null || !CanStartRevoke)
        {
            WriteLog("⚠️ Chọn biểu mẫu, đơn vị giao và đợi tải thành công danh sách đơn vị thu hồi trước khi bắt đầu.");
            return;
        }

        var targetOrgs = _allOrganizations.Where(o => o.IsSelected).Select(o => o.OrgId).ToList();
        var assignOrgId = SelectedAssignOrg!.OrgId;
        var periodId = SelectedPeriodType switch
        {
            "Báo cáo ngày" => "713",
            "Báo cáo tuần" => "707",
            "Báo cáo tháng" => "282",
            "Báo cáo quý" => "1079",
            "Báo cáo 6 tháng" => "712",
            "Báo cáo năm" => "284",
            "Đột xuất" => "714",
            "2 Tháng" => "711",
            "9 Tháng" => "710",
            _ => "282"
        };

        var rangeParams = new Dictionary<string, object>
        {
            ["DateFrom"] = DateFrom.DateTime,
            ["DateTo"] = DateTo.DateTime,
            ["WeekYear"] = WeekYear,
            ["WeekFrom"] = WeekFrom,
            ["WeekTo"] = WeekTo,
            ["MonthYear"] = MonthYear,
            ["MonthFrom"] = MonthFrom,
            ["MonthTo"] = MonthTo,
            ["QuarterYear"] = QuarterYear,
            ["QuarterFrom"] = QuarterFrom,
            ["QuarterTo"] = QuarterTo,
            ["HalfYearYear"] = HalfYearYear,
            ["HalfYearPeriod"] = SelectedHalfYearOption,
            ["YearFrom"] = YearFrom,
            ["YearTo"] = YearTo
        };

        IsRunning = true;
        _cts = new CancellationTokenSource();

        try
        {
            await _apiService.RevokeReportsBatchAsync(
                session,
                report.ObjId,
                assignOrgId,
                targetOrgs,
                SelectedPeriodType,
                periodId,
                rangeParams,
                WriteLog,
                _cts.Token
            );
        }
        catch (Exception ex)
        {
            WriteLog($"❌ Lỗi thực thi: {ex.Message}");
        }
        finally
        {
            IsRunning = false;
        }
    }

    public void CancelRevoke()
    {
        _cts?.Cancel();
    }
}
