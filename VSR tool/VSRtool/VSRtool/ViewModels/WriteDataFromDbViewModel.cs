using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using VSRtool.Models;
using VSRtool.Services;

namespace VSRtool.ViewModels;

public class WriteDataFromDbViewModel : ViewModelBase
{
    private readonly ApiService _apiService;
    private readonly AuthService _authService;
    private readonly DatabaseService _dbService;

    private AuthSession? _session;
    private bool _isSettingSharedData;
    private DbConfig _dbConfig;
    private CancellationTokenSource? _cts;
    private readonly object _logLock = new();

    #region Backing Fields - Database Connection

    private string _dbHost = "10.43.30.71";
    private int _dbPort = 5432;
    private string _dbName = "Environment";
    private string _dbUser = "postgres";
    private string _dbPassword = "admin@123";
    private string _dbSchema = "vsr";
    private string _dbStatusMessage = "Chưa kiểm tra kết nối";
    private bool _isDbConnected = false;
    private bool _isTestingDb = false;

    #endregion

    #region Backing Fields - Report Selection

    private ObservableCollection<ReportItem> _reports = new();
    private ReportItem? _selectedReport;

    #endregion

    #region Backing Fields - Organization Selection

    private List<OrgItem> _allOrgs = new();
    private ObservableCollection<OrgItem> _organizations = new();
    private string _searchOrgText = string.Empty;

    #endregion

    #region Backing Fields - Period Range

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

    // Workflow Checkboxes
    private bool _isWriteData = true;
    private bool _isBasedOnReportStatus = true;
    private bool _isSendNotification = false;
    private bool _isDeleteNotification = true;
    private string _leaderOpinion = "Kính trình lãnh đạo xem xét và phê duyệt số liệu báo cáo.";

    // Multi-threading
    private int _threadCount = 3;

    #endregion

    #region Backing Fields - Execution & Progress

    private bool _isRunning = false;
    private bool _isStopping = false;

    private int _currentStep = 0;
    private int _totalSteps = 0;
    private double _progressPercentage = 0;
    private string _progressText = "Sẵn sàng";

    private int _totalTasks = 0;
    private int _totalSuccess = 0;
    private int _totalFailed = 0;
    private int _totalSkipped = 0;

    private string _consoleLogText = string.Empty;

    #endregion

