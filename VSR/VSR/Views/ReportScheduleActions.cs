using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using VSR.Models;
using VSR.Services;
using VSR.ViewModels;

namespace VSR.Views;

internal sealed class ReportScheduleActions(Window owner, Func<MainViewModel?> viewModel,
    Action<string, string, string> showNotification)
{
    private readonly ReportScheduleService _service = new();
    public async void OnExtendReportClick(object? sender, RoutedEventArgs e)
    {
        var report = (sender as Button)?.CommandParameter as ReportItem ?? (sender as Button)?.DataContext as ReportItem;
        if (report != null) await ExecuteAsync(new[] { report });
    }
    public async void OnAdjustMultipleClick(object? sender, RoutedEventArgs e)
    {
        var reports = viewModel()?.ReportList.GetAllSelectedReports().Where(r => !r.IsGroupHeader && (r.IsExpiredReport || r.IsApprovalCategory)).ToList();
        if (reports != null) await ExecuteAsync(reports);
    }
    private async Task ExecuteAsync(IReadOnlyList<ReportItem> reports)
    {
        var vm = viewModel();
        var session = vm?.Session;
        if (vm == null || session == null || !vm.CanStartScheduleAdjustment) return;
        if (reports.Count == 0)
        {
            showNotification("Chưa chọn báo cáo", "Tích chọn ít nhất một báo cáo để điều chỉnh hàng loạt.", "");
            return;
        }
        var dialog = new ReportScheduleDialog(reports);
        await dialog.ShowDialog(owner);
        if (!dialog.IsConfirmed || !ReferenceEquals(vm.Session, session) || !vm.CanStartScheduleAdjustment) return;
        vm.IsAdjustingReportSchedule = true;
        vm.StatusMessage = $"Đang điều chỉnh thời gian cho {reports.Count} báo cáo...";
        try
        {
            var result = await _service.UpdateManyAsync(session, reports, dialog.OpenAt, dialog.CloseAt);
            if (!ReferenceEquals(vm.Session, session)) return;
            if (result.SuccessfulReports.Count > 0) await vm.RefreshCurrentTabAsync();
            if (!ReferenceEquals(vm.Session, session)) return;
            var details = $"Thành công: {result.SuccessfulReports.Count}. Thất bại: {result.Failures.Count}. Bỏ qua: {result.SkippedCount}.";
            vm.StatusMessage = details;
            if (result.Failures.Count > 0) details += "\n\n" + string.Join("\n", result.Failures.Take(20).Select(f => $"• {f.Report.ObjName} ({f.Report.TimeName}): {f.Message}"));
            if (result.Failures.Count > 20) details += $"\nCòn {result.Failures.Count - 20} báo cáo thất bại khác; tải lại danh sách để kiểm tra.";
            var summary = new ReportItem { ObjName = reports.Count == 1 ? reports[0].ObjName : $"{reports.Count} báo cáo đã chọn", TimeName = reports.Count == 1 ? reports[0].TimeName : "Điều chỉnh hàng loạt" };
            var outcome = new RejectionReasonDialog(summary, title: "Kết quả điều chỉnh thời gian báo cáo",
                subTitle: result.Failures.Count == 0 ? "Đã hoàn tất gia hạn báo cáo" : "Có báo cáo chưa điều chỉnh được",
                reasonLabel: "Kết quả xử lý:", content: details, icon: result.Failures.Count == 0 ? "⏱" : "⚠️");
            await outcome.ShowDialog(owner);
        }
        catch (Exception ex) { showNotification("Không thể điều chỉnh thời gian báo cáo", ex.Message, ""); }
        finally { vm.IsAdjustingReportSchedule = false; }
    }
}
