using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using VSRtool.Models;
using VSRtool.Services;

namespace VSRtool.ViewModels;

public class DeleteNotificationViewModel : ViewModelBase
{
    private readonly ApiService _apiService;
    private readonly AuthService _authService;
    private AuthSession? _session;
    private CancellationTokenSource? _cts;

    // Report Selection
    private ObservableCollection<string> _categories = new();
    private string _selectedCategory = "Tất cả";
    private List<ReportItem> _allReports = new();
    private ObservableCollection<ReportItem> _filteredReports = new();
    private ReportItem? _selectedReport;

    // Accounts from Account.json
    private List<UnitAccount> _allAccounts = new();
    private ObservableCollection<UnitAccount> _accounts = new();
    private string _accountSearchText = string.Empty;

    // Filters
    private DateTimeOffset _dateFrom = new DateTimeOffset(new DateTime(1990, 1, 1));
    private DateTimeOffset _dateTo = DateTimeOffset.Now;
    private int _batchSize = 25;

    // Execution & Log
    private string _logText = string.Empty;
    private bool _isRunning = false;
    private int _currentUnitLogStartIndex = -1;

    public DeleteNotificationViewModel(ApiService apiService, AuthService? authService = null)
    {
        _apiService = apiService;
        _authService = authService ?? new AuthService();
        FilterReports();
        ReloadAccounts();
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

    public ObservableCollection<UnitAccount> Accounts
    {
        get => _accounts;
        set => SetProperty(ref _accounts, value);
    }

    public string AccountSearchText
    {
        get => _accountSearchText;
        set
        {
            if (SetProperty(ref _accountSearchText, value))
            {
                FilterAccounts();
            }
        }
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

    public int BatchSize
    {
        get => _batchSize;
        set => SetProperty(ref _batchSize, Math.Max(5, Math.Min(100, value)));
    }

    public string LogText
    {
        get => _logText;
        set => SetProperty(ref _logText, value);
    }

    public bool IsRunning
    {
        get => _isRunning;
        set => SetProperty(ref _isRunning, value);
    }

    #endregion

    #region Data Initialization & Filtering

    public void ReloadAccounts()
    {
        _allAccounts = AuthService.LoadUniqueAccountsList();
        FilterAccounts();
        WriteLog($"✅ Tải danh sách từ Account.json: {_allAccounts.Count} tài khoản.");
    }

    public void SetSharedData(AuthSession session, List<ReportItem> reports, List<OrgItem> organizations)
    {
        _session = session;
        _allReports = reports ?? new List<ReportItem>();

        var cats = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Tất cả" };
        foreach (var r in _allReports)
        {
            if (!string.IsNullOrWhiteSpace(r.Category))
                cats.Add(r.Category);
        }
        Categories = new ObservableCollection<string>(cats.OrderBy(c => c == "Tất cả" ? "" : c));
        _selectedCategory = "Tất cả";
        OnPropertyChanged(nameof(SelectedCategory));

        FilterReports();
        ReloadAccounts();
    }

    private void FilterReports()
    {
        var allOption = new ReportItem { ObjId = "", ObjCode = "", ObjName = "Tất cả", Category = "Tất cả" };
        var list = new List<ReportItem> { allOption };

        if (SelectedCategory == "Tất cả" || string.IsNullOrWhiteSpace(SelectedCategory))
        {
            list.AddRange(_allReports);
        }
        else
        {
            list.AddRange(_allReports.Where(r => r.Category.Equals(SelectedCategory, StringComparison.OrdinalIgnoreCase)));
        }

        FilteredReports = new ObservableCollection<ReportItem>(list);
        SelectedReport = allOption;
    }

    private static Dictionary<string, List<string>> LoadDefaultAssigneeMap()
        => ReportAssigneeConfig.Load().GetReportWideDefaults();

    private void OnSelectedReportChanged()
    {
        if (SelectedReport == null || string.IsNullOrWhiteSpace(SelectedReport.ObjId) || SelectedReport.ObjCode == "ALL" || SelectedReport.ObjName == "Tất cả")
        {
            // Lựa chọn "Tất cả": Tự động tích chọn tất cả tài khoản có trong Account.json
            foreach (var acc in _allAccounts)
            {
                acc.IsSelected = true;
            }
            FilterAccounts();
            return;
        }

        // Chọn một báo cáo cụ thể: Tự động tra cứu config.json và tích chọn các đơn vị mặc định
        var code = (SelectedReport.ObjCode ?? "").ToUpperInvariant();
        var name = (SelectedReport.ObjName ?? "").ToUpperInvariant();
        var assigneeMap = LoadDefaultAssigneeMap();

        List<string>? matchedAssignees = null;
        foreach (var kvp in assigneeMap)
        {
            if (code.Contains(kvp.Key, StringComparison.OrdinalIgnoreCase) || name.Contains(kvp.Key, StringComparison.OrdinalIgnoreCase))
            {
                matchedAssignees = kvp.Value;
                break;
            }
        }

        if (matchedAssignees != null && matchedAssignees.Count > 0)
        {
            foreach (var acc in _allAccounts)
            {
                acc.IsSelected = matchedAssignees.Any(u => OrgHelper.IsUnitMatch(acc, u));
            }
        }
        else
        {
            // Nếu chưa có cấu hình trong config.json, mặc định tích chọn tất cả
            foreach (var acc in _allAccounts)
            {
                acc.IsSelected = true;
            }
        }

        FilterAccounts();
    }

    private void FilterAccounts()
    {
        var query = _accountSearchText?.Trim() ?? string.Empty;
        var filtered = string.IsNullOrWhiteSpace(query)
            ? _allAccounts.ToList()
            : _allAccounts.Where(a =>
                (!string.IsNullOrWhiteSpace(a.OrgName) && a.OrgName.Contains(query, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrWhiteSpace(a.MaDonVi) && a.MaDonVi.Contains(query, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrWhiteSpace(a.Username) && a.Username.Contains(query, StringComparison.OrdinalIgnoreCase))).ToList();

        Accounts = new ObservableCollection<UnitAccount>(filtered);
    }

    public void SelectAllAccounts()
    {
        foreach (var acc in _accounts)
        {
            acc.IsSelected = true;
        }
    }

    public void DeselectAllAccounts()
    {
        foreach (var acc in _accounts)
        {
            acc.IsSelected = false;
        }
    }

    #endregion

    #region Real-Time Logging Engine

    public void WriteLog(string message)
    {
        var time = DateTime.Now.ToString("HH:mm:ss");
        LogText += $"[{time}] {message}\n";
        _currentUnitLogStartIndex = -1;
    }

    public void StartUnitLog(string initialMessage)
    {
        var time = DateTime.Now.ToString("HH:mm:ss");
        var line = $"[{time}] {initialMessage}";
        if (string.IsNullOrEmpty(LogText) || LogText.EndsWith("\n"))
        {
            _currentUnitLogStartIndex = LogText.Length;
            LogText += line;
        }
        else
        {
            LogText += "\n";
            _currentUnitLogStartIndex = LogText.Length;
            LogText += line;
        }
    }

    public void UpdateUnitProgressLog(string updatedMessage)
    {
        var time = DateTime.Now.ToString("HH:mm:ss");
        var line = $"[{time}] {updatedMessage}";
        if (_currentUnitLogStartIndex >= 0 && _currentUnitLogStartIndex <= LogText.Length)
        {
            LogText = LogText.Substring(0, _currentUnitLogStartIndex) + line;
        }
        else
        {
            StartUnitLog(updatedMessage);
        }
    }

    public void FinishUnitLog(string finalMessage)
    {
        var time = DateTime.Now.ToString("HH:mm:ss");
        var line = $"[{time}] {finalMessage}\n";
        if (_currentUnitLogStartIndex >= 0 && _currentUnitLogStartIndex <= LogText.Length)
        {
            LogText = LogText.Substring(0, _currentUnitLogStartIndex) + line;
        }
        else
        {
            LogText += line;
        }
        _currentUnitLogStartIndex = -1;
    }

    public void ClearLogs()
    {
        LogText = string.Empty;
        _currentUnitLogStartIndex = -1;
    }

    #endregion

    #region Delete Notifications Execution

    public async Task StartDeleteNotificationsAsync()
    {
        var selectedAccounts = _allAccounts.Where(a => a.IsSelected).ToList();
        if (selectedAccounts.Count == 0)
        {
            WriteLog("⚠️ Vui lòng tích chọn ít nhất 1 tài khoản cần xóa thông báo.");
            return;
        }

        IsRunning = true;
        _cts = new CancellationTokenSource();
        var token = _cts.Token;

        var dateFromStr = DateFrom.ToString("dd/MM/yyyy");
        var dateToStr = DateTo.ToString("dd/MM/yyyy");
        var apiUrl = _session?.ApiUrl ?? "https://baocao.hatinh.gov.vn/ioc/RestService";

        bool isFilterByReport = SelectedReport != null && !string.IsNullOrWhiteSpace(SelectedReport.ObjId) && SelectedReport.ObjCode != "ALL" && SelectedReport.ObjName != "Tất cả";
        string reportDesc = isFilterByReport ? $"{SelectedReport!.DisplayText} (OBJ_ID={SelectedReport.ObjId})" : "Tất cả báo cáo";

        WriteLog("==================================================================");
        WriteLog($"🚀 BẮT ĐẦU TIẾN TRÌNH XÓA THÔNG BÁO CHO {selectedAccounts.Count} TÀI KHOẢN");
        WriteLog($"📋 Đối tượng báo cáo: {reportDesc}");
        WriteLog($"⚙️ Cấu hình: Từ ngày {dateFromStr} Đến {dateToStr} | Cỡ lô: {BatchSize}");
        WriteLog("==================================================================");

        int totalDeletedAll = 0;
        int processedCount = 0;

        try
        {
            for (int i = 0; i < selectedAccounts.Count; i++)
            {
                if (token.IsCancellationRequested)
                {
                    WriteLog("⛔ Tiến trình đã bị dừng bởi người dùng.");
                    break;
                }

                var acc = selectedAccounts[i];
                processedCount++;
                var prefix = $"[{processedCount}/{selectedAccounts.Count}] {acc.OrgName} ({acc.Username})";

                try
                {
                    StartUnitLog($"{prefix}: Đang đăng nhập...");

                    // 1. Đăng nhập trực tiếp bằng tài khoản đơn vị
                    var (accountSession, loginErr) = await _authService.LoginAsync(acc.Username, acc.Password, apiUrl);
                    if (accountSession == null)
                    {
                        FinishUnitLog($"❌ {prefix}: Đăng nhập thất bại ({loginErr}).");
                        continue;
                    }

                    UpdateUnitProgressLog($"{prefix}: Đang đồng bộ và quét thông báo...");

                    // 2. Kích hoạt đồng bộ thông báo
                    await _apiService.SyncNotificationsAsync(accountSession);

                    // 3. Quét thông báo hộp thư tài khoản
                    var notifs = await _apiService.FetchNotificationsAsync(
                        accountSession,
                        orgId: "-1",
                        dateFrom: dateFromStr,
                        dateTo: dateToStr,
                        readType: "0");

                    // 4. Lọc thông báo theo Báo cáo được chọn (nếu có)
                    List<NotificationItem> notifsToDelete;
                    if (!isFilterByReport)
                    {
                        notifsToDelete = notifs;
                    }
                    else
                    {
                        var targetObjId = SelectedReport!.ObjId.Trim();
                        var targetCode = (SelectedReport.ObjCode ?? "").Trim();
                        var targetName = (SelectedReport.ObjName ?? "").Trim();

                        notifsToDelete = notifs.Where(n =>
                        {
                            // A. Khớp theo OBJ_ID
                            if (!string.IsNullOrWhiteSpace(n.ObjIdString) && n.ObjIdString == targetObjId)
                                return true;

                            // B. Khớp theo OBJ_NAME
                            if (!string.IsNullOrWhiteSpace(n.ObjName))
                            {
                                if (!string.IsNullOrWhiteSpace(targetCode) && n.ObjName.Contains(targetCode, StringComparison.OrdinalIgnoreCase))
                                    return true;
                                if (!string.IsNullOrWhiteSpace(targetName) && (n.ObjName.Contains(targetName, StringComparison.OrdinalIgnoreCase) || targetName.Contains(n.ObjName, StringComparison.OrdinalIgnoreCase)))
                                    return true;
                            }

                            // C. Khớp theo FULL_NAME (nội dung thông báo)
                            if (!string.IsNullOrWhiteSpace(n.FullName))
                            {
                                if (!string.IsNullOrWhiteSpace(targetCode) && n.FullName.Contains(targetCode, StringComparison.OrdinalIgnoreCase))
                                    return true;
                                if (!string.IsNullOrWhiteSpace(targetName) && n.FullName.Contains(targetName, StringComparison.OrdinalIgnoreCase))
                                    return true;
                            }

                            return false;
                        }).ToList();
                    }

                    int unitTotal = notifsToDelete.Count;
                    if (unitTotal == 0)
                    {
                        if (isFilterByReport)
                        {
                            FinishUnitLog($"✅ {prefix}: 0 thông báo liên quan đến '{SelectedReport?.DisplayText}'.");
                        }
                        else
                        {
                            FinishUnitLog($"✅ {prefix}: 0/0 thông báo (Hộp thư đã sạch).");
                        }
                        continue;
                    }

                    UpdateUnitProgressLog($"{prefix}: Đang xóa 0/{unitTotal} thông báo...");

                    // 5. Xóa từng lô
                    var msgIds = notifsToDelete.Select(x => x.MsgIdString).Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
                    var chunks = msgIds.Chunk(BatchSize).ToList();
                    int unitDeleted = 0;

                    for (int c = 0; c < chunks.Count; c++)
                    {
                        if (token.IsCancellationRequested) break;
                        var chunk = chunks[c];
                        var (ok, delCount, _) = await _apiService.DeleteNotificationsBatchAsync(accountSession, chunk);
                        if (ok && delCount > 0)
                        {
                            unitDeleted += delCount;
                        }
                        unitDeleted = Math.Min(unitDeleted, unitTotal);

                        UpdateUnitProgressLog($"{prefix}: Đang xóa {unitDeleted}/{unitTotal} thông báo...");
                        await Task.Delay(40, token);
                    }

                    if (unitDeleted > 0)
                    {
                        FinishUnitLog($"✅ {prefix}: Đã xóa hoàn tất {unitDeleted}/{unitTotal} thông báo.");
                        totalDeletedAll += unitDeleted;
                    }
                    else
                    {
                        FinishUnitLog($"❌ {prefix}: Không thể xóa {unitTotal} thông báo.");
                    }
                }
                catch (Exception accEx)
                {
                    FinishUnitLog($"❌ {prefix}: Lỗi xử lý ({accEx.Message}).");
                }
            }

            WriteLog("==================================================================");
            WriteLog($"🏁 HOÀN TẤT TIẾN TRÌNH: Đã xóa tổng cộng {totalDeletedAll} thông báo cho {processedCount} tài khoản!");
            WriteLog("==================================================================");
        }
        catch (Exception ex)
        {
            WriteLog($"❌ Lỗi tiến trình: {ex.Message}");
        }
        finally
        {
            IsRunning = false;
        }
    }

    public void StopExecution()
    {
        if (_cts != null && !_cts.IsCancellationRequested)
        {
            _cts.Cancel();
            WriteLog("⛔ Đang dừng tiến trình...");
        }
    }

    #endregion
}
