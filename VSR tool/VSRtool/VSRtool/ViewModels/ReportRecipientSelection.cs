using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using VSRtool.Models;
using VSRtool.Services;

namespace VSRtool.ViewModels;

/// <summary>Shared assigning-unit scope for saving to DB and writing reports.</summary>
public sealed class ReportRecipientSelection : ViewModelBase
{
    private readonly ApiService _api;
    private readonly Action<List<OrgItem>> _replaceRecipients;
    private readonly Action<string> _log;
    private AuthSession? _session;
    private ReportItem? _report;
    private CancellationTokenSource? _loadCts;
    private int _version;
    private bool _isInitializing;
    private ObservableCollection<OrgItem> _assignOrganizations = new();
    private OrgItem? _selectedAssignOrg;
    private bool _isLoading;
    private bool _isReady;
    private string _statusText = "Chọn biểu mẫu báo cáo và đơn vị giao để tải danh sách đơn vị.";

    public ReportRecipientSelection(ApiService api, Action<List<OrgItem>> replaceRecipients, Action<string> log)
    {
        _api = api;
        _replaceRecipients = replaceRecipients;
        _log = log;
    }

    public ObservableCollection<OrgItem> AssignOrganizations
    {
        get => _assignOrganizations;
        private set => SetProperty(ref _assignOrganizations, value);
    }

    public OrgItem? SelectedAssignOrg
    {
        get => _selectedAssignOrg;
        set
        {
            if (SetProperty(ref _selectedAssignOrg, value) && !_isInitializing)
                LoadTask = LoadRecipientsAsync();
        }
    }

    public bool IsLoading { get => _isLoading; private set => SetProperty(ref _isLoading, value); }
    public bool IsReady { get => _isReady; private set => SetProperty(ref _isReady, value); }
    public string StatusText { get => _statusText; private set => SetProperty(ref _statusText, value); }
    public Task LoadTask { get; private set; } = Task.CompletedTask;

    public void SetSharedData(AuthSession session, IEnumerable<OrgItem> organizations, ReportItem? report)
    {
        _isInitializing = true;
        try
        {
            _session = session;
            _report = report;
            var units = organizations.Select(org => new OrgItem
            {
                OrgId = org.OrgId, OrgCode = org.OrgCode, OrgName = org.OrgName
            }).ToList();
            var account = units.FirstOrDefault(org => org.OrgId == session.OrgId)
                ?? units.FirstOrDefault(org => org.CleanName.Equals("Tỉnh Hà Tĩnh", StringComparison.OrdinalIgnoreCase)
                    || org.OrgId == "3105323")
                ?? units.FirstOrDefault();
            if (account != null)
            {
                units.Remove(account);
                units.Insert(0, account);
            }
            AssignOrganizations = new ObservableCollection<OrgItem>(units);
            SelectedAssignOrg = account;
        }
        finally { _isInitializing = false; }
        LoadTask = LoadRecipientsAsync();
    }

    public void SelectReport(ReportItem? report)
    {
        _report = report;
        LoadTask = LoadRecipientsAsync();
    }

    private async Task LoadRecipientsAsync()
    {
        var version = ++_version;
        _loadCts?.Cancel();
        using var cts = new CancellationTokenSource();
        _loadCts = cts;
        var session = _session;
        var report = _report;
        var assigner = SelectedAssignOrg;
        IsReady = false;
        IsLoading = true;
        _replaceRecipients(new List<OrgItem>());

        try
        {
            if (session?.IsAuthenticated != true || string.IsNullOrWhiteSpace(report?.ObjId)
                || string.IsNullOrWhiteSpace(assigner?.OrgId))
            {
                StatusText = "Chọn biểu mẫu báo cáo và đơn vị giao để tải danh sách đơn vị.";
                return;
            }

            StatusText = $"Đang tải đơn vị nhận của {assigner.CleanName}...";
            var units = await _api.FetchOrganizationsForReportAsync(session, report.ObjId, assigner.OrgId, cts.Token);
            if (version != _version || cts.IsCancellationRequested || session.IsAuthenticated != true)
                return;

            var known = AssignOrganizations.GroupBy(org => org.OrgId, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
            var recipients = units.Where(org => !string.IsNullOrWhiteSpace(org.OrgId))
                .GroupBy(org => org.OrgId, StringComparer.OrdinalIgnoreCase).Select(group =>
                {
                    var org = group.First();
                    known.TryGetValue(org.OrgId, out var shared);
                    return new OrgItem
                    {
                        OrgId = org.OrgId,
                        OrgName = string.IsNullOrWhiteSpace(org.OrgName) ? shared?.OrgName ?? org.OrgId : org.OrgName,
                        OrgCode = string.IsNullOrWhiteSpace(org.OrgCode) ? shared?.OrgCode ?? "" : org.OrgCode
                    };
                }).ToList();
            ReportAssigneeConfig.Load(_log).Apply(recipients, report.ObjCode, assigner);
            _replaceRecipients(recipients);
            IsReady = recipients.Count > 0;
            StatusText = recipients.Count == 0
                ? $"Không có đơn vị nhận cho {assigner.CleanName} với biểu mẫu đang chọn."
                : $"{assigner.CleanName}: {recipients.Count} đơn vị nhận báo cáo.";
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (version == _version)
            {
                StatusText = "Không tải được danh sách đơn vị. Đổi đơn vị giao hoặc bấm Tải lại để thử lại.";
                _log($"❌ Lỗi tải đơn vị nhận: {ex.Message}");
            }
        }
        finally
        {
            if (version == _version)
            {
                _loadCts = null;
                IsLoading = false;
            }
        }
    }
}
