using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace VSR.Views;

/// <summary>
/// Thanh cuộn dọc riêng cho lưới chỉ tiêu. Thanh cuộn gốc của DataGrid nằm ở mép phải của lưới, bên trong
/// khung cuộn ngang và khung zoom, nên khi bảng rộng hơn cửa sổ hoặc khi phóng to nó bị đẩy ra ngoài vùng nhìn thấy
/// và không kéo được. Lớp này ẩn thanh gốc (vẫn giữ để DataGrid tính toán) và đồng bộ hai chiều với một thanh cuộn
/// đặt cố định ở mép phải khung nhìn.
/// </summary>
internal sealed class GridVerticalScrollSync : IDisposable
{
    private readonly DataGrid _grid;
    private readonly ScrollBar _outer;
    private ScrollBar? _inner;
    private bool _syncing;
    private static readonly System.Reflection.MethodInfo? RaiseInnerScroll = typeof(ScrollBar).GetMethod("OnScroll",
        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, null, new[] { typeof(ScrollEventType) }, null);

    public GridVerticalScrollSync(DataGrid grid, ScrollBar outer)
    {
        _grid = grid;
        _outer = outer;
        _grid.TemplateApplied += OnTemplateApplied;
        _outer.Scroll += OnOuterScroll;
    }

    internal ScrollBar? Inner => _inner;

    private void OnTemplateApplied(object? sender, TemplateAppliedEventArgs e)
    {
        if (_inner != null) _inner.PropertyChanged -= OnInnerPropertyChanged;
        _inner = e.NameScope.Find<ScrollBar>("PART_VerticalScrollbar");
        if (_inner == null) return;
        // Giữ thanh gốc hoạt động (DataGrid dùng nó để tính vị trí) nhưng không chiếm chỗ và không nhận chuột.
        _inner.MaxWidth = 0;
        _inner.Opacity = 0;
        _inner.IsHitTestVisible = false;
        _inner.PropertyChanged += OnInnerPropertyChanged;
        CopyFromInner();
    }

    private void OnInnerPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == RangeBase.ValueProperty || e.Property == RangeBase.MaximumProperty
            || e.Property == RangeBase.MinimumProperty || e.Property == ScrollBar.ViewportSizeProperty
            || e.Property == Visual.IsVisibleProperty)
            CopyFromInner();
    }

    private void CopyFromInner()
    {
        if (_inner == null || _syncing) return;
        _syncing = true;
        try
        {
            _outer.Minimum = _inner.Minimum;
            _outer.Maximum = _inner.Maximum;
            _outer.ViewportSize = _inner.ViewportSize;
            _outer.SmallChange = _inner.SmallChange;
            _outer.LargeChange = _inner.LargeChange;
            _outer.Value = _inner.Value;
            _outer.IsVisible = _inner.IsVisible && _inner.Maximum > _inner.Minimum;
        }
        finally { _syncing = false; }
    }

    private void OnOuterScroll(object? sender, ScrollEventArgs e)
    {
        if (_inner == null || _syncing) return;
        _syncing = true;
        try
        {
            // Gán Value thôi không làm DataGrid cuộn; DataGrid cuộn khi thanh của nó phát sự kiện Scroll
            // (ScrollBar.OnScroll là protected nên gọi qua reflection; test hồi quy kiểm tra cách này còn hoạt động).
            _inner.Value = Math.Clamp(_outer.Value, _inner.Minimum, _inner.Maximum);
            RaiseInnerScroll?.Invoke(_inner, new object[] { e.ScrollEventType == ScrollEventType.EndScroll ? ScrollEventType.EndScroll : ScrollEventType.ThumbTrack });
        }
        finally { _syncing = false; }
        CopyFromInner();
    }

    public void Dispose()
    {
        _grid.TemplateApplied -= OnTemplateApplied;
        _outer.Scroll -= OnOuterScroll;
        if (_inner != null) _inner.PropertyChanged -= OnInnerPropertyChanged;
    }
}
