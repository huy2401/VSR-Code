using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace VSRtool.Models;

public class UnitNotificationSummary : INotifyPropertyChanged
{
    private bool _isSelected = true;
    private int _totalFound = 0;
    private int _deletedCount = 0;
    private string _status = "Chờ xử lý";
    private string _username = string.Empty;
    private bool _hasAccount = false;

    public OrgItem Org { get; set; } = new();

    public string OrgName => Org.OrgName;
    public string OrgCode => Org.OrgCode;
    public string OrgId => Org.OrgId;
    public string CleanName => Org.CleanName;

    public bool IsSelected
    {
        get => _isSelected;
        set => SetField(ref _isSelected, value);
    }

    public string Username
    {
        get => _username;
        set => SetField(ref _username, value);
    }

    public bool HasAccount
    {
        get => _hasAccount;
        set => SetField(ref _hasAccount, value);
    }

    public int TotalFound
    {
        get => _totalFound;
        set => SetField(ref _totalFound, value);
    }

    public int DeletedCount
    {
        get => _deletedCount;
        set => SetField(ref _deletedCount, value);
    }

    public string Status
    {
        get => _status;
        set => SetField(ref _status, value);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    protected bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }
}
