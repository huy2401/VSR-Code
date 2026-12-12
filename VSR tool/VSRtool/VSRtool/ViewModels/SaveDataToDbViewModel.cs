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

public class SaveDataToDbViewModel : ViewModelBase
{
    private readonly ApiService _apiService;
    private readonly DatabaseService _dbService;

    private AuthSession? _session;
    private bool _isSettingSharedData;
    private DbConfig _dbConfig;

    // Database connection fields
    private string _dbHost = "10.43.30.71";
    private int _dbPort = 5432;
    private string _dbName = "Environment";
    private string _dbUser = "postgres";
    private string _dbPassword = "admin@123";
    private string _dbSchema = "vsr";
    private string _dbStatusMessage = "Chưa kiểm tra kết nối";
    private bool _isDbConnected = false;
    private bool _isTestingDb = false;

    // Report selection fields
    private ObservableCollection<ReportItem> _reports = new();
    private ReportItem? _selectedReport;
    private string _searchReportText = string.Empty;

    // Organization selection fields
    private List<OrgItem> _allOrgs = new();
    private ObservableCollection<OrgItem> _organizations = new();
    private string _searchOrgText = string.Empty;

    // Period Range fields - Synchronized with Tab 1 (Giao báo cáo hàng loạt)
    public ObservableCollection<string> PeriodTypes { get; } = new()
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

    // Monthly
    private int _monthYear = DateTime.Now.Year;
    private int _monthFrom = DateTime.Now.Month;
    private int _monthTo = DateTime.Now.Month;

    // Quarterly
    private int _quarterYear = DateTime.Now.Year;
    private int _quarterFrom = (DateTime.Now.Month - 1) / 3 + 1;
    private int _quarterTo = (DateTime.Now.Month - 1) / 3 + 1;

    // Yearly
    private int _yearFrom = DateTime.Now.Year;
    private int _yearTo = DateTime.Now.Year;

    // 6 Months
    public ObservableCollection<string> HalfYearOptions { get; } = new()
    {
        "6 tháng đầu năm",
        "6 tháng cuối năm"
    };
    private string _selectedHalfYearOption = "6 tháng đầu năm";
    private int _halfYearYear = DateTime.Now.Year;

    // Weekly
    private int _weekYear = DateTime.Now.Year;
    private int _weekFrom = 1;
    private int _weekTo = 5;

    // Daily
    private DateTimeOffset _dateFrom = DateTimeOffset.Now.AddDays(-7);
    private DateTimeOffset _dateTo = DateTimeOffset.Now;

    // Execution & Progress fields
    private bool _isRunning = false;
    private bool _isStopping = false;
    private CancellationTokenSource? _cts;

    private int _currentStep = 0;
    private int _totalSteps = 0;
    private double _progressPercentage = 0;
    private string _progressText = "Sẵn sàng";
    private int _totalIndicators = 0;
    private int _totalInsertedOrUpdated = 0;
    private int _totalFailed = 0;

    private ObservableCollection<BackupLogItem> _backupLogs = new();
    private string _consoleLogText = string.Empty;

    public SaveDataToDbViewModel(ApiService apiService)
    {
        _apiService = apiService;
        Recipients = new ReportRecipientSelection(apiService, ReplaceRecipients, WriteLog);
        Recipients.PropertyChanged += (_, _) => OnPropertyChanged(nameof(CanStartExecution));
        _dbService = new DatabaseService();

        _dbConfig = DbConfig.Load();
        _dbHost = _dbConfig.Host;
        _dbPort = _dbConfig.Port;
        _dbName = _dbConfig.Database;
        _dbUser = _dbConfig.Username;
        _dbPassword = _dbConfig.Password;
        _dbSchema = _dbConfig.Schema;
    }

    public ReportRecipientSelection Recipients { get; }
    public bool CanStartExecution => !IsRunning && Recipients.IsReady && !Recipients.IsLoading;

    #region Properties

