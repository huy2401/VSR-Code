using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using VSRtool.Services;

namespace VSRtool.Models;

public class OrgItem : INotifyPropertyChanged
{
    public const string DataEntryReportType = "Nhập liệu";
    public const string ParentChildReportType = "Tổng hợp cha con";
    private static readonly IReadOnlyList<string> ReportTypeOptions =
        Array.AsReadOnly(new[] { DataEntryReportType, ParentChildReportType });

    private bool _isSelected;
    private string _assignmentReportType = DataEntryReportType;

    private string _orgCode = string.Empty;
    private string _orgName = string.Empty;

    public string OrgId { get; set; } = string.Empty;

    public string OrgCode
    {
        get => _orgCode;
        set
        {
            if (_orgCode != value)
            {
                _orgCode = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(DisplayText));
            }
        }
    }

    public string OrgName
    {
        get => _orgName;
        set
        {
            if (_orgName != value)
            {
                _orgName = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(DisplayText));
            }
        }
    }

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

    public IReadOnlyList<string> AssignmentReportTypes => ReportTypeOptions;

    public string AssignmentReportType
    {
        get => _assignmentReportType;
        set
        {
            if ((value == DataEntryReportType || value == ParentChildReportType) && _assignmentReportType != value)
            {
                _assignmentReportType = value;
                OnPropertyChanged();
            }
        }
    }

    public string CleanName => OrgHelper.CleanOrgName(OrgName);

    public string DisplayText
    {
        get
        {
            var clean = CleanName;
            return string.IsNullOrWhiteSpace(OrgCode)
                ? clean
                : $"{clean} ({OrgCode})";
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    public override string ToString() => OrgHelper.CleanOrgName(OrgName);
}
