using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using VSR.Models;
using VSR.Services;

namespace VSR.Views;

/// <summary>Tab "Thống kê tình hình thực hiện" (SRC018): đơn vị hiện tại + các đơn vị con trực tiếp. Chỉ đọc.</summary>
public partial class ReportStatisticsView : UserControl
{
    private readonly ReportStatisticsService _service = new();
    private CancellationTokenSource? _cts;

    public ReportStatisticsView()
    {
        InitializeComponent();
        var today = DateTime.Today;
        DpFrom.SelectedDate = new DateTime(today.Year, 1, 1); // mặc định: từ đầu năm đến hiện tại
        DpTo.SelectedDate = today;
    }

    public AuthSession? Session { get; private set; }
    internal IReadOnlyList<ReportStatisticsRow>? Rows { get; private set; }

    /// <summary>Gắn phiên; true khi vừa gắn mới (cần tải).</summary>
    public bool Attach(AuthSession session)
    {
        if (ReferenceEquals(Session, session)) return false;
        Detach();
        Session = session;
        return true;
    }

    public void Detach()
    {
        _cts?.Cancel();
        Session = null;
        Rows = null;
        StatsGrid.ItemsSource = null;
        TxtStatus.Text = "";
    }

    private async void OnLoadClick(object? sender, RoutedEventArgs e) => await LoadAsync();

    public async Task LoadAsync()
    {
        var session = Session;
        if (session == null) return;
        var from = DpFrom.SelectedDate?.Date ?? new DateTime(DateTime.Today.Year, 1, 1);
        var to = DpTo.SelectedDate?.Date ?? DateTime.Today;
        if (from > to) { TxtStatus.Text = "❌ Từ ngày phải nhỏ hơn hoặc bằng Đến ngày."; return; }
        _cts?.Cancel();
        var cts = _cts = new CancellationTokenSource();
        BtnLoad.IsEnabled = false;
        TxtStatus.Text = "Đang tải thống kê...";
        try
        {
            var rows = await _service.LoadAsync(session, from, to, cts.Token);
            if (cts.IsCancellationRequested || !ReferenceEquals(Session, session)) return;
            Rows = rows;
            StatsGrid.ItemsSource = rows;
            TxtStatus.Text = rows.Count == 0 ? "Không có dữ liệu thống kê." : $"{rows.Count} đơn vị (gồm đơn vị hiện tại và đơn vị con trực tiếp).";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (ReferenceEquals(Session, session))
                TxtStatus.Text = "❌ " + IocResponse.FormatExceptionError(ex, "Không tải được thống kê");
        }
        finally { if (ReferenceEquals(_cts, cts)) BtnLoad.IsEnabled = true; }
    }
}
