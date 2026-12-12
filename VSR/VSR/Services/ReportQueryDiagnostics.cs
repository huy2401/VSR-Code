using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using VSR.Models;

namespace VSR.Services;

internal sealed class ReportQueryDiagnostics
{
    private static readonly object FileLock = new();
    private static long _nextId;
    private readonly long _id = Interlocked.Increment(ref _nextId);
    private readonly Stopwatch _elapsed = Stopwatch.StartNew();
    private readonly string _query;
    internal static string LogPath => Path.Combine(AppContext.BaseDirectory, "report-query.log");

    public ReportQueryDiagnostics(RestServicePayload payload)
    {
        _query = payload.Params.Count > 1 ? payload.Params[1]?.ToString() ?? "query" : "query";
        Step("start");
        if (_query == "FNC019_S12_V3")
        {
            string Option(string name) => payload.Options.Find(o => o.Name == name)?.Value?.ToString() ?? "";
            Step($"scope assign_org={Option("[2]")} forms={Option("[1]")}");
        }
    }

    /// <summary>Ghi mốc thời gian khi mở báo cáo (không chứa cookie, UUID hay dữ liệu báo cáo).</summary>
    internal static void Trace(string message) => Write("editor-load " + message);

    public void Step(string phase)
        => Write($"request={_id} query={_query} elapsed_ms={_elapsed.ElapsedMilliseconds} {phase}");

    private static void Write(string message)
    {
        try
        {
            lock (FileLock)
                File.AppendAllText(LogPath, $"{DateTimeOffset.Now:O} {message}{Environment.NewLine}");
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

}
