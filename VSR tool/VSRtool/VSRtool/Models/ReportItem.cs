using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace VSRtool.Models;

public class ReportItem : INotifyPropertyChanged
{
    private bool _isSelected;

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

    public string ObjId { get; set; } = string.Empty;
    public string ObjCode { get; set; } = string.Empty;
    public string ObjName { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string SubmitType { get; set; } = "1"; // 1: Ngày/Đột xuất, 2: Tháng, 3: Quý, 4: Năm, 6: Tuần, 8: 6 Tháng
    public string PeriodTypeName { get; set; } = string.Empty;
    public string ObjType { get; set; } = "1"; // 1: Nhập liệu, 3: Tổng hợp

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    public string DisplayText
    {
        get
        {
            var code = (ObjCode ?? "").Trim();
            var name = (ObjName ?? "").Trim();

            if (string.IsNullOrWhiteSpace(code))
                return string.IsNullOrWhiteSpace(name) ? ObjId : name;

            // Strip redundant leading code prefix from name
            bool stripped;
            do
            {
                stripped = false;
                name = name.Trim();
                if (name.StartsWith(code, StringComparison.OrdinalIgnoreCase))
                {
                    var after = name.Substring(code.Length).TrimStart();
                    if (after.Length == 0)
                    {
                        name = "";
                        stripped = true;
                    }
                    else if (after.StartsWith("-") || after.StartsWith("–") || after.StartsWith("—") || after.StartsWith(":") || after.StartsWith("_"))
                    {
                        name = after.Substring(1).TrimStart();
                        stripped = true;
                    }
                    else if (name.Length > code.Length && char.IsWhiteSpace(name[code.Length]))
                    {
                        name = after;
                        stripped = true;
                    }
                }
            } while (stripped && !string.IsNullOrWhiteSpace(name));

            if (string.IsNullOrWhiteSpace(name) || name.Equals(code, StringComparison.OrdinalIgnoreCase))
                return code;

            return $"{code} - {name}";
        }
    }

    public override string ToString() => DisplayText;
}
