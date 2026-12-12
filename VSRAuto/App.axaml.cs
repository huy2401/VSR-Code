using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace VSRAuto;

public partial class App : Application
{
    /// <summary>Cửa sổ mở khi khởi động; bản chạy ngầm thay bằng thông báo ở góc màn hình.</summary>
    public static Func<Avalonia.Controls.Window> CreateMainWindow { get; set; } = () => new MainWindow();

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = CreateMainWindow();
        base.OnFrameworkInitializationCompleted();
    }
}
