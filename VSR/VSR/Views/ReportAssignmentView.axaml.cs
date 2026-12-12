using System;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using VSR.Models;
using VSR.Services;
using VSR.ViewModels;

namespace VSR.Views;

/// <summary>
/// Mục "Giao báo cáo" trong vùng nội dung của cửa sổ chính (chỉ Admin/Tổng hợp): Giao hàng loạt và Thu hồi hàng loạt.
/// Gắn với một phiên đăng nhập; đổi tài khoản hoặc đăng xuất thì dừng việc đang chạy và bỏ dữ liệu cũ.
/// Chuyển sang tab báo cáo khác chỉ ẩn khung này, việc đang chạy vẫn tiếp tục và nhật ký được giữ lại.
/// </summary>
public partial class ReportAssignmentView : UserControl
{
    private readonly ReportAssignmentService _service = new();
    private ReportAssignmentViewModel? _assign;
    private ReportAssignmentViewModel? _revoke;

    public ReportAssignmentView() => InitializeComponent();

    public AuthSession? Session { get; private set; }
    internal ReportAssignmentViewModel? Assign => _assign;
    internal ReportAssignmentViewModel? Revoke => _revoke;

    /// <summary>Gắn phiên; nếu đã gắn đúng phiên này thì giữ nguyên trạng thái. Trả về true khi vừa gắn mới.</summary>
    public bool Attach(AuthSession session)
    {
        if (ReferenceEquals(Session, session)) return false;
        Detach();
        Session = session;
        var defaults = ReportAssigneeDefaults.Load();
        _assign = new ReportAssignmentViewModel(session, isRevoke: false, _service, defaults);
        _revoke = new ReportAssignmentViewModel(session, isRevoke: true, _service, defaults);
        AssignPanel.DataContext = _assign;
        RevokePanel.DataContext = _revoke;
        TxtSubtitle.Text = $"Giao và thu hồi báo cáo hàng loạt — đơn vị giao: {_assign.AssignOrgText}";
        Tabs.SelectedIndex = 0;
        HeaderActions.DataContext = _assign;
        return true;
    }

    /// <summary>Bỏ phiên hiện tại: dừng việc đang chạy và xóa dữ liệu hiển thị.</summary>
    public void Detach()
    {
        _assign?.Cancel();
        _revoke?.Cancel();
        _assign = _revoke = null;
        Session = null;
        AssignPanel.DataContext = null;
        RevokePanel.DataContext = null;
        HeaderActions.DataContext = null;
        TxtSubtitle.Text = "";
    }

    public async Task LoadFormsAsync()
    {
        var session = Session;
        var assign = _assign;
        var revoke = _revoke;
        if (session == null || assign == null || revoke == null) return;
        assign.Log("Đang tải danh sách biểu mẫu...");
        try
        {
            var forms = await _service.LoadFormsAsync(session);
            if (!ReferenceEquals(Session, session)) return;
            assign.SetForms(forms);
            revoke.SetForms(forms);
            assign.Log($"Đã tải {forms.Count} biểu mẫu.");
        }
        catch (Exception ex)
        {
            if (!ReferenceEquals(Session, session)) return;
            var message = IocResponse.FormatExceptionError(ex, "Không tải được danh sách biểu mẫu");
            assign.Log("❌ " + message);
            revoke.Log("❌ " + message);
        }
    }

    private ReportAssignmentPanel ActivePanel => Tabs.SelectedIndex == 1 ? RevokePanel : AssignPanel;
    private ReportAssignmentViewModel? ActiveViewModel => Tabs.SelectedIndex == 1 ? _revoke : _assign;
    private bool _isRefreshing;

    /// <summary>Nút "Làm mới" trên thanh tiêu đề: tải lại tab con đang mở, giữ biểu mẫu và đơn vị đang chọn.</summary>
    public async Task RefreshAsync()
    {
        var session = Session;
        var vm = ActiveViewModel;
        if (session == null || vm == null || vm.IsBusy || _isRefreshing) return;
        _isRefreshing = true;
        vm.Log("Đang làm mới...");
        try
        {
            var forms = await _service.LoadFormsAsync(session);
            if (!ReferenceEquals(Session, session) || vm.IsBusy) return;
            await vm.ReloadAsync(forms);
            vm.Log($"Đã làm mới: {forms.Count} biểu mẫu.");
        }
        catch (Exception ex)
        {
            if (ReferenceEquals(Session, session))
                vm.Log("❌ " + IocResponse.FormatExceptionError(ex, "Không làm mới được"));
        }
        finally { _isRefreshing = false; }
    }

    private void OnTabChanged(object? sender, SelectionChangedEventArgs e)
    {
        // ComboBox/ListBox bên trong cũng bắn SelectionChanged nổi lên tới đây.
        if (!ReferenceEquals(e.Source, Tabs) || HeaderActions == null) return;
        HeaderActions.DataContext = ActiveViewModel;
    }

    private async void OnRunClick(object? sender, RoutedEventArgs e) => await ActivePanel.RunCurrentAsync();

    private void OnCancelClick(object? sender, RoutedEventArgs e) => ActiveViewModel?.Cancel();
}
