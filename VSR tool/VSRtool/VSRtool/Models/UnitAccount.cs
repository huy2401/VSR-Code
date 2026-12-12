using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace VSRtool.Models;

public class UnitAccount : INotifyPropertyChanged
{
    private bool _isSelected = true;

    [JsonPropertyName("ma_don_vi")]
    public string MaDonVi { get; set; } = string.Empty;

    [JsonPropertyName("username")]
    public string Username { get; set; } = string.Empty;

    [JsonPropertyName("password")]
    public string Password { get; set; } = string.Empty;

    public string OrgName { get; set; } = string.Empty;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected != value)
            {
                _isSelected = value;
                OnPropertyChanged();
            }
        }
    }

    public string DisplayText
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(MaDonVi))
            {
                return $"{OrgName} ({MaDonVi}) - [{Username}]";
            }
            return $"{OrgName} - [{Username}]";
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