    public WriteDataFromDbViewModel(ApiService apiService, AuthService? authService = null, DatabaseService? dbService = null)
    {
        _apiService = apiService;
        Recipients = new ReportRecipientSelection(apiService, ReplaceRecipients, WriteLog);
        Recipients.PropertyChanged += (_, _) => OnPropertyChanged(nameof(CanStartExecution));
        _authService = authService ?? new AuthService();
        _dbService = dbService ?? new DatabaseService();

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

    #region Properties - Database Connection

    public string DbHost { get => _dbHost; set => SetProperty(ref _dbHost, value); }
    public int DbPort { get => _dbPort; set => SetProperty(ref _dbPort, value); }
    public string DbName { get => _dbName; set => SetProperty(ref _dbName, value); }
    public string DbUser { get => _dbUser; set => SetProperty(ref _dbUser, value); }
    public string DbPassword { get => _dbPassword; set => SetProperty(ref _dbPassword, value); }
    public string DbSchema { get => _dbSchema; set => SetProperty(ref _dbSchema, value); }

    public string DbStatusMessage { get => _dbStatusMessage; set => SetProperty(ref _dbStatusMessage, value); }
    public bool IsDbConnected { get => _isDbConnected; set => SetProperty(ref _isDbConnected, value); }
    public bool IsTestingDb { get => _isTestingDb; set => SetProperty(ref _isTestingDb, value); }

    #endregion

    #region Properties - Report Selection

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

    #endregion

    #region Properties - Organization Selection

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

    public int SelectedUnitsCount => _allOrgs.Count(o => o.IsSelected);
    public int TotalUnitsCount => _allOrgs.Count;

    #endregion

    #region Properties - Period Range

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
                OnPropertyChanged(nameof(IsMonthly));
                OnPropertyChanged(nameof(IsQuarterly));
                OnPropertyChanged(nameof(IsYearly));
                OnPropertyChanged(nameof(IsHalfYearly));
                OnPropertyChanged(nameof(IsWeekly));
                OnPropertyChanged(nameof(IsDaily));
            }
        }
    }

    public bool IsMonthType => SelectedPeriodType == "Báo cáo tháng" || SelectedPeriodType == "2 Tháng";
    public bool IsQuarterType => SelectedPeriodType == "Báo cáo quý";
    public bool IsYearType => SelectedPeriodType == "Báo cáo năm" || SelectedPeriodType == "9 Tháng";
    public bool IsHalfYearType => SelectedPeriodType == "Báo cáo 6 tháng";
    public bool IsWeekType => SelectedPeriodType == "Báo cáo tuần";
    public bool IsDayType => SelectedPeriodType == "Báo cáo ngày" || SelectedPeriodType == "Đột xuất";

    public bool IsMonthly => IsMonthType;
    public bool IsQuarterly => IsQuarterType;
    public bool IsYearly => IsYearType;
    public bool IsHalfYearly => IsHalfYearType;
    public bool IsWeekly => IsWeekType;
    public bool IsDaily => IsDayType;

    // Monthly
    public int MonthYear { get => _monthYear; set => SetProperty(ref _monthYear, value); }
    public int MonthFrom { get => _monthFrom; set => SetProperty(ref _monthFrom, Math.Max(1, Math.Min(12, value))); }
    public int MonthTo { get => _monthTo; set => SetProperty(ref _monthTo, Math.Max(1, Math.Min(12, value))); }

    // Quarterly
    public int QuarterYear { get => _quarterYear; set => SetProperty(ref _quarterYear, value); }
    public int QuarterFrom { get => _quarterFrom; set => SetProperty(ref _quarterFrom, Math.Max(1, Math.Min(4, value))); }
    public int QuarterTo { get => _quarterTo; set => SetProperty(ref _quarterTo, Math.Max(1, Math.Min(4, value))); }

    // Yearly
    public int YearFrom { get => _yearFrom; set => SetProperty(ref _yearFrom, value); }
    public int YearTo { get => _yearTo; set => SetProperty(ref _yearTo, value); }

    // 6 Months
    public string SelectedHalfYearOption { get => _selectedHalfYearOption; set => SetProperty(ref _selectedHalfYearOption, value); }
    public int HalfYearYear { get => _halfYearYear; set => SetProperty(ref _halfYearYear, value); }

    // Weekly
    public int WeekYear { get => _weekYear; set => SetProperty(ref _weekYear, value); }
    public int WeekFrom { get => _weekFrom; set => SetProperty(ref _weekFrom, value); }
    public int WeekTo { get => _weekTo; set => SetProperty(ref _weekTo, value); }

    // Daily
    public DateTimeOffset DateFrom { get => _dateFrom; set => SetProperty(ref _dateFrom, value); }
    public DateTimeOffset DateTo { get => _dateTo; set => SetProperty(ref _dateTo, value); }

    // Workflow Checkboxes
    public bool IsWriteData { get => _isWriteData; set => SetProperty(ref _isWriteData, value); }

    public bool IsBasedOnReportStatus
    {
        get => _isBasedOnReportStatus;
        set => SetProperty(ref _isBasedOnReportStatus, value);
    }

    public bool IsSendNotification { get => _isSendNotification; set => SetProperty(ref _isSendNotification, value); }
    public bool IsDeleteNotification { get => _isDeleteNotification; set => SetProperty(ref _isDeleteNotification, value); }
    public string LeaderOpinion { get => _leaderOpinion; set => SetProperty(ref _leaderOpinion, value); }

    public int ThreadCount
    {
        get => _threadCount;
        set => SetProperty(ref _threadCount, Math.Max(1, Math.Min(20, value)));
    }

    #endregion

    #region Properties - Execution & Progress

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

    public int TotalTasks { get => _totalTasks; set => SetProperty(ref _totalTasks, value); }
    public int TotalSuccess { get => _totalSuccess; set => SetProperty(ref _totalSuccess, value); }
    public int TotalFailed { get => _totalFailed; set => SetProperty(ref _totalFailed, value); }
    public int TotalSkipped { get => _totalSkipped; set => SetProperty(ref _totalSkipped, value); }

    public string LogText { get => _consoleLogText; set => SetProperty(ref _consoleLogText, value); }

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
    }

    private void OnOrgPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(OrgItem.IsSelected))
        {
            OnPropertyChanged(nameof(SelectedUnitsCount));
        }
    }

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

    #endregion

    #region Unit Actions & Filtering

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

    public void InvertSelection()
    {
        foreach (var org in _organizations)
        {
            org.IsSelected = !org.IsSelected;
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
            var filter = _searchOrgText.Trim().ToLowerInvariant();
            var filtered = _allOrgs.Where(o =>
                (!string.IsNullOrEmpty(o.OrgCode) && o.OrgCode.ToLowerInvariant().Contains(filter)) ||
                (!string.IsNullOrEmpty(o.OrgName) && o.OrgName.ToLowerInvariant().Contains(filter))
            ).ToList();
            Organizations = new ObservableCollection<OrgItem>(filtered);
        }
    }

    #endregion

    #region Database Connection Actions

    public async Task TestDbConnectionAsync(bool silent = false)
    {
        if (IsTestingDb) return;
        IsTestingDb = true;
        DbStatusMessage = "Đang kiểm tra kết nối...";

        _dbConfig.Host = DbHost.Trim();
        _dbConfig.Port = DbPort;
        _dbConfig.Database = DbName.Trim();
        _dbUser = string.IsNullOrWhiteSpace(DbUser) ? "postgres" : DbUser.Trim();
        _dbConfig.Username = _dbUser;
        _dbConfig.Password = DbPassword;
        _dbConfig.Schema = string.IsNullOrWhiteSpace(DbSchema) ? "vsr" : DbSchema.Trim();

        var (ok, msg) = await _dbService.TestConnectionAsync(_dbConfig);
        IsDbConnected = ok;
        DbStatusMessage = msg;

        if (!silent)
        {
            if (ok)
            {
                WriteLog($"✅ {msg}");
                _dbConfig.Save();
            }
            else
            {
                WriteLog($"❌ {msg}");
            }
        }

        IsTestingDb = false;
    }

    #endregion

    #region Execution Methods

    public Task StartExecutionAsync() => StartWriteDbAsync();

    /// <summary>
    /// Ghi dữ liệu từ DB vào Báo cáo (IOC) và xử lý luồng công việc:
    /// Ghi dữ liệu -> Trình lãnh đạo -> Gửi báo cáo -> Xóa thông báo
    /// </summary>
    public async Task StartWriteDbAsync()
    {
        if (IsRunning) return;
        if (!CanStartExecution)
        {
            WriteLog("⚠️ Vui lòng chọn biểu mẫu, đơn vị giao và đợi tải xong danh sách đơn vị.");
            return;
        }

        if (_session == null || !_session.IsAuthenticated)
        {
            WriteLog("❌ Phiên làm việc chưa xác thực. Vui lòng đăng nhập lại!");
            return;
        }

        if (SelectedReport == null)
        {
            WriteLog("⚠️ Vui lòng chọn biểu mẫu báo cáo cần ghi dữ liệu!");
            return;
        }

        var selectedUnits = _allOrgs.Where(o => o.IsSelected).ToList();
        if (selectedUnits.Count == 0)
        {
            WriteLog("⚠️ Vui lòng chọn ít nhất một đơn vị để ghi dữ liệu!");
            return;
        }

        var periods = GeneratePeriods();
        if (periods.Count == 0)
        {
            WriteLog("⚠️ Vui lòng chọn ít nhất một chu kỳ hợp lệ!");
            return;
        }

        var assignOrgId = Recipients.SelectedAssignOrg!.OrgId;
        IsRunning = true;
        IsStopping = false;
        _cts = new CancellationTokenSource();
        var token = _cts.Token;

        CurrentStep = 0;
        TotalSteps = selectedUnits.Count * periods.Count;
        TotalTasks = TotalSteps;
        ProgressPercentage = 0;
        TotalSuccess = 0;
        TotalFailed = 0;
        TotalSkipped = 0;

        WriteLog("================================================================================");
        WriteLog($"🚀 BẮT ĐẦU XỬ LÝ TIẾN TRÌNH: [{SelectedReport.ObjCode}] {SelectedReport.ObjName}");
        WriteLog($"   Đơn vị: {selectedUnits.Count} • Số kỳ: {periods.Count} • Số luồng: {ThreadCount}");
        WriteLog($"   Tùy chọn: Ghi dữ liệu=[{IsWriteData}], Dựa vào trạng thái=[{IsBasedOnReportStatus}], Xóa thông báo=[{IsDeleteNotification}]");
        WriteLog("================================================================================");

        try
        {
            if (IsWriteData)
            {
                _dbConfig.Host = DbHost.Trim();
                _dbConfig.Port = DbPort;
                _dbConfig.Database = DbName.Trim();
                _dbConfig.Username = DbUser.Trim();
                _dbConfig.Password = DbPassword;
                _dbConfig.Schema = string.IsNullOrWhiteSpace(DbSchema) ? "vsr" : DbSchema.Trim();
                _dbConfig.Save();
    
                var (connOk, connMsg) = await _dbService.TestConnectionAsync(_dbConfig);
                if (!connOk)
                {
                    WriteLog($"❌ Không thể kết nối cơ sở dữ liệu: {connMsg}");
                    return;
                }
            }

            var tableName = DatabaseService.NormalizeTableName(SelectedReport.ObjCode);

            // 1. Get column definitions
            var columns = await _apiService.GetReportColumnDefinitionsAsync(_session, SelectedReport.ObjId);

            // 2. Call FNC003_P03 to get ATTR_ID, TOP_IND_ID, SUBMIT_TYPE
            var p03Payload = new RestServicePayload
            {
                Func = "ajaxCALL_SP_O",
                Params = new List<object?> { "FNC003_P03", SelectedReport.ObjId, 0 },
                Fcode = "FNC003",
                Uuid = _session.Uuid
            };
            var p03Rows = await _apiService.ExecuteQueryDirectAsync(_session, p03Payload);
            string attrId = "";
            string topIndId = "";
            string submitType = "";
            if (p03Rows != null && p03Rows.Count > 0)
            {
                var row0 = p03Rows[0];
                attrId = row0.TryGetProperty("ATTR_ID", out var a) ? a.ToString() : "";
                topIndId = row0.TryGetProperty("IND_ID", out var ti) ? ti.ToString() : "";
                submitType = row0.TryGetProperty("SUBMIT_TYPE", out var st) ? st.ToString() : "";
            }

            if (string.IsNullOrWhiteSpace(submitType) || submitType == "0")
            {
                submitType = SelectedReport.SubmitType;
            }

            if (string.IsNullOrWhiteSpace(topIndId) && IsWriteData)
            {
                WriteLog($"⚠️ Biểu mẫu [{SelectedReport.ObjCode}]: Không lấy được cấu trúc TOP_IND_ID trên IOC.");
                TotalFailed = TotalSteps;
                return;
            }

            // Tải danh bạ tài khoản các đơn vị phục vụ xóa thông báo (nếu bật)
            var unitAccounts = IsDeleteNotification ? AuthService.LoadAccountsDictionary() : new();

            int threads = Math.Max(1, Math.Min(20, ThreadCount));
            using var semaphore = new SemaphoreSlim(threads, threads);

            var unitTasks = selectedUnits.Select(async unit =>
            {
                await semaphore.WaitAsync(token);
                try
                {
                    if (token.IsCancellationRequested) return;
                    await ProcessSingleUnitAsync(unit, periods, tableName, columns, attrId, topIndId, submitType, unitAccounts, assignOrgId, token);
                }
                catch (OperationCanceledException) { }
                catch (Exception ex)
                {
                    WriteLog($"❌ [{unit.OrgCode}] Lỗi ngoại lệ: {ex.Message}");
                }
                finally
                {
                    semaphore.Release();
                }
            });

            await Task.WhenAll(unitTasks);

            WriteLog("================================================================================");
            WriteLog($"🏁 HOÀN TẤT TIẾN TRÌNH: Đã xử lý {selectedUnits.Count} đơn vị ({periods.Count} kỳ) • Thành công = {TotalSuccess}, Bỏ qua = {TotalSkipped}, Thất bại = {TotalFailed}");
            WriteLog("================================================================================");
            ProgressText = "Hoàn tất";
        }
        catch (OperationCanceledException)
        {
            WriteLog("⏹️ Tiến trình đã dừng theo yêu cầu của người dùng.");
        }
        catch (Exception ex)
        {
            WriteLog($"❌ Lỗi nghiêm trọng: {ex.Message}");
        }
        finally
        {
            IsRunning = false;
            IsStopping = false;
        }
    }

    /// <summary>
    /// Xử lý quy trình cho từng đơn vị dựa trên trạng thái báo cáo lưu trong CSDL:
    /// - Loại 0: Bỏ qua luôn
    /// - Loại 1: Ghi dữ liệu vào báo cáo, xóa Thông báo đã giao
    /// - Loại 2: Ghi dữ liệu vào báo cáo, Trình lãnh đạo, xóa Thông báo đã giao
    /// - Loại 3: Ghi dữ liệu vào báo cáo, Trình lãnh đạo, Gửi báo cáo, xóa Thông báo đã giao và đã trình
    /// </summary>
    private async Task ProcessSingleUnitAsync(
        OrgItem unit,
        List<PeriodExecutionInfo> periods,
        string tableName,
        List<ReportColumnDefinition> columns,
        string attrId,
        string topIndId,
        string submitType,
        Dictionary<string, UnitAccount> unitAccounts,
        string assignOrgId,
        CancellationToken token)
    {
        if (_session == null || SelectedReport == null) return;

        var submitGrantIds = new List<string>();
        var sendGrantIds = new List<string>();
        int assignedNotifDeleteCount = 0;
        int submitNotifDeleteCount = 0;

        // ================================================================================
        // BƯỚC 1: ĐỌC DỮ LIỆU TỪ DB VÀ XỬ LÝ THEO TRẠNG THÁI CHO TỪNG KỲ
        // ================================================================================
        foreach (var period in periods)
        {
            if (token.IsCancellationRequested) return;

            int step = Interlocked.Increment(ref _currentStep);
            double pct = Math.Round((double)step / TotalSteps * 100, 1);
            ProgressPercentage = pct;
            ProgressText = $"[{step}/{TotalSteps}] Đơn vị: {unit.OrgCode} • Kỳ: {period.DisplayLabel}";

            var normPeriod = ApiService.NormalizePeriodForIoc(period.PeriodId);
            var resolvedSubmitType = submitType;
            if (string.IsNullOrWhiteSpace(resolvedSubmitType) || resolvedSubmitType == "0")
            {
                resolvedSubmitType = ApiService.ResolveSubmitTypeStatic(SelectedReport.PeriodTypeName, normPeriod);
            }

            var taskStart = DateTime.Now;
            WriteLog($"[{step}/{TotalSteps}] 🏢 [{unit.OrgCode}] {unit.OrgName} • Kỳ={period.DisplayLabel}: Đang kiểm tra dữ liệu DB...");

            // 1. Đọc dữ liệu từ DB
            var dbRows = await _dbService.GetReportRowsFromDbAsync(_dbConfig, tableName, unit.OrgCode, period.PeriodId, unit.OrgId);
            if (dbRows == null || dbRows.Count == 0)
            {
                WriteLog($"  ⏭️ [{unit.OrgCode}] Không tìm thấy dữ liệu trong DB bảng \"{tableName}\" (Kỳ: {period.PeriodId}) -> BỎ QUA kỳ {period.DisplayLabel}.");
                Interlocked.Increment(ref _totalSkipped);
                continue;
            }

            // 2. Xác định trạng thái báo cáo từ DB (cột trang_thai_bao_cao)
            int reportStatus = 1; // Mặc định 1: Đang nhập liệu
            if (dbRows[0].TryGetValue("trang_thai_bao_cao", out var stVal) && stVal != null)
            {
                if (int.TryParse(stVal.ToString(), out var parsedSt))
                {
                    reportStatus = parsedSt;
                }
            }

            string statusName = reportStatus switch
            {
                0 => "0 - Đã giao",
                1 => "1 - Đang nhập liệu, tổng hợp / Báo cáo cần đính chính / Bị từ chối",
                2 => "2 - Đã trình lãnh đạo",
                3 => "3 - Đã gửi, Đã duyệt",
                _ => $"{reportStatus}"
            };

            // 3. Quy tắc điều hướng theo trạng thái báo cáo (nếu có tích nút Dựa vào Trạng thái báo cáo)
            if (IsBasedOnReportStatus)
            {
                // Loại 0: Đã giao --> Bỏ qua luôn
                if (reportStatus == 0)
                {
                    WriteLog($"  ⏭️ [{unit.OrgCode}] Báo cáo thuộc trạng thái [{statusName}] -> BỎ QUA LUÔN kỳ {period.DisplayLabel} theo quy tắc trạng thái.");
                    Interlocked.Increment(ref _totalSkipped);
                    continue;
                }
            }

            bool periodWriteOk = true;

            // 4. Ghi dữ liệu vào báo cáo IOC (nếu có tích Ghi dữ liệu)
            if (IsWriteData)
            {
                WriteLog($"  📥 [{unit.OrgCode}] Trạng thái báo cáo: [{statusName}]. Đang chuẩn bị ghi dữ liệu IOC...");

                // Map chỉ tiêu IOC
                var preTimeId = ApiService.CalculatePreTimeIdStatic(normPeriod, resolvedSubmitType);
                var paramStr105 = $"{_session.TenantId}${SelectedReport.ObjId}${attrId}${topIndId}${unit.OrgId}${normPeriod}${resolvedSubmitType}${preTimeId}";
                var p105Payload = new RestServicePayload
                {
                    Func = "ajaxCALL_SP_O",
                    Params = new List<object?> { "FNC003_P105", paramStr105, 0 },
                    Fcode = "FNC003",
                    Uuid = _session.Uuid
                };
                var iocRows = await _apiService.ExecuteQueryDirectAsync(_session, p105Payload);

                var iocMapByCode = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
                var iocMapById = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
                if (iocRows != null)
                {
                    foreach (var r in iocRows)
                    {
                        if (r.TryGetProperty("IND_CODE", out var cProp))
                        {
                            var cStr = cProp.GetString()?.Trim();
                            if (!string.IsNullOrWhiteSpace(cStr)) iocMapByCode[cStr] = r;
                        }
                        if (r.TryGetProperty("IND_ID", out var idProp))
                        {
                            var idStr = idProp.ToString();
                            if (!string.IsNullOrWhiteSpace(idStr)) iocMapById[idStr] = r;
                        }
                    }
                }

                var objSave = new List<object>();
                foreach (var dbRow in dbRows)
                {
                    string indCode = dbRow.TryGetValue("ma_chi_tieu", out var cVal) && cVal != null ? cVal.ToString()?.Trim() ?? "" : "";
                    string indId = dbRow.TryGetValue("id", out var idVal) && idVal != null ? idVal.ToString()?.Trim() ?? "" : "";

                    JsonElement targetIocRow = default;
                    bool foundIoc = false;
                    if (!string.IsNullOrWhiteSpace(indCode) && iocMapByCode.TryGetValue(indCode, out targetIocRow))
                    {
                        foundIoc = true;
                    }
                    else if (!string.IsNullOrWhiteSpace(indId) && iocMapById.TryGetValue(indId, out targetIocRow))
                    {
                        foundIoc = true;
                    }

                    if (!foundIoc) continue;

                    if (targetIocRow.TryGetProperty("IND_ID", out var actualId)) indId = actualId.ToString();
                    if (targetIocRow.TryGetProperty("IND_CODE", out var actualCode)) indCode = actualCode.GetString() ?? indCode;

                    var indType = targetIocRow.TryGetProperty("IND_TYPE", out var tp) ? tp.ToString() : "1";
                    var fieldId = targetIocRow.TryGetProperty("FIELD_ID", out var fp) ? fp.ToString() : "";

                    var attrInfoList = new List<object>();
                    foreach (var col in columns)
                    {
                        var sVal = ExtractCellValueFromDbRow(dbRow, col, columns);
                        if (!string.IsNullOrWhiteSpace(sVal))
                        {
                            attrInfoList.Add(new
                            {
                                ATTR_CODE = col.AttrCode,
                                FLD_CODE = col.FldCode,
                                ATTR_VAL = sVal
                            });
                        }
                    }
                    objSave.Add(new
                    {
                        IND_ID = indId,
                        IND_CODE = indCode,
                        IND_TYPE = indType,
                        FIELD_ID = fieldId,
                        ATTR_INFO = attrInfoList
                    });
                }

                if (objSave.Count == 0)
                {
                    WriteLog($"  ⚠️ [{unit.OrgCode}] Không có chỉ tiêu nào khớp với biểu mẫu IOC -> BỎ QUA kỳ {period.DisplayLabel}.");
                    Interlocked.Increment(ref _totalSkipped);
                    continue;
                }

                WriteLog($"  📤 [{unit.OrgCode}] Đang ghi {objSave.Count} chỉ tiêu lên máy chủ IOC (Kỳ: {period.DisplayLabel})...");
                var (saveOk, saveMsg) = await _apiService.SaveReportDataAsync(_session, SelectedReport.ObjId, unit.OrgId, normPeriod, topIndId, objSave);
                var duration = Math.Round((DateTime.Now - taskStart).TotalSeconds, 2);

                if (saveOk)
                {
                    WriteLog($"  ✅ [{unit.OrgCode}] Ghi dữ liệu thành công kỳ {period.DisplayLabel} ({objSave.Count} chỉ tiêu, {duration}s)");
                    Interlocked.Increment(ref _totalSuccess);
                }
                else
                {
                    WriteLog($"  ❌ [{unit.OrgCode}] Ghi dữ liệu thất bại kỳ {period.DisplayLabel}: {saveMsg}");
                    Interlocked.Increment(ref _totalFailed);
                    periodWriteOk = false;
                }
            }

            if (!periodWriteOk) continue;

            // 5. Xác định hành động tiếp theo dựa trên trạng thái báo cáo
            if (IsBasedOnReportStatus)
            {
                if (reportStatus == 1)
                {
                    // Loại 1: Ghi dữ liệu vào báo cáo mà không làm gì khác và xóa Thông báo đã giao
                    assignedNotifDeleteCount++;
                }
                else if (reportStatus == 2)
                {
                    // Loại 2: Ghi dữ liệu vào báo cáo, Trình lãnh đạo --> Xóa thông báo đã giao
                    assignedNotifDeleteCount++;
                    var grantId = await _apiService.GetInputGrantIdAsync(_session, SelectedReport.ObjId, unit.OrgId, normPeriod, unit.OrgCode, unit.OrgName, assignOrgId);
                    if (string.IsNullOrWhiteSpace(grantId))
                    {
                        await Task.Delay(300, token);
                        grantId = await _apiService.GetInputGrantIdAsync(_session, SelectedReport.ObjId, unit.OrgId, normPeriod, unit.OrgCode, unit.OrgName, assignOrgId);
                    }
                    if (!string.IsNullOrWhiteSpace(grantId))
                    {
                        submitGrantIds.Add(grantId);
                    }
                    else
                    {
                        WriteLog($"  ⚠️ [{unit.OrgCode}] Không tìm thấy mã phân bổ INPUT_GRANT_ID để trình lãnh đạo cho kỳ {period.DisplayLabel}.");
                    }
                }
                else if (reportStatus == 3)
                {
                    // Loại 3: Ghi dữ liệu vào báo cáo, Trình lãnh đạo --> Gửi báo cáo --> Xóa thông báo đã giao và đã trình
                    assignedNotifDeleteCount++;
                    submitNotifDeleteCount++;
                    var grantId = await _apiService.GetInputGrantIdAsync(_session, SelectedReport.ObjId, unit.OrgId, normPeriod, unit.OrgCode, unit.OrgName, assignOrgId);
                    if (string.IsNullOrWhiteSpace(grantId))
                    {
                        await Task.Delay(300, token);
                        grantId = await _apiService.GetInputGrantIdAsync(_session, SelectedReport.ObjId, unit.OrgId, normPeriod, unit.OrgCode, unit.OrgName, assignOrgId);
                    }
                    if (!string.IsNullOrWhiteSpace(grantId))
                    {
                        submitGrantIds.Add(grantId);
                        sendGrantIds.Add(grantId);
                    }
                    else
                    {
                        WriteLog($"  ⚠️ [{unit.OrgCode}] Không tìm thấy mã phân bổ INPUT_GRANT_ID để trình và gửi cho kỳ {period.DisplayLabel}.");
                    }
                }
            }
            else
            {
                // Khi không tích Dựa vào Trạng thái báo cáo: chỉ ghi dữ liệu và xóa thông báo đã giao (nếu có tích)
                assignedNotifDeleteCount++;
            }
        }

        if (token.IsCancellationRequested) return;

        // ================================================================================
        // BƯỚC 2: TRÌNH LÃNH ĐẠO (CHO CÁC KỲ TRẠNG THÁI 2 VÀ 3)
        // ================================================================================
        var distinctSubmitGrantIds = submitGrantIds.Distinct().ToList();
        if (distinctSubmitGrantIds.Count > 0)
        {
            WriteLog($"  👔 [{unit.OrgCode}] Đang TRÌNH LÃNH ĐẠO ({distinctSubmitGrantIds.Count} kỳ báo cáo trạng thái 2 & 3)...");
            var (okSub, msgSub, _) = await _apiService.SubmitReportsToLeaderBatchAsync(_session, distinctSubmitGrantIds, LeaderOpinion);
            if (okSub)
            {
                WriteLog($"  ✅ [{unit.OrgCode}] Trình lãnh đạo thành công ({distinctSubmitGrantIds.Count} kỳ)!");
            }
            else
            {
                WriteLog($"  ❌ [{unit.OrgCode}] Trình lãnh đạo thất bại: {msgSub}");
            }
        }

        // ================================================================================
        // BƯỚC 3: GỬI BÁO CÁO LÊN CẤP TRÊN (CHO CÁC KỲ TRẠNG THÁI 3)
        // ================================================================================
        var distinctSendGrantIds = sendGrantIds.Distinct().ToList();
        if (distinctSendGrantIds.Count > 0)
        {
            if (distinctSubmitGrantIds.Count > 0)
            {
                await Task.Delay(500, token);
            }
            WriteLog($"  🚀 [{unit.OrgCode}] Đang GỬI BÁO CÁO LÊN CẤP TRÊN ({distinctSendGrantIds.Count} kỳ báo cáo trạng thái 3)...");
            var (okSend, msgSend, _) = await _apiService.SendReportsBatchAsync(_session, distinctSendGrantIds);
            if (okSend)
            {
                WriteLog($"  ✅ [{unit.OrgCode}] Gửi báo cáo lên cấp trên thành công ({distinctSendGrantIds.Count} kỳ)!");
            }
            else
            {
                WriteLog($"  ❌ [{unit.OrgCode}] Gửi báo cáo thất bại: {msgSend}");
            }
        }

        // ================================================================================
        // BƯỚC 4: XÓA THÔNG BÁO LIÊN QUAN CHO ĐƠN VỊ (NẾU TÍCH CHỌN)
        // ================================================================================
        if (IsDeleteNotification && (assignedNotifDeleteCount > 0 || submitNotifDeleteCount > 0))
        {
            await DeleteRelevantNotificationsAsync(unit, assignedNotifDeleteCount, submitNotifDeleteCount, unitAccounts, token);
        }
    }

    /// <summary>
    /// Xóa thông báo liên quan cho đơn vị sau khi đã hoàn thành toàn bộ các kỳ:
    /// - Các thông báo liên quan đến báo cáo dạng "Đã giao" (State 1 / Action 1)
    /// - Các thông báo dạng "Đã trình" (State 2 / Action 2) nếu có chu kỳ thuộc trạng thái 3
    /// </summary>
    private async Task DeleteRelevantNotificationsAsync(
        OrgItem unit,
        int assignedNotifCount,
        int submitNotifCount,
        Dictionary<string, UnitAccount> unitAccounts,
        CancellationToken token)
    {
        if (_session == null || SelectedReport == null) return;
        if (assignedNotifCount <= 0 && submitNotifCount <= 0) return;

        try
        {
            var acc = AuthService.FindAccountForOrg(unit, unitAccounts);
            AuthSession? targetSession = _session;

            if (acc != null && !string.IsNullOrWhiteSpace(acc.Username) && !string.IsNullOrWhiteSpace(acc.Password))
            {
                var (unitSession, _) = await _authService.LoginAsync(acc.Username, acc.Password, _session.ApiUrl);
                if (unitSession != null && unitSession.IsAuthenticated)
                {
                    targetSession = unitSession;
                }
            }

            // Đồng bộ hộp thư
            await _apiService.SyncNotificationsAsync(targetSession);

            // Quét danh sách thông báo
            var notifs = await _apiService.FetchNotificationsAsync(
                targetSession,
                orgId: "-1",
                readType: "0");

            if (notifs == null || notifs.Count == 0) return;

            var targetObjId = SelectedReport.ObjId?.Trim() ?? "";
            var targetObjName = SelectedReport.ObjName?.Trim() ?? "";

            // Lọc thông báo liên quan đến biểu mẫu này
            var relevantNotifs = notifs.Where(n =>
            {
                var nObjId = n.ObjId?.ToString()?.Trim() ?? "";
                var nObjName = n.ObjName?.Trim() ?? "";
                bool matchObj = (!string.IsNullOrEmpty(targetObjId) && !string.IsNullOrEmpty(nObjId) && string.Equals(targetObjId, nObjId, StringComparison.OrdinalIgnoreCase)) ||
                               (!string.IsNullOrEmpty(targetObjName) && !string.IsNullOrEmpty(nObjName) && string.Equals(targetObjName, nObjName, StringComparison.OrdinalIgnoreCase));
                return matchObj;
            }).ToList();

            if (relevantNotifs.Count == 0) return;

            var idsToDelete = new List<string>();

            // 1. Xóa các thông báo "Đã giao" gần nhất (Action hoặc StateId = 1 hoặc ActionName chứa giao/nhập)
            if (assignedNotifCount > 0)
            {
                var assignedNotifs = relevantNotifs
                    .Where(n =>
                    {
                        var act = n.Action?.ToString() ?? "";
                        var actName = n.ActionName?.ToLowerInvariant() ?? "";
                        var state = n.StateId?.ToString() ?? "";
                        return act == "1" || state == "1" || actName.Contains("giao") || actName.Contains("nhập");
                    })
                    .OrderByDescending(n => n.DateSortKey)
                    .Take(assignedNotifCount);

                foreach (var a in assignedNotifs)
                {
                    if (!string.IsNullOrWhiteSpace(a.MsgIdString) && !idsToDelete.Contains(a.MsgIdString))
                    {
                        idsToDelete.Add(a.MsgIdString);
                    }
                }
            }

            // 2. Xóa các thông báo "Đã trình" gần nhất (nếu có chu kỳ thuộc trạng thái 3)
            if (submitNotifCount > 0)
            {
                var submitNotifs = relevantNotifs
                    .Where(n =>
                    {
                        var act = n.Action?.ToString() ?? "";
                        var actName = n.ActionName?.ToLowerInvariant() ?? "";
                        var state = n.StateId?.ToString() ?? "";
                        return state == "2" || act == "2" || actName.Contains("trình");
                    })
                    .OrderByDescending(n => n.DateSortKey)
                    .Take(submitNotifCount);

                foreach (var s in submitNotifs)
                {
                    if (!string.IsNullOrWhiteSpace(s.MsgIdString) && !idsToDelete.Contains(s.MsgIdString))
                    {
                        idsToDelete.Add(s.MsgIdString);
                    }
                }
            }

            if (idsToDelete.Count > 0)
            {
                var (okDel, countDel, _) = await _apiService.DeleteNotificationsBatchAsync(targetSession, idsToDelete);
                if (okDel && countDel > 0)
                {
                    WriteLog($"  🗑️ [{unit.OrgCode}] Đã xóa {countDel} thông báo liên quan (Đã giao: {assignedNotifCount}, Đã trình: {submitNotifCount}).");
                }
            }
        }
        catch { }
    }

    public void StopExecution()
    {
        if (!IsRunning || IsStopping) return;
        IsStopping = true;
        WriteLog("⏹️ Đang yêu cầu dừng tiến trình sau tác vụ hiện tại...");
        _cts?.Cancel();
    }

    public void ClearLogs()
    {
        LogText = string.Empty;
    }

    public void WriteLog(string message)
    {
        var timestamp = DateTime.Now.ToString("HH:mm:ss");
        var logEntry = $"[{timestamp}] {message}";

        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            lock (_logLock)
            {
                if (string.IsNullOrEmpty(LogText))
                    LogText = logEntry;
                else
                    LogText += Environment.NewLine + logEntry;
            }
        });
    }

    private static string? ExtractCellValueFromDbRow(
        Dictionary<string, object?> row,
        ReportColumnDefinition col,
        List<ReportColumnDefinition> allCols)
    {
        int colIndex = allCols.IndexOf(col);
        var candidates = new List<string>();

        if (!string.IsNullOrWhiteSpace(col.ColumnName))
        {
            var cn = col.ColumnName.Trim().ToLowerInvariant();
            candidates.Add(cn);
            candidates.Add($"col_{cn}");
            candidates.Add($"c_{cn}");
        }

        if (!string.IsNullOrWhiteSpace(col.AttrCode))
        {
            var ac = col.AttrCode.Trim().ToLowerInvariant();
            candidates.Add(ac);
            candidates.Add($"attr_{ac}");
            candidates.Add($"col_{ac}");
        }

        if (!string.IsNullOrWhiteSpace(col.FldCode))
        {
            var fc = col.FldCode.Trim().ToLowerInvariant();
            candidates.Add(fc);
            candidates.Add($"fld_{fc}");
        }

        if (!string.IsNullOrWhiteSpace(col.HeaderName))
        {
            var hn = col.HeaderName.Trim().ToLowerInvariant();
            candidates.Add(hn);
        }

        if (colIndex >= 0)
        {
            candidates.Add($"col_{colIndex + 1}");
            candidates.Add($"col{colIndex + 1}");
            candidates.Add($"c{colIndex + 1}");
        }

        foreach (var key in candidates)
        {
            if (row.TryGetValue(key, out var val) && val != null)
            {
                var s = val.ToString()?.Trim();
                if (!string.IsNullOrWhiteSpace(s) && s != "-") return s;
            }
        }

        foreach (var kvp in row)
        {
            var k = kvp.Key.ToLowerInvariant();
            if (candidates.Any(c => k.Equals(c, StringComparison.OrdinalIgnoreCase)))
            {
                if (kvp.Value != null)
                {
                    var s = kvp.Value.ToString()?.Trim();
                    if (!string.IsNullOrWhiteSpace(s) && s != "-") return s;
                }
            }
        }

        return null;
    }

    private List<PeriodExecutionInfo> GeneratePeriods()
    {
        var list = new List<PeriodExecutionInfo>();
        switch (SelectedPeriodType)
        {
            case "Báo cáo ngày":
                for (var d = DateFrom.Date; d <= DateTo.Date; d = d.AddDays(1))
                {
                    list.Add(new PeriodExecutionInfo
                    {
                        PeriodId = d.ToString("yyyyMMdd"),
                        DisplayLabel = d.ToString("dd/MM/yyyy")
                    });
                }
                break;

            case "Đột xuất":
                for (var d = DateFrom.Date; d <= DateTo.Date; d = d.AddDays(1))
                {
                    list.Add(new PeriodExecutionInfo
                    {
                        PeriodId = d.ToString("yyyyMMdd"),
                        DisplayLabel = $"Đột xuất {d:dd/MM/yyyy}"
                    });
                }
                break;

            case "Báo cáo tuần":
                var startW = Math.Min(WeekFrom, WeekTo);
                var endW = Math.Max(WeekFrom, WeekTo);
                for (int w = startW; w <= endW; w++)
                {
                    list.Add(new PeriodExecutionInfo
                    {
                        PeriodId = $"{WeekYear}0{w:D2}",
                        DisplayLabel = $"Tuần {w:D2}/{WeekYear}"
                    });
                }
                break;

            case "Báo cáo tháng":
                var startM = Math.Min(MonthFrom, MonthTo);
                var endM = Math.Max(MonthFrom, MonthTo);
                for (int m = startM; m <= endM; m++)
                {
                    list.Add(new PeriodExecutionInfo
                    {
                        PeriodId = $"{MonthYear}{m:D2}",
                        DisplayLabel = $"Tháng {m:D2}/{MonthYear}"
                    });
                }
                break;

            case "2 Tháng":
                var startM2 = Math.Min(MonthFrom, MonthTo);
                var endM2 = Math.Max(MonthFrom, MonthTo);
                for (int m = startM2; m <= endM2; m++)
                {
                    list.Add(new PeriodExecutionInfo
                    {
                        PeriodId = $"{MonthYear}{m:D2}",
                        DisplayLabel = $"2 Tháng ({m:D2}/{MonthYear})"
                    });
                }
                break;

            case "Báo cáo quý":
                var startQ = Math.Min(QuarterFrom, QuarterTo);
                var endQ = Math.Max(QuarterFrom, QuarterTo);
                for (int q = startQ; q <= endQ; q++)
                {
                    list.Add(new PeriodExecutionInfo
                    {
                        PeriodId = $"{QuarterYear}{q}",
                        DisplayLabel = $"Quý {q}/{QuarterYear}"
                    });
                }
                break;

            case "9 Tháng":
                var startY9 = Math.Min(YearFrom, YearTo);
                var endY9 = Math.Max(YearFrom, YearTo);
                for (int y = startY9; y <= endY9; y++)
                {
                    list.Add(new PeriodExecutionInfo
                    {
                        PeriodId = $"{y}0009",
                        DisplayLabel = $"9 tháng năm {y}"
                    });
                }
                break;

            case "Báo cáo 6 tháng":
                var code = SelectedHalfYearOption.Contains("cuối") ? "12" : "06";
                list.Add(new PeriodExecutionInfo
                {
                    PeriodId = $"{HalfYearYear}{code}",
                    DisplayLabel = $"{SelectedHalfYearOption} năm {HalfYearYear}"
                });
                break;

            case "Báo cáo năm":
                var startY = Math.Min(YearFrom, YearTo);
                var endY = Math.Max(YearFrom, YearTo);
                for (int y = startY; y <= endY; y++)
                {
                    list.Add(new PeriodExecutionInfo
                    {
                        PeriodId = y.ToString(),
                        DisplayLabel = $"Năm {y}"
                    });
                }
                break;
        }
        return list;
    }

    #endregion
}

public class PeriodExecutionInfo
{
    public string PeriodId { get; set; } = string.Empty;
    public string DisplayLabel { get; set; } = string.Empty;
}
