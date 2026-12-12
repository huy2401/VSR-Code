using System.Collections.Specialized;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using VSR.ViewModels;

namespace VSR.Views;

public partial class ReportAssignmentPanel : UserControl
{
    private ReportAssignmentViewModel? _subscribed;

    public ReportAssignmentPanel()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (_subscribed != null) _subscribed.Logs.CollectionChanged -= OnLogsChanged;
            _subscribed = ViewModel;
            if (_subscribed != null) _subscribed.Logs.CollectionChanged += OnLogsChanged;
        };
    }

    private ReportAssignmentViewModel? ViewModel => DataContext as ReportAssignmentViewModel;

    private void OnLogsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Add && e.NewItems?[0] is { } item)
            LogList.ScrollIntoView(item);
    }

    private void OnSelectAllClick(object? sender, RoutedEventArgs e) => ViewModel?.SetAllSelected(true);
    private void OnDeselectAllClick(object? sender, RoutedEventArgs e) => ViewModel?.SetAllSelected(false);
    private void OnClearLogClick(object? sender, RoutedEventArgs e) => ViewModel?.Logs.Clear();

    /// <summary>Nút Giao/Thu hồi nằm trên thanh tiêu đề của mục.</summary>
    internal async Task RunCurrentAsync()
    {
        if (ViewModel is not { IsBusy: false } vm || TopLevel.GetTopLevel(this) is not Window owner) return;
        var (run, summary, error) = vm.Prepare();
        if (run == null)
        {
            vm.Log("⚠️ " + error);
            await ShowMessageAsync(owner, "Chưa thể thực hiện", error, null);
            return;
        }
        var title = vm.IsRevoke ? "Xác nhận thu hồi báo cáo" : "Xác nhận giao báo cáo";
        if (!await ShowMessageAsync(owner, title, summary, vm.IsRevoke ? "Thu hồi" : "Giao báo cáo")) return;
        await vm.RunAsync(run);
    }

    /// <summary>Hộp thoại thông báo / xác nhận. confirmText = null: chỉ có nút Đóng.</summary>
    internal static async Task<bool> ShowMessageAsync(Window owner, string title, string message, string? confirmText)
    {
        var confirmed = false;
        var dialog = new Window
        {
            Title = title, Width = 520, SizeToContent = SizeToContent.Height, CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Brushes.White, Icon = owner.Icon
        };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right };
        var close = new Button { Content = confirmText == null ? "Đóng" : "Hủy", MinWidth = 90 };
        close.Click += (_, _) => dialog.Close();
        buttons.Children.Add(close);
        if (confirmText != null)
        {
            var ok = new Button
            {
                Content = confirmText, MinWidth = 120, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White,
                Background = new SolidColorBrush(Color.Parse(confirmText == "Thu hồi" ? "#DC2626" : "#2563EB"))
            };
            ok.Click += (_, _) => { confirmed = true; dialog.Close(); };
            buttons.Children.Add(ok);
        }
        dialog.Content = new StackPanel
        {
            Margin = new Avalonia.Thickness(20), Spacing = 16,
            Children =
            {
                new TextBlock { Text = title, FontSize = 16, FontWeight = FontWeight.Bold, Foreground = new SolidColorBrush(Color.Parse("#1E293B")) },
                new SelectableTextBlock { Text = message, TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(Color.Parse("#334155")) },
                buttons
            }
        };
        await dialog.ShowDialog(owner);
        return confirmed;
    }
}
