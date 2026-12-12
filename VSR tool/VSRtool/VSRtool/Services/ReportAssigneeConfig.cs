using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using VSRtool.Models;

namespace VSRtool.Services;

/// <summary>Report code -> assigning organization -> default recipients.</summary>
public sealed class ReportAssigneeConfig
{
    private readonly JsonElement _defaults;

    private ReportAssigneeConfig(JsonElement defaults) => _defaults = defaults;

    public static ReportAssigneeConfig Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
            throw new JsonException("config.json phải là một đối tượng JSON.");
        if (!(document.RootElement.TryGetProperty("default_assignees", out var defaults)
              || document.RootElement.TryGetProperty("DefaultAssignees", out defaults))
            || defaults.ValueKind != JsonValueKind.Object)
            throw new JsonException("config.json phải có đối tượng default_assignees.");

        foreach (var report in defaults.EnumerateObject())
        {
            if (report.Value.ValueKind == JsonValueKind.Object)
            {
                foreach (var assigner in report.Value.EnumerateObject())
                    ValidateUnits(assigner.Value);
            }
            else
            {
                // Continue to support the original report -> recipient array format.
                ValidateUnits(report.Value);
            }
        }
        return new ReportAssigneeConfig(defaults.Clone());
    }

    private static void ValidateUnits(JsonElement units)
    {
        if (units.ValueKind != JsonValueKind.Array
            || units.EnumerateArray().Any(unit => unit.ValueKind != JsonValueKind.String))
            throw new JsonException("Danh sách đơn vị trong config.json phải là mảng tên/mã đơn vị.");
    }

    public static ReportAssigneeConfig Load(Action<string>? log = null)
        => LoadFromDirectory(AppDomain.CurrentDomain.BaseDirectory, log);

    public static string GetConfigPath(string baseDirectory)
    {
        // Luôn đọc config.json nằm cạnh VSRtool.exe.
        return Path.Combine(Path.GetFullPath(baseDirectory), "config.json");
    }

    public static ReportAssigneeConfig LoadFromDirectory(string baseDirectory, Action<string>? log = null)
    {
        var path = GetConfigPath(baseDirectory);
        try
        {
            var config = Parse(File.ReadAllText(path));
            log?.Invoke($"📄 Đọc cấu hình đơn vị: {path}");
            return config;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            log?.Invoke($"⚠️ Không đọc được cấu hình đơn vị [{path}]: {ex.Message}");
        }
        return Parse("{\"default_assignees\":{}}");
    }

    public IReadOnlyList<string> GetUnits(string reportCode, OrgItem? assigner)
        => Resolve(reportCode, assigner).Units;

    private (bool Scoped, IReadOnlyList<string> Units) Resolve(string reportCode, OrgItem? assigner)
    {
        foreach (var report in _defaults.EnumerateObject())
        {
            if (!string.Equals(report.Name, reportCode, StringComparison.OrdinalIgnoreCase)) continue;
            if (report.Value.ValueKind == JsonValueKind.Array)
                return (false, ReadUnits(report.Value));

            if (assigner != null)
            {
                foreach (var entry in report.Value.EnumerateObject())
                    if (IsExactOrgMatch(assigner, entry.Name))
                        return (true, ReadUnits(entry.Value));
            }
            return (true, Array.Empty<string>());
        }
        return (_defaults.EnumerateObject().Any(report => report.Value.ValueKind == JsonValueKind.Object),
            Array.Empty<string>());
    }

    private static string[] ReadUnits(JsonElement units) => units.EnumerateArray()
        .Select(unit => unit.GetString()!.Trim()).Where(unit => unit.Length > 0).ToArray();

    public void Apply(IEnumerable<OrgItem> recipients, string reportCode, OrgItem? assigner,
        bool preserveApiSelection = false)
    {
        var defaults = Resolve(reportCode, assigner);
        foreach (var org in recipients)
            org.IsSelected = (!defaults.Scoped && preserveApiSelection && org.IsSelected)
                || defaults.Units.Any(unit => IsExactOrgMatch(org, unit));
    }

    // Match the whole name/code/ID, allowing API hierarchy prefixes and differences in casing.
    // Never use substring or alias matching to automatically select recipients.
    public static bool IsExactOrgMatch(OrgItem org, string target)
    {
        if (string.IsNullOrWhiteSpace(target)) return false;
        var value = target.Trim();
        return string.Equals(org.OrgId, value, StringComparison.OrdinalIgnoreCase)
            || string.Equals(org.OrgCode, value, StringComparison.OrdinalIgnoreCase)
            || string.Equals(org.OrgName.Trim(), value, StringComparison.OrdinalIgnoreCase)
            || string.Equals(org.CleanName, value, StringComparison.OrdinalIgnoreCase);
    }

    // The notifications tab has no assigning-unit selector; retain its report-wide defaults.
    public Dictionary<string, List<string>> GetReportWideDefaults() => _defaults.EnumerateObject()
        .ToDictionary(report => report.Name,
            report => (report.Value.ValueKind == JsonValueKind.Array
                ? ReadUnits(report.Value)
                : report.Value.EnumerateObject().SelectMany(entry => ReadUnits(entry.Value)))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList(), StringComparer.OrdinalIgnoreCase);
}
