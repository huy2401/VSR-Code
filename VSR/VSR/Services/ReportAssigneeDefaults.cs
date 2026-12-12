using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace VSR.Services;

/// <summary>
/// Đơn vị nhận mặc định theo mã biểu mẫu, đọc từ <c>config.json</c> đặt cạnh VSR.exe (cùng định dạng VSR Tool):
/// <c>"default_assignees": { "MÃ_BIỂU": ["Đơn vị", ...] }</c> hoặc <c>{ "MÃ_BIỂU": { "Đơn vị giao": ["Đơn vị", ...] } }</c>.
/// Chỉ so khớp nguyên tên/mã/ID đơn vị, không so khớp một phần.
/// </summary>
public sealed class ReportAssigneeDefaults
{
    private readonly Dictionary<string, JsonElement> _reports;
    public static ReportAssigneeDefaults Empty { get; } = new(new Dictionary<string, JsonElement>());

    private ReportAssigneeDefaults(Dictionary<string, JsonElement> reports) => _reports = reports;

    public static ReportAssigneeDefaults Load()
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "config.json");
            return File.Exists(path) ? Parse(File.ReadAllText(path)) : Empty;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return Empty; }
    }

    public static ReportAssigneeDefaults Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Object ||
            !doc.RootElement.TryGetProperty("default_assignees", out var defaults) || defaults.ValueKind != JsonValueKind.Object)
            return Empty;
        return new ReportAssigneeDefaults(defaults.EnumerateObject()
            .GroupBy(p => p.Name.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Value.Clone(), StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>Danh sách tên/mã đơn vị mặc định; null nếu biểu mẫu không có cấu hình.</summary>
    public IReadOnlyList<string>? GetUnits(string reportCode, string assignerName, string assignerId)
    {
        if (string.IsNullOrWhiteSpace(reportCode) || !_reports.TryGetValue(reportCode.Trim(), out var value)) return null;
        if (value.ValueKind == JsonValueKind.Array) return Read(value);
        if (value.ValueKind != JsonValueKind.Object) return null;
        foreach (var entry in value.EnumerateObject())
        {
            var name = entry.Name.Trim();
            if (string.Equals(name, assignerId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, assignerName.Trim(), StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, ReportAssignmentService.CleanOrgName(assignerName), StringComparison.OrdinalIgnoreCase))
                return Read(entry.Value);
        }
        return Array.Empty<string>();
    }

    public static bool Matches(AssignmentOrg org, string unit)
    {
        var u = unit.Trim();
        return u.Length > 0 && (string.Equals(org.OrgId, u, StringComparison.OrdinalIgnoreCase)
            || string.Equals(org.Code, u, StringComparison.OrdinalIgnoreCase)
            || string.Equals(org.Name, u, StringComparison.OrdinalIgnoreCase));
    }

    private static string[] Read(JsonElement units) => units.ValueKind != JsonValueKind.Array ? Array.Empty<string>()
        : units.EnumerateArray().Where(u => u.ValueKind == JsonValueKind.String)
            .Select(u => u.GetString()!.Trim()).Where(u => u.Length > 0).ToArray();
}