    public string DbHost { get => _dbHost; set => SetProperty(ref _dbHost, value); }
    public int DbPort { get => _dbPort; set => SetProperty(ref _dbPort, value); }
    public string DbName { get => _dbName; set => SetProperty(ref _dbName, value); }
    public string DbUser { get => _dbUser; set => SetProperty(ref _dbUser, value); }
    public string DbPassword { get => _dbPassword; set => SetProperty(ref _dbPassword, value); }
    public string DbSchema { get => _dbSchema; set => SetProperty(ref _dbSchema, value); }

    public string DbStatusMessage { get => _dbStatusMessage; set => SetProperty(ref _dbStatusMessage, value); }
    public bool IsDbConnected { get => _isDbConnected; set => SetProperty(ref _isDbConnected, value); }
    public bool IsTestingDb { get => _isTestingDb; set => SetProperty(ref _isTestingDb, value); }

    public ObservableCollection<ReportItem> Reports { get => _reports; set => SetProperty(ref _reports, value); }
    public ReportItem? SelectedReport
    {
        get => _selectedReport;
        set
        {
            if (SetProperty(ref _selectedReport, value))
            {
                OnReportSelectionChanged();
            }
        }
    }

    public ObservableCollection<OrgItem> Organizations { get => _organizations; set => SetProperty(ref _organizations, value); }
    public string SearchOrgText
    {
        get => _searchOrgText;
        set
        {
            if (SetProperty(ref _searchOrgText, value))
            {
                FilterOrganizations();
            }
        }
    }

    public string SelectedPeriodType
    {
        get => _selectedPeriodType;
        set
        {
            if (SetProperty(ref _selectedPeriodType, value))
            {
                OnPropertyChanged(nameof(IsMonthType));
                OnPropertyChanged(nameof(IsQuarterType));
                OnPropertyChanged(nameof(IsYearType));
                OnPropertyChanged(nameof(IsHalfYearType));
                OnPropertyChanged(nameof(IsWeekType));
                OnPropertyChanged(nameof(IsDayType));

            }
        }
    }

    public bool IsMonthType => SelectedPeriodType == "Báo cáo tháng" || SelectedPeriodType == "Tháng" || SelectedPeriodType == "2 Tháng";
    public bool IsQuarterType => SelectedPeriodType == "Báo cáo quý" || SelectedPeriodType == "Quý";
    public bool Is9MonthType => SelectedPeriodType == "9 Tháng" || SelectedPeriodType == "9 tháng";
    public bool IsYearType => SelectedPeriodType == "Báo cáo năm" || SelectedPeriodType == "Năm" || Is9MonthType;
    public bool IsHalfYearType => SelectedPeriodType == "Báo cáo 6 tháng" || SelectedPeriodType == "6 Tháng";
    public bool IsWeekType => SelectedPeriodType == "Báo cáo tuần" || SelectedPeriodType == "Tuần";
    public bool IsDayType => SelectedPeriodType == "Báo cáo ngày" || SelectedPeriodType == "Ngày" || SelectedPeriodType == "Đột xuất";

    // Monthly
    public int MonthYear { get => _monthYear; set => SetProperty(ref _monthYear, value); }
    public int MonthFrom { get => _monthFrom; set => SetProperty(ref _monthFrom, value); }
    public int MonthTo { get => _monthTo; set => SetProperty(ref _monthTo, value); }

    // Quarterly
    public int QuarterYear { get => _quarterYear; set => SetProperty(ref _quarterYear, value); }
    public int QuarterFrom { get => _quarterFrom; set => SetProperty(ref _quarterFrom, value); }
    public int QuarterTo { get => _quarterTo; set => SetProperty(ref _quarterTo, value); }

    // Yearly
    public int YearFrom { get => _yearFrom; set => SetProperty(ref _yearFrom, value); }
    public int YearTo { get => _yearTo; set => SetProperty(ref _yearTo, value); }

    // 6-Month
    public string SelectedHalfYearOption { get => _selectedHalfYearOption; set => SetProperty(ref _selectedHalfYearOption, value); }
    public int HalfYearYear { get => _halfYearYear; set => SetProperty(ref _halfYearYear, value); }

