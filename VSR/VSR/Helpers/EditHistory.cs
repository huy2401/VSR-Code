using System.Collections.Generic;
using VSR.Models;

namespace VSR.Helpers;

public sealed class EditHistory
{
    public class CellEditRecord
    {
        public IndicatorItem Item { get; set; } = null!;
        public string ColKey { get; set; } = string.Empty;
        public string OldValue { get; set; } = string.Empty;
        public string NewValue { get; set; } = string.Empty;
        /// <summary>Ô được đánh dấu "mới thay đổi" cùng thao tác này (dán): Undo bỏ dấu, Redo đánh lại.</summary>
        public bool Highlight { get; set; }
        public bool WasHighlighted { get; set; }
    }

    public class UndoBatch
    {
        public List<CellEditRecord> Records { get; } = new();
    }

    private readonly Stack<UndoBatch> _undoHistory = new();
    private readonly Stack<UndoBatch> _redoHistory = new();

    public void Clear()
    {
        _undoHistory.Clear();
        _redoHistory.Clear();
    }

    public void RecordSingleEdit(IndicatorItem item, string colKey, string oldValue, string newValue)
    {
        if (oldValue == newValue) return;
        var batch = new UndoBatch();
        batch.Records.Add(new CellEditRecord
        {
            Item = item,
            ColKey = colKey,
            OldValue = oldValue ?? string.Empty,
            NewValue = newValue ?? string.Empty
        });
        _undoHistory.Push(batch);
        _redoHistory.Clear();
    }

    public void RecordBatchEdit(UndoBatch batch)
    {
        if (batch.Records.Count == 0) return;
        _undoHistory.Push(batch);
        _redoHistory.Clear();
    }

    public bool Undo(out IndicatorItem? affectedItem, out string? affectedColKey)
    {
        affectedItem = null;
        affectedColKey = null;
        if (_undoHistory.Count == 0) return false;
        var batch = _undoHistory.Pop();
        _redoHistory.Push(batch);

        foreach (var record in batch.Records)
        {
            record.Item.SetColumnValue(record.ColKey, record.OldValue);
            if (record.Highlight && !record.WasHighlighted) record.Item.ClearExternallyUpdated(record.ColKey);
            affectedItem = record.Item;
            affectedColKey = record.ColKey;
        }
        return true;
    }

    public bool Undo() => Undo(out _, out _);

    public bool Redo(out IndicatorItem? affectedItem, out string? affectedColKey)
    {
        affectedItem = null;
        affectedColKey = null;
        if (_redoHistory.Count == 0) return false;
        var batch = _redoHistory.Pop();
        _undoHistory.Push(batch);

        foreach (var record in batch.Records)
        {
            record.Item.SetColumnValue(record.ColKey, record.NewValue);
            if (record.Highlight) record.Item.MarkExternallyUpdated(record.ColKey);
            affectedItem = record.Item;
            affectedColKey = record.ColKey;
        }
        return true;
    }

    public bool Redo() => Redo(out _, out _);

}
