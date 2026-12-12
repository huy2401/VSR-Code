namespace VSRAuto.Engine;

public sealed class AutoFillPreviewRow
{
    /// <summary>Dòng đã khớp: ghi thẳng vào đây, không dò lại theo tên (tên có thể vừa được đổi theo API).</summary>
    public VSR.Models.IndicatorItem? Target { get; set; }
    public string UnitName { get; init; } = string.Empty;
    public string IndicatorCode { get; init; } = string.Empty;
    public string IndicatorName { get; init; } = string.Empty;
    public string ColumnCode { get; init; } = string.Empty;
    public string ColumnName { get; init; } = string.Empty;
    public string OldValue { get; init; } = string.Empty;
    public string NewValue { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
}

public sealed class AutoFillConfig
{
    public string SourceKey { get; set; } = "vbcddh.tasks";
    public string ApiUsername { get; set; } = "userpublicvbcddh";
    public string ProtectedApiPassword { get; set; } = string.Empty;
    public string DefaultReportName { get; set; } = string.Empty;
    public string DefaultPeriodName { get; set; } = string.Empty;
    public int IntervalMinutes { get; set; } = 0;
}