    // Weekly
    public int WeekYear { get => _weekYear; set => SetProperty(ref _weekYear, value); }
    public int WeekFrom { get => _weekFrom; set => SetProperty(ref _weekFrom, value); }
    public int WeekTo { get => _weekTo; set => SetProperty(ref _weekTo, value); }

    // Daily
    public DateTimeOffset DateFrom { get => _dateFrom; set => SetProperty(ref _dateFrom, value); }
    public DateTimeOffset DateTo { get => _dateTo; set => SetProperty(ref _dateTo, value); }

    // Execution & Progress
    public bool IsRunning
    {
        get => _isRunning;
        set
        {
            if (SetProperty(ref _isRunning, value))
                OnPropertyChanged(nameof(CanStartExecution));
        }
    }
    public bool IsStopping { get => _isStopping; set => SetProperty(ref _isStopping, value); }

    public int CurrentStep { get => _currentStep; set => SetProperty(ref _currentStep, value); }
    public int TotalSteps { get => _totalSteps; set => SetProperty(ref _totalSteps, value); }
    public double ProgressPercentage { get => _progressPercentage; set => SetProperty(ref _progressPercentage, value); }
    public string ProgressText { get => _progressText; set => SetProperty(ref _progressText, value); }

    public int TotalIndicators { get => _totalIndicators; set => SetProperty(ref _totalIndicators, value); }
    public int TotalInsertedOrUpdated { get => _totalInsertedOrUpdated; set => SetProperty(ref _totalInsertedOrUpdated, value); }
    public int TotalFailed { get => _totalFailed; set => SetProperty(ref _totalFailed, value); }

    public ObservableCollection<BackupLogItem> BackupLogs { get => _backupLogs; set => SetProperty(ref _backupLogs, value); }
    public string LogText { get => _consoleLogText; set => SetProperty(ref _consoleLogText, value); }

    public int SelectedUnitsCount => _allOrgs.Count(o => o.IsSelected);
    public int TotalUnitsCount => _allOrgs.Count;

    #endregion

    #region Initialization & Shared Data

    public void SetSharedData(AuthSession session, IEnumerable<ReportItem> reports, IEnumerable<OrgItem> orgs)
    {
        _isSettingSharedData = true;
        try
        {
            _session = session;
            var selectedId = SelectedReport?.ObjId;
            Reports = new ObservableCollection<ReportItem>(reports);
            SelectedReport = Reports.FirstOrDefault(report => report.ObjId == selectedId) ?? Reports.FirstOrDefault();
        }
        finally { _isSettingSharedData = false; }
        Recipients.SetSharedData(session, orgs, SelectedReport);
        _ = TestDbConnectionAsync(silent: true);
    }
    public async Task InitializeAsync(AuthSession session)
    {
        try
        {
            var reports = await _apiService.FetchReportsAsync(session);
            var orgs = await _apiService.FetchOrganizationsAsync(session);
            SetSharedData(session, reports, orgs);
            await Recipients.LoadTask;
        }
        catch (Exception ex)
        {
            WriteLog($"❌ Lỗi nạp danh mục biểu mẫu/đơn vị: {ex.Message}");
        }
    }

