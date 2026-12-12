using System;
using System.Collections.Generic;
using VSR.Models;

namespace VSR.Services;

// All windows/service instances share the actual IOC write identity. Assignment
// and category are deliberately absent: P220 does not distinguish them either.
internal static class ReportWriteGuard
{
    private static readonly object Gate = new();
    private static readonly HashSet<string> Active = new(StringComparer.OrdinalIgnoreCase);
    internal const string BusyMessage = "Báo cáo này đang được tổng hợp hoặc lưu ở tác vụ khác. Hãy chờ tác vụ đó hoàn tất.";

    internal static string Key(AuthSession session, ReportItem report)
    {
        var endpoint = new Uri(session.ApiUrl).GetLeftPart(UriPartial.Path).TrimEnd('/');
        var org = ResolveTargetOrgId(session, report.TargetOrgId);
        return string.Join("\u001f", endpoint, IocResponse.NormalizeIdString(session.TenantId),
            IocResponse.NormalizeIdString(org), IocResponse.NormalizeIdString(report.ObjId),
            IocResponse.NormalizeIdString(report.TimeId));
    }

    internal static bool ValidId(string? value) => !string.IsNullOrWhiteSpace(value)
        && value.Trim() is not ("0" or "-1") && !value.Equals("null", StringComparison.OrdinalIgnoreCase)
        && !value.Contains('$') && !value.Contains('\u001f');

    // IOC catalog rows can omit ORG_ID or return its empty-selection sentinels.
    // Read, save and aggregation must resolve these to the same login organization.
    // Preserve any explicit nonempty ID, including a different unit: validation
    // must reject an unsafe destination rather than silently redirecting its write.
    internal static string ResolveTargetOrgId(AuthSession session, params string[] candidates)
    {
        foreach (var candidate in candidates)
        {
            var id = IocResponse.NormalizeIdString(candidate);
            if (string.IsNullOrWhiteSpace(id) || id is "0" or "-1" || id.Equals("null", StringComparison.OrdinalIgnoreCase)) continue;
            return id;
        }
        return IocResponse.NormalizeIdString(session.OrgId);
    }

    internal static Lease? TryAcquire(AuthSession session, ReportItem report)
    {
        var key = Key(session, report);
        lock (Gate) return Active.Add(key) ? new Lease(key) : null;
    }

    internal sealed class Lease(string key) : IDisposable
    {
        private bool _disposed;
        internal bool Matches(AuthSession session, ReportItem report)
        {
            lock (Gate) return !_disposed && string.Equals(key, Key(session, report), StringComparison.OrdinalIgnoreCase);
        }
        public void Dispose()
        {
            lock (Gate)
            {
                if (_disposed) return;
                _disposed = true;
                Active.Remove(key);
            }
        }
    }
}
