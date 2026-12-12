using Avalonia.Controls;
using Avalonia.Interactivity;
using VSRtool.ViewModels;

namespace VSRtool;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContext = new MainViewModel();
    }

    private MainViewModel? VM => DataContext as MainViewModel;

    // Login handlers
    private async void OnLoginButtonClick(object? sender, RoutedEventArgs e)
    {
        if (VM != null)
        {
            await VM.ExecuteLoginAsync();
        }
    }

    private void OnLogoutClick(object? sender, RoutedEventArgs e)
    {
        VM?.Logout();
    }

    private async void OnReloadClick(object? sender, RoutedEventArgs e)
    {
        if (VM != null)
        {
            await VM.ReloadAllAsync();
        }
    }

    // Tab 1: Assign Report handlers
    private async void OnStartAssignClick(object? sender, RoutedEventArgs e)
    {
        if (VM?.AssignVM != null)
        {
            await VM.AssignVM.StartAssignAsync();
        }
    }

    private void OnCancelAssignClick(object? sender, RoutedEventArgs e)
    {
        VM?.AssignVM.CancelAssign();
    }

    private void OnSelectAllAssignOrgsClick(object? sender, RoutedEventArgs e)
    {
        VM?.AssignVM.SelectAllOrgs();
    }

    private void OnDeselectAllAssignOrgsClick(object? sender, RoutedEventArgs e)
    {
        VM?.AssignVM.DeselectAllOrgs();
    }

    private void OnClearAssignLogClick(object? sender, RoutedEventArgs e)
    {
        VM?.AssignVM.ClearLog();
    }

    // Tab 2: Revoke Report handlers
    private async void OnStartRevokeClick(object? sender, RoutedEventArgs e)
    {
        if (VM?.RevokeVM != null)
        {
            await VM.RevokeVM.StartRevokeAsync();
        }
    }

    private void OnCancelRevokeClick(object? sender, RoutedEventArgs e)
    {
        VM?.RevokeVM.CancelRevoke();
    }

    private void OnSelectAllRevokeOrgsClick(object? sender, RoutedEventArgs e)
    {
        VM?.RevokeVM.SelectAllOrgs();
    }

    private void OnDeselectAllRevokeOrgsClick(object? sender, RoutedEventArgs e)
    {
        VM?.RevokeVM.DeselectAllOrgs();
    }

    private void OnClearRevokeLogClick(object? sender, RoutedEventArgs e)
    {
        VM?.RevokeVM.ClearLog();
    }

    // Tab 3: Catalog Manager handlers
    private async void OnLoadCatalogTreeClick(object? sender, RoutedEventArgs e)
    {
        if (VM?.CatalogVM != null)
        {
            await VM.CatalogVM.LoadCatalogTreeAsync();
        }
    }

    private void OnSelectAllCatalogClick(object? sender, RoutedEventArgs e)
    {
        VM?.CatalogVM.SelectAll();
    }

    private void OnDeselectAllCatalogClick(object? sender, RoutedEventArgs e)
    {
        VM?.CatalogVM.DeselectAll();
    }

    private void OnExpandAllCatalogClick(object? sender, RoutedEventArgs e)
    {
        VM?.CatalogVM.ExpandAll();
    }

    private void OnCollapseAllCatalogClick(object? sender, RoutedEventArgs e)
    {
        VM?.CatalogVM.CollapseAll();
    }

    private async void OnDeleteCatalogNodesClick(object? sender, RoutedEventArgs e)
    {
        if (VM?.CatalogVM != null)
        {
            await VM.CatalogVM.DeleteCheckedNodesAsync();
        }
    }

    private void OnClearCatalogLogClick(object? sender, RoutedEventArgs e)
    {
        VM?.CatalogVM.ClearLog();
    }

    // Tab 4: Save Data to DB handlers
    private async void OnTestDbConnectionClick(object? sender, RoutedEventArgs e)
    {
        if (VM?.SaveDbVM != null)
        {
            await VM.SaveDbVM.TestDbConnectionAsync(silent: false);
        }
    }

    private async void OnEnsureTablesClick(object? sender, RoutedEventArgs e)
    {
        if (VM?.SaveDbVM != null)
        {
            await VM.SaveDbVM.EnsureTablesAsync();
        }
    }

    private void OnSelectAllSaveDbOrgsClick(object? sender, RoutedEventArgs e)
    {
        VM?.SaveDbVM.SelectAllOrgs();
    }

    private void OnDeselectAllSaveDbOrgsClick(object? sender, RoutedEventArgs e)
    {
        VM?.SaveDbVM.DeselectAllOrgs();
    }

    private async void OnStartSaveDbBackupClick(object? sender, RoutedEventArgs e)
    {
        if (VM?.SaveDbVM != null)
        {
            await VM.SaveDbVM.StartBackupAsync();
        }
    }

    private void OnStopSaveDbBackupClick(object? sender, RoutedEventArgs e)
    {
        VM?.SaveDbVM.StopBackup();
    }

    private void OnClearSaveDbLogClick(object? sender, RoutedEventArgs e)
    {
        VM?.SaveDbVM.ClearLogs();
    }

    // Tab 5: Write Data from DB to Report handlers
    private async void OnTestWriteDbConnectionClick(object? sender, RoutedEventArgs e)
    {
        if (VM?.WriteDbVM != null)
        {
            await VM.WriteDbVM.TestDbConnectionAsync(silent: false);
        }
    }

    private void OnSelectAllWriteDbOrgsClick(object? sender, RoutedEventArgs e)
    {
        VM?.WriteDbVM.SelectAllOrgs();
    }

    private void OnDeselectAllWriteDbOrgsClick(object? sender, RoutedEventArgs e)
    {
        VM?.WriteDbVM.DeselectAllOrgs();
    }

    private async void OnStartWriteDbClick(object? sender, RoutedEventArgs e)
    {
        if (VM?.WriteDbVM != null)
        {
            await VM.WriteDbVM.StartWriteDbAsync();
        }
    }

    private void OnStopWriteDbClick(object? sender, RoutedEventArgs e)
    {
        VM?.WriteDbVM.StopExecution();
    }

    private void OnClearWriteDbLogClick(object? sender, RoutedEventArgs e)
    {
        VM?.WriteDbVM.ClearLogs();
    }

    // Tab 6: Delete Notifications handlers
    private void OnSelectAllDeleteNotifAccountsClick(object? sender, RoutedEventArgs e)
    {
        VM?.DeleteNotifVM.SelectAllAccounts();
    }

    private void OnDeselectAllDeleteNotifAccountsClick(object? sender, RoutedEventArgs e)
    {
        VM?.DeleteNotifVM.DeselectAllAccounts();
    }

    private async void OnStartDeleteNotificationsClick(object? sender, RoutedEventArgs e)
    {
        if (VM?.DeleteNotifVM != null)
        {
            await VM.DeleteNotifVM.StartDeleteNotificationsAsync();
        }
    }

    private void OnStopDeleteNotificationsClick(object? sender, RoutedEventArgs e)
    {
        VM?.DeleteNotifVM.StopExecution();
    }

    private void OnClearDeleteNotifLogClick(object? sender, RoutedEventArgs e)
    {
        VM?.DeleteNotifVM.ClearLogs();
    }

}