    private void OnOrgPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(OrgItem.IsSelected))
        {
            OnPropertyChanged(nameof(SelectedUnitsCount));
        }
    }

    #endregion

    #region Unit & Report Actions

    private void ReplaceRecipients(List<OrgItem> recipients)
    {
        foreach (var org in _allOrgs)
            org.PropertyChanged -= OnOrgPropertyChanged;
        _allOrgs = recipients;
        foreach (var org in _allOrgs)
            org.PropertyChanged += OnOrgPropertyChanged;
        FilterOrganizations();
        OnPropertyChanged(nameof(SelectedUnitsCount));
        OnPropertyChanged(nameof(TotalUnitsCount));
    }

    private void OnReportSelectionChanged()
    {
        if (SelectedReport != null)
        {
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
        }
        if (!_isSettingSharedData)
            Recipients.SelectReport(SelectedReport);
    }

    public void SelectAllOrgs()
    {
        foreach (var org in _organizations)
        {
            org.IsSelected = true;
        }
        OnPropertyChanged(nameof(SelectedUnitsCount));
    }

    public void DeselectAllOrgs()
    {
        foreach (var org in _organizations)
        {
            org.IsSelected = false;
        }
        OnPropertyChanged(nameof(SelectedUnitsCount));
    }

    private void FilterOrganizations()
    {
        if (string.IsNullOrWhiteSpace(_searchOrgText))
        {
            Organizations = new ObservableCollection<OrgItem>(_allOrgs);
        }
        else
        {
            var q = _searchOrgText.Trim();
            var filtered = _allOrgs.Where(o =>
                (o.OrgName ?? "").Contains(q, StringComparison.OrdinalIgnoreCase) ||
                (o.OrgCode ?? "").Contains(q, StringComparison.OrdinalIgnoreCase) ||
                (o.DisplayText ?? "").Contains(q, StringComparison.OrdinalIgnoreCase) ||
                OrgHelper.CleanOrgName(o.OrgName).Contains(q, StringComparison.OrdinalIgnoreCase) ||
                OrgHelper.IsOrgMatch(o, q)
            ).ToList();
            Organizations = new ObservableCollection<OrgItem>(filtered);
        }
        OnPropertyChanged(nameof(SelectedUnitsCount));
        OnPropertyChanged(nameof(TotalUnitsCount));
    }

    #endregion

    #region Database Management

    public void SyncDbConfig()
    {
        _dbConfig.Host = DbHost.Trim();
        _dbConfig.Port = DbPort;
        _dbConfig.Database = DbName.Trim();
        _dbConfig.Username = DbUser.Trim();
        _dbConfig.Password = DbPassword;
        _dbConfig.Schema = DbSchema.Trim();
        _dbConfig.Save();
    }

    public async Task TestDbConnectionAsync(bool silent = false)
    {
        if (IsTestingDb) return;
        IsTestingDb = true;
        if (!silent) WriteLog("🔍 Đang kiểm tra kết nối PostgreSQL...");

        SyncDbConfig();
        var (ok, msg) = await _dbService.TestConnectionAsync(_dbConfig);
        IsDbConnected = ok;
        DbStatusMessage = ok ? "Kết nối CSDL thành công!" : "Không thể kết nối cơ sở dữ liệu";

        if (ok)
        {
            if (!silent) WriteLog($"✅ Kết nối PostgreSQL thành công!\n{msg}");
        }
        else
        {
            if (!silent) WriteLog($"❌ Lỗi kết nối PostgreSQL: {msg}");
        }

        IsTestingDb = false;
    }

    public async Task EnsureTablesAsync()
    {
        if (SelectedReport == null)
        {
            WriteLog("⚠️ Vui lòng chọn biểu mẫu báo cáo để khởi tạo bảng!");
            return;
        }

        if (_session == null || !_session.IsAuthenticated)
        {
            WriteLog("⚠️ Vui lòng đăng nhập hệ thống để đọc cấu trúc bảng từ API!");
            return;
        }

        SyncDbConfig();
        var tableName = DatabaseService.NormalizeTableName(SelectedReport.ObjCode);
        WriteLog($"🔍 Đang đọc cấu trúc bảng từ API VSR cho biểu mẫu [{SelectedReport.ObjCode} - {SelectedReport.ObjName}]...");

        var columns = await _apiService.GetReportColumnDefinitionsAsync(_session, SelectedReport.ObjId);
        var colSummary = string.Join(", ", columns.Select(c => $"{c.ColumnName} ({c.HeaderName})"));
        WriteLog($"📋 Phát hiện {columns.Count} cột dữ liệu từ API: {colSummary}");

        WriteLog($"🛠️ Đang khởi tạo bảng [{_dbConfig.Schema}.\"{tableName}\"] và [backup_logs] trong PostgreSQL...");

        var (ok, msg) = await _dbService.EnsureSchemaAndTableAsync(_dbConfig, tableName, columns);
        if (ok)
        {
            WriteLog($"✅ {msg}");
        }
        else
        {
            WriteLog($"❌ {msg}");
        }
    }

    #endregion

    #region Backup Engine

    public List<string> GeneratePeriods()
    {
        var periods = new List<string>();

        if (IsMonthType)
        {
            var startM = Math.Min(MonthFrom, MonthTo);
            var endM = Math.Max(MonthFrom, MonthTo);
            for (int m = startM; m <= endM; m++)
            {
                periods.Add($"{MonthYear}{m:D2}");
            }
        }
        else if (IsQuarterType)
        {
            var startQ = Math.Min(QuarterFrom, QuarterTo);
            var endQ = Math.Max(QuarterFrom, QuarterTo);
            for (int q = startQ; q <= endQ; q++)
            {
                periods.Add($"{QuarterYear}{q}");
            }
        }
        else if (Is9MonthType)
        {
            var startY = Math.Min(YearFrom, YearTo);
            var endY = Math.Max(YearFrom, YearTo);
            for (int y = startY; y <= endY; y++)
            {
                periods.Add($"{y}0009");
            }
        }
        else if (IsYearType)
        {
            var startY = Math.Min(YearFrom, YearTo);
            var endY = Math.Max(YearFrom, YearTo);
            for (int y = startY; y <= endY; y++)
            {
                periods.Add($"{y}");
            }
        }
        else if (IsHalfYearType)
        {
            var code = SelectedHalfYearOption.Contains("cuối") ? "12" : "06";
            periods.Add($"{HalfYearYear}{code}");
        }
        else if (IsWeekType)
        {
            var startW = Math.Min(WeekFrom, WeekTo);
            var endW = Math.Max(WeekFrom, WeekTo);
            for (int w = startW; w <= endW; w++)
            {
                // IOC lưu kỳ tuần theo yyyy0ww: tuần 01/2026 = 2026001,
                // tuần 32/2026 = 2026032. Dạng yyyyww bị hiểu nhầm là kỳ tháng.
                periods.Add($"{WeekYear}0{w:D2}");
            }
        }
        else if (IsDayType)
        {
            var cur = DateFrom.Date;
            var end = DateTo.Date;
            while (cur <= end)
            {
                periods.Add(cur.ToString("yyyyMMdd"));
                cur = cur.AddDays(1);
            }
        }

        return periods;
    }

    public async Task StartBackupAsync()
    {
        if (IsRunning) return;
        if (!CanStartExecution)
        {
            WriteLog("⚠️ Vui lòng chọn biểu mẫu, đơn vị giao và đợi tải xong danh sách đơn vị.");
            return;
        }
        if (_session == null || !_session.IsAuthenticated)
        {
            WriteLog("❌ Chưa đăng nhập vào hệ thống IOC Hà Tĩnh!");
            return;
        }

        if (SelectedReport == null)
        {
            WriteLog("⚠️ Vui lòng chọn biểu mẫu báo cáo!");
            return;
        }

        var selectedUnits = _allOrgs.Where(o => o.IsSelected).ToList();
        if (selectedUnits.Count == 0)
        {
            WriteLog("⚠️ Vui lòng chọn ít nhất 1 đơn vị!");
            return;
        }

        var periods = GeneratePeriods();
        if (periods.Count == 0)
        {
            WriteLog("⚠️ Không có chu kỳ nào được chọn trong khoảng thời gian!");
            return;
        }

        var assignOrgId = Recipients.SelectedAssignOrg!.OrgId;
        IsRunning = true;
        IsStopping = false;
        _cts = new CancellationTokenSource();

        CurrentStep = 0;
        TotalSteps = selectedUnits.Count * periods.Count;
        ProgressPercentage = 0;
        TotalIndicators = 0;
        TotalInsertedOrUpdated = 0;
        TotalFailed = 0;

        WriteLog($"🚀 BẮT ĐẦU TIẾN TRÌNH SAO LƯU: Biểu mẫu={SelectedReport.ObjName} ({SelectedReport.ObjCode}), {selectedUnits.Count} đơn vị, {periods.Count} chu kỳ (Tổng {TotalSteps} tác vụ)");

        try
        {
            SyncDbConfig();
    
            // 1. Read column structure from API VSR and Ensure Table exists
            var tableName = DatabaseService.NormalizeTableName(SelectedReport.ObjCode);
            WriteLog($"🔍 Đang đọc cấu trúc cột biểu mẫu từ API VSR: [{SelectedReport.ObjCode}]...");
            var columns = await _apiService.GetReportColumnDefinitionsAsync(_session, SelectedReport.ObjId);
            var (tableOk, tableMsg) = await _dbService.EnsureSchemaAndTableAsync(_dbConfig, tableName, columns);
            if (!tableOk)
            {
                WriteLog($"❌ {tableMsg}");
                return;
            }
            WriteLog($"✅ {tableMsg}");

            foreach (var period in periods)
            {
                // Pre-fetch report submission date map and status map for this period from API FNC006_S200
                var statusInfoMap = await _apiService.GetUnitsReportStatusInfoMapAsync(_session, SelectedReport.ObjId, period, assignOrgId);

                // Tra cứu ngày giờ cập nhật chính thức (UPDATE_DATE) từ API FNC002_S08 cho chu kỳ này
                var fnc002UpdateDate = await _apiService.GetReportUpdateDateFromFNC002Async(_session, SelectedReport.ObjId, period, assignOrgId);

                foreach (var unit in selectedUnits)
                {
                    if (_cts.Token.IsCancellationRequested)
                    {
                        WriteLog("⏹️ Đã dừng tiến trình sao lưu theo yêu cầu của người dùng.");
                        break;
                    }

                    CurrentStep++;
                    ProgressPercentage = Math.Round((double)CurrentStep / TotalSteps * 100, 1);
                    ProgressText = $"Đang xử lý [{CurrentStep}/{TotalSteps}] ({ProgressPercentage}%): {unit.OrgName} - Kỳ {period}";

                    var taskStart = DateTime.Now;

                    // 1. Check if we have known API update date and report status
                    string? knownApiDate = null;
                    int reportStatusCode = 1; // Mặc định: 1 (Đang nhập liệu, tổng hợp / Báo cáo cần đính chính / Bị từ chối)
                    ApiService.UnitReportStatusInfo? statusInfo = null;

                    if (statusInfoMap.TryGetValue(unit.OrgId, out var si1)) statusInfo = si1;
                    else if (statusInfoMap.TryGetValue(unit.OrgCode, out var si2)) statusInfo = si2;
                    else if (statusInfoMap.TryGetValue(unit.OrgName, out var si3)) statusInfo = si3;

                    if (statusInfo != null)
                    {
                        knownApiDate = statusInfo.UpdateDate;
                        reportStatusCode = statusInfo.StatusCode;
                    }

                    // Nếu knownApiDate chỉ có ngày hoặc trống, và FNC002_S08 có UPDATE_DATE đầy đủ ngày giờ, ưu tiên dùng UPDATE_DATE
                    if (!string.IsNullOrWhiteSpace(fnc002UpdateDate))
                    {
                        if (string.IsNullOrWhiteSpace(knownApiDate) || !knownApiDate.Contains(":"))
                        {
                            knownApiDate = fnc002UpdateDate;
                        }
                    }

                    string statusDesc = reportStatusCode switch
                    {
                        0 => "0 - Đã giao",
                        1 => "1 - Đang nhập liệu/đính chính/từ chối",
                        2 => "2 - Đã trình lãnh đạo",
                        3 => "3 - Đã gửi/Đã duyệt",
                        _ => $"{reportStatusCode}"
                    };

                    // 2. Check existing update date in DB
                    var existingDbDate = await _dbService.GetExistingReportUpdateDateAsync(_dbConfig, tableName, unit.OrgCode, period);

                    if (!string.IsNullOrWhiteSpace(existingDbDate) && !string.IsNullOrWhiteSpace(knownApiDate) &&
                        string.Equals(existingDbDate.Trim(), knownApiDate.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        var skipMsg = $"Báo cáo không có thay đổi (Ngày cập nhật trong DB đã là: {existingDbDate}, Trạng thái: {statusDesc})";
                        WriteLog($"[{CurrentStep}/{TotalSteps}] ⏭️ Bỏ qua: {unit.OrgName} - Kỳ {period}: {skipMsg}");

                        var logItem = new BackupLogItem
                        {
                            ReportCode = SelectedReport.ObjCode,
                            OrgCode = unit.OrgCode,
                            OrgName = unit.OrgName,
                            Period = period,
                            TotalRows = 0,
                            InsertedRows = 0,
                            UpdatedRows = 0,
                            Status = "SKIPPED",
                            Message = skipMsg,
                            DurationSeconds = 0
                        };
                        BackupLogs.Insert(0, logItem);
                        await _dbService.InsertBackupLogAsync(_dbConfig, logItem, taskStart);
                        continue;
                    }

                    WriteLog($"[{CurrentStep}/{TotalSteps}] 📥 Đang đọc dữ liệu từ IOC: Đơn vị={unit.OrgName} ({unit.OrgCode}), Kỳ={period} [Trạng thái: {statusDesc}]...");

                    var (rows, error, reportUpdateDate) = await _apiService.FetchReportDataRowsAsync(
                        _session,
                        SelectedReport.ObjId,
                        unit.OrgId,
                        unit.OrgCode,
                        unit.OrgName,
                        period,
                        SelectedPeriodType,
                        SelectedReport.ObjCode,
                        SelectedReport.ObjName,
                        columns,
                        knownApiDate,
                        reportStatusCode
                    );

                    var duration = Math.Round((DateTime.Now - taskStart).TotalSeconds, 2);

                    if (!string.IsNullOrWhiteSpace(error) || rows.Count == 0)
                    {
                        var status = string.IsNullOrWhiteSpace(error) ? "Không có dữ liệu" : $"Lỗi: {error}";
                        WriteLog($"  ⚠️ {status} ({duration}s)");

                        var logItem = new BackupLogItem
                        {
                            ReportCode = SelectedReport.ObjCode,
                            OrgCode = unit.OrgCode,
                            OrgName = unit.OrgName,
                            Period = period,
                            TotalRows = 0,
                            InsertedRows = 0,
                            UpdatedRows = 0,
                            Status = string.IsNullOrWhiteSpace(error) ? "WARNING" : "FAILED",
                            Message = status,
                            DurationSeconds = duration
                        };
                        BackupLogs.Insert(0, logItem);
                        await _dbService.InsertBackupLogAsync(_dbConfig, logItem, taskStart);
                        TotalFailed++;
                        continue;
                    }

                    // Check again if update date from P105 matches existing DB date
                    if (!string.IsNullOrWhiteSpace(existingDbDate) && !string.IsNullOrWhiteSpace(reportUpdateDate) &&
                        string.Equals(existingDbDate.Trim(), reportUpdateDate.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        var skipMsg = $"Ngày cập nhật báo cáo không đổi ({existingDbDate}, Trạng thái: {statusDesc})";
                        WriteLog($"  ⏭️ Bỏ qua cập nhật: {skipMsg} ({duration}s)");

                        var logItem = new BackupLogItem
                        {
                            ReportCode = SelectedReport.ObjCode,
                            OrgCode = unit.OrgCode,
                            OrgName = unit.OrgName,
                            Period = period,
                            TotalRows = rows.Count,
                            InsertedRows = 0,
                            UpdatedRows = 0,
                            Status = "SKIPPED",
                            Message = skipMsg,
                            DurationSeconds = duration
                        };
                        BackupLogs.Insert(0, logItem);
                        await _dbService.InsertBackupLogAsync(_dbConfig, logItem, taskStart);
                        continue;
                    }

                    WriteLog($"  ✅ Đọc thành công {rows.Count} chỉ tiêu (Ngày CN: {reportUpdateDate}, Trạng thái: {statusDesc}). Đang lưu vào bảng [{_dbConfig.Schema}.\"{tableName}\"]...");

                    var (total, affected, upsertError) = await _dbService.UpsertReportDataBatchAsync(_dbConfig, tableName, rows, columns);
                    duration = Math.Round((DateTime.Now - taskStart).TotalSeconds, 2);

                    if (string.IsNullOrWhiteSpace(upsertError))
                    {
                        var msg = $"Đã lưu {rows.Count} chỉ tiêu thành công (Ngày CN: {reportUpdateDate}, Trạng thái: {statusDesc})";
                        WriteLog($"  💾 {msg} ({duration}s)");
                        TotalIndicators += rows.Count;
                        TotalInsertedOrUpdated += rows.Count;

                        var logItem = new BackupLogItem
                        {
                            ReportCode = SelectedReport.ObjCode,
                            OrgCode = unit.OrgCode,
                            OrgName = unit.OrgName,
                            Period = period,
                            TotalRows = rows.Count,
                            InsertedRows = affected,
                            UpdatedRows = 0,
                            Status = "SUCCESS",
                            Message = msg,
                            DurationSeconds = duration
                        };
                        BackupLogs.Insert(0, logItem);
                        await _dbService.InsertBackupLogAsync(_dbConfig, logItem, taskStart);
                    }
                    else
                    {
                        WriteLog($"  ❌ Ghi DB thất bại: {upsertError} ({duration}s)");
                        TotalFailed++;

                        var logItem = new BackupLogItem
                        {
                            ReportCode = SelectedReport.ObjCode,
                            OrgCode = unit.OrgCode,
                            OrgName = unit.OrgName,
                            Period = period,
                            TotalRows = rows.Count,
                            InsertedRows = 0,
                            UpdatedRows = 0,
                            Status = "FAILED",
                            Message = upsertError,
                            DurationSeconds = duration
                        };
                        BackupLogs.Insert(0, logItem);
                        await _dbService.InsertBackupLogAsync(_dbConfig, logItem, taskStart);
                    }

                    // Delay slightly to prevent flooding IOC
                    await Task.Delay(150, _cts.Token);
                }

                if (_cts.Token.IsCancellationRequested) break;
            }

            WriteLog($"🏁 HOÀN TẤT SAO LƯU: Tổng chỉ tiêu đã lưu/cập nhật = {TotalInsertedOrUpdated}, Thất bại = {TotalFailed}");
            ProgressText = "Hoàn thành sao lưu dữ liệu!";
        }
        catch (OperationCanceledException)
        {
            WriteLog("⏹️ Tiến trình sao lưu đã được dừng bởi người dùng.");
            ProgressText = "Đã dừng";
        }
        catch (Exception ex)
        {
            WriteLog($"❌ Lỗi ngoại lệ trong quá trình sao lưu: {ex.Message}");
            ProgressText = "Lỗi sao lưu";
        }
        finally
        {
            IsRunning = false;
            IsStopping = false;
            _cts?.Dispose();
            _cts = null;
        }
    }

    public void StopBackup()
    {
        if (_cts != null && !_cts.IsCancellationRequested)
        {
            IsStopping = true;
            ProgressText = "Đang dừng...";
            WriteLog("⏳ Đang gửi tín hiệu dừng tiến trình...");
            _cts.Cancel();
        }
    }

    public void ClearLogs()
    {
        LogText = string.Empty;
        BackupLogs.Clear();
    }

    public void WriteLog(string message)
    {
        var time = DateTime.Now.ToString("HH:mm:ss");
        LogText += $"[{time}] {message}\n";
    }

    #endregion
}
