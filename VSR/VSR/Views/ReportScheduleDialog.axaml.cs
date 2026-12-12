using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using VSR.Helpers;
using VSR.Models;

namespace VSR.Views;

public partial class ReportScheduleDialog : Window
{
    public bool IsConfirmed { get; private set; }
    public DateTime OpenAt { get; private set; }
    public DateTime CloseAt { get; private set; }
    public ReportScheduleDialog() { InitializeComponent(); }
    public ReportScheduleDialog(IReadOnlyList<ReportItem> reports) : this()
    {
        TxtTitle.Text = reports.Count == 1 ? "GIA HẠN BÁO CÁO" : "ĐIỀU CHỈNH THỜI GIAN HÀNG LOẠT";
        TxtCount.Text = $"{reports.Count} báo cáo được chọn";
        TxtReports.Text = string.Join("\n", reports.Select(r => $"• {r.ObjName} — {r.TimeName} — {r.ReportOrgName}"));
        if (reports.Count == 0) return;
        if (ReportScheduleInput.TryParse(reports[0].StartDate, false, out var start)) TxtOpenAt.Text = start.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture);
        if (ReportScheduleInput.TryParse(reports[0].EndDate, true, out var end)) TxtCloseAt.Text = end.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture);
    }

    internal bool TryGetRange(out DateTime openAt, out DateTime closeAt)
    {
        openAt = closeAt = default;
        string error;
        if (!ReportScheduleInput.TryParse(TxtOpenAt.Text, false, out openAt)) error = "Thời gian mở không hợp lệ. Dùng định dạng dd/MM/yyyy HH:mm:ss.";
        else if (!ReportScheduleInput.TryParse(TxtCloseAt.Text, true, out closeAt)) error = "Thời gian kết thúc không hợp lệ. Dùng định dạng dd/MM/yyyy HH:mm:ss.";
        else error = ReportScheduleInput.Validate(openAt, closeAt, DateTime.Now);
        TxtError.Text = error;
        TxtError.IsVisible = error.Length > 0;
        return error.Length == 0;
    }
    private void OnConfirmClick(object? sender, RoutedEventArgs e)
    {
        if (!TryGetRange(out var start, out var end)) return;
        OpenAt = start; CloseAt = end; IsConfirmed = true; Close(true);
    }
    private void OnCancelClick(object? sender, RoutedEventArgs e) => Close(false);
}
