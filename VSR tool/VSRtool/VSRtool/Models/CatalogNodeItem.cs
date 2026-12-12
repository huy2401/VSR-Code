using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace VSRtool.Models;

public class CatalogNodeItem : INotifyPropertyChanged
{
    private bool _isChecked;
    private bool _isExpanded;

    public string FieldId { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string ParentId { get; set; } = string.Empty;
    public int Level { get; set; } = 0;

    public CatalogNodeItem? Parent { get; set; }
    public ObservableCollection<CatalogNodeItem> Children { get; set; } = new();

    public bool HasChildren => Children.Count > 0;

    public string DisplayText => string.IsNullOrWhiteSpace(Code) ? Name : $"[{Code}] {Name}";

    public bool IsExpanded
    {
        get => _isExpanded;
        set
        {
            if (_isExpanded != value)
            {
                _isExpanded = value;
                OnPropertyChanged();
            }
        }
    }

    public bool IsChecked
    {
        get => _isChecked;
        set
        {
            if (_isChecked != value)
            {
                SetCheckedInternal(value, cascadeDown: true, cascadeUp: true);
            }
        }
    }

    public void SetCheckedInternal(bool value, bool cascadeDown, bool cascadeUp)
    {
        _isChecked = value;
        OnPropertyChanged(nameof(IsChecked));

        // Cascade down to all children
        if (cascadeDown)
        {
            foreach (var child in Children)
            {
                child.SetCheckedInternal(value, cascadeDown: true, cascadeUp: false);
            }
        }

        // Unchecking a child must uncheck ancestors so parent isn't deleted while children remain
        if (cascadeUp && !value && Parent != null)
        {
            Parent.SetCheckedInternal(false, cascadeDown: false, cascadeUp: true);
        }
    }

    /// <summary>
    /// Collects this node and all its descendants in bottom-up order (deepest leaves first, parent last).
    /// </summary>
    public List<CatalogNodeItem> GetAllDescendantsBottomUp()
    {
        var list = new List<CatalogNodeItem>();
        foreach (var child in Children)
        {
            list.AddRange(child.GetAllDescendantsBottomUp());
        }
        list.Add(this);
        return list;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
