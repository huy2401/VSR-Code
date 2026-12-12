using System;

namespace VSRtool.Models;

public class BackupLogItem
{
    public string TimeString { get; set; } = DateTime.Now.ToString("HH:mm:ss");
    public string ReportCode { get; set; } = string.Empty;
    public string Period { get; set; } = string.Empty;
    public string OrgCode { get; set; } = string.Empty;
    public string OrgName { get; set; } = string.Empty;
    public int TotalRows { get; set; }
    public int InsertedRows { get; set; }
    public int UpdatedRows { get; set; }
    public string Status { get; set; } = "SUCCESS"; // SUCCESS, WARNING, FAILED, INFO
    public string Message { get; set; } = string.Empty;
    public double DurationSeconds { get; set; }

    public string StatusBadgeColor => Status switch
    {
        "SUCCESS" => "#10B981", // Green
        "WARNING" => "#F59E0B", // Amber
        "FAILED" => "#EF4444",  // Red
        _ => "#3B82F6"          // Blue/Info
    };
}
