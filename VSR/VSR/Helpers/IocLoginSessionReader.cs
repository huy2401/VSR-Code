using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace VSR.Helpers;

internal sealed record LoginSessionValues(string Uuid, string UserId, string OrgId, string OrgType, string TenantId, string UnitName = "");

internal static class IocLoginSessionReader
{
    // Read literal server declarations only; never execute the returned JavaScript.
    internal static LoginSessionValues? Read(string html)
    {
        var fields = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var scriptFields = new List<Dictionary<string, List<string>>>();
        foreach (Match script in Regex.Matches(html, @"<script\b[^>]*>(.*?)</script\s*>", RegexOptions.Singleline | RegexOptions.IgnoreCase))
        {
            var scoped = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            scriptFields.Add(scoped);
            // Preserve quoted strings while removing comments (the IOC shell includes a commented org_id).
            var code = Regex.Replace(script.Groups[1].Value,
                "\"(?:\\\\.|[^\"\\\\])*\"|'(?:\\\\.|[^'\\\\])*'|//[^\\r\\n]*|/\\*[\\s\\S]*?\\*/",
                m => m.Value.StartsWith("//", StringComparison.Ordinal) || m.Value.StartsWith("/*", StringComparison.Ordinal)
                    ? Regex.Replace(m.Value, @"[^\r\n]", " ") : m.Value);
            // SysInfo is rendered by IOC for the authenticated account, unlike names
            // in report lists which may belong to a sender or recipient organization.
            foreach (Match info in Regex.Matches(code,
                "\\b(?:var|let|const)\\s+SysInfo\\s*=\\s*\\{(?<body>[\\s\\S]*?)\\}\\s*;|\"(?:\\\\.|[^\"\\\\])*\"|'(?:\\\\.|[^'\\\\])*'"))
            {
                if (!info.Groups["body"].Success) continue;
                foreach (Match name in Regex.Matches(info.Groups["body"].Value,
                    "\\borg_name\\s*:\\s*(?:\"([^\"\\\\]*)\"|'([^'\\\\]*)')|\"(?:\\\\.|[^\"\\\\])*\"|'(?:\\\\.|[^'\\\\])*'"))
                {
                    if (!name.Groups[1].Success && !name.Groups[2].Success) continue;
                    var value = name.Groups[1].Success ? name.Groups[1].Value : name.Groups[2].Value;
                    if (!fields.TryGetValue("org_name", out var names)) fields["org_name"] = names = new();
                    names.Add(value.Trim());
                }
            }
            foreach (Match declaration in Regex.Matches(code,
                "\\b(?:var|let|const)\\s+(uuid|user_id|org_id|org_type|tenant_id)\\s*=\\s*(?:\"([^\"\\\\]*)\"|'([^'\\\\]*)'|([0-9]+(?:\\.[0-9]+)?))(?=\\s*(?:;|,|$)|[ \\t]*[\\r\\n])" +
                "|\"(?:\\\\.|[^\"\\\\])*\"|'(?:\\\\.|[^'\\\\])*'", RegexOptions.IgnoreCase))
            {
                if (!declaration.Groups[1].Success) continue;
                var name = declaration.Groups[1].Value;
                var value = declaration.Groups[2].Success ? declaration.Groups[2].Value :
                    declaration.Groups[3].Success ? declaration.Groups[3].Value : declaration.Groups[4].Value;
                if (!fields.TryGetValue(name, out var values)) fields[name] = values = new();
                values.Add(value.Trim());
                if (!scoped.TryGetValue(name, out var localValues)) scoped[name] = localValues = new();
                localValues.Add(value.Trim());
            }
        }

        string? ReadUnique(Dictionary<string, List<string>> source, string name, bool numeric, string? fallback = null)
        {
            if (!source.TryGetValue(name, out var values)) return fallback;
            var normalized = values.Select(v => numeric ? NormalizeId(v, name == "org_type") : v).Distinct().ToList();
            return normalized.Count == 1 && !string.IsNullOrWhiteSpace(normalized[0]) ? normalized[0] : null;
        }

        var userId = ReadUnique(fields, "user_id", true);
        var orgId = ReadUnique(fields, "org_id", true);
        var orgType = ReadUnique(fields, "org_type", true, "7");
        var tenantId = ReadUnique(fields, "tenant_id", true, "85");
        // The captured IOC manager has a report UUID and a different shell UUID.
        // Use the UUID declared alongside the actual organization, never the commented shell org_id.
        var scopedUuids = orgId == null ? new List<string?>() : scriptFields
            .Where(s => ReadUnique(s, "org_id", true) == orgId)
            .Select(s => ReadUnique(s, "uuid", false)).Where(u => u != null).Distinct().ToList();
        var uuid = scopedUuids.Count == 1 ? scopedUuids[0] : scopedUuids.Count == 0 ? ReadUnique(fields, "uuid", false) : null;
        if (uuid == null || userId == null || orgId == null || orgType == null || tenantId == null ||
            uuid.Equals("null", StringComparison.OrdinalIgnoreCase) || uuid.Equals("undefined", StringComparison.OrdinalIgnoreCase) ||
            uuid.Any(char.IsWhiteSpace) || uuid.Contains('{') || uuid.Contains('}')) return null;
        var unitName = ReadUnique(fields, "org_name", false) ?? "";
        if (unitName is "null" or "undefined" || unitName.Contains('{') || unitName.Contains('}')) unitName = "";
        return new LoginSessionValues(uuid, userId, orgId, orgType, tenantId, unitName);
    }

    private static string? NormalizeId(string value, bool allowZero) =>
        decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var id) &&
        id == decimal.Truncate(id) && id >= (allowZero ? 0 : 1)
            ? id.ToString("0", CultureInfo.InvariantCulture) : null;
}
