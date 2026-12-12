using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using VSR.Helpers;
using VSR.Models;

namespace VSR.Views;

/// <summary>
/// Đánh dấu ô mới thay đổi cho các cột cố định khai báo trong XAML (STT, Mã, Tên, ĐVT).
/// Cột số liệu động tự làm việc này trong ReportGridColumnBuilder. Tag của ô là mã cột.
/// </summary>
public static class ReportCellMarkBehavior
{
    public static readonly AttachedProperty<bool> EnabledProperty =
        AvaloniaProperty.RegisterAttached<TextBox, bool>("Enabled", typeof(ReportCellMarkBehavior));

    public static bool GetEnabled(TextBox box) => box.GetValue(EnabledProperty);
    public static void SetEnabled(TextBox box, bool value) => box.SetValue(EnabledProperty, value);

    static ReportCellMarkBehavior() => EnabledProperty.Changed.AddClassHandler<TextBox>((box, e) =>
    {
        if (e.NewValue is true) Attach(box);
    });

    private static void Attach(TextBox box)
    {
        IndicatorItem? current = null;
        bool painted = false;

        void Paint()
        {
            bool marked = current != null && box.Tag is string key && current.IsExternallyUpdated(key);
            if (!marked && !painted) return;
            painted = marked;
            box.BorderBrush = CellBrushes.Get(marked ? "#16A34A" : "#CBD5E1");
            box.Background = CellBrushes.Get(marked ? "#F0FDF4" : "#FFFFFF");
            box.BorderThickness = new Thickness(marked ? 1.5 : 1);
        }

        void OnItemChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == $"Ext_{box.Tag}") Paint();
        }

        void Bind()
        {
            if (current != null) current.PropertyChanged -= OnItemChanged;
            current = box.DataContext as IndicatorItem;
            if (current != null) current.PropertyChanged += OnItemChanged;
            Paint();
        }

        box.DataContextChanged += (_, _) => Bind();
        // Enabled được gán trước Tag trong XAML nên tô lại khi Tag có giá trị.
        box.PropertyChanged += (_, e) => { if (e.Property == Control.TagProperty) Paint(); };
        Bind();
    }
}
