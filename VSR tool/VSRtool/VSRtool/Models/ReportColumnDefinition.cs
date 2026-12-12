using System;

namespace VSRtool.Models;

public class ReportColumnDefinition
{
    public string AttrId { get; set; } = string.Empty;
    public string AttrCode { get; set; } = string.Empty;
    public string HeaderName { get; set; } = string.Empty;
    public string ColumnName { get; set; } = string.Empty;
    public string DataType { get; set; } = "TEXT";
    public string FieldKey { get; set; } = string.Empty;
    public string FldCode { get; set; } = string.Empty;
    public int OrderIndex { get; set; } = 0;

    public override string ToString() => $"{ColumnName} ({DataType}) - {HeaderName}";
}
