using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using VSR.Models;
using VSR.Services;
using VSR.ViewModels;

internal static class ReportQueryRecoveryTests
{
    private static AuthSession Session(string url, string username = "hatinh.stc.tonghop") => new()
    {
        Username = username, CookieString = "session=synthetic-secret",
        Uuid = "synthetic-private-uuid", OrgId = "123", OrgType = "2", TenantId = "85", ApiUrl = url
    };

    public static async Task RunAsync()
    {
        await ReloadCancelsTransportAsync();
        await ErrorAndRecoveryAsync();
        await ExpiredQueriesAreCoalescedAsync();
        Console.WriteLine("PASS: Reload cancels the old HTTP connection; catalog errors retain same-tab data, never mix tabs and recover without hiding failures as empty results");
    }

    private static async Task ReloadCancelsTransportAsync()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var firstReceived = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var disconnected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var peer = Task.Run(async () =>
        {
            using var first = await listener.AcceptTcpClientAsync(stop.Token);
            using var firstStream = first.GetStream();
            await ReadRequestAsync(firstStream, stop.Token);
            firstReceived.SetResult();
            var watchDisconnect = Task.Run(async () =>
            {
                var buffer = new byte[1];
                try { if (await firstStream.ReadAsync(buffer, stop.Token) == 0) disconnected.TrySetResult(); }
                catch (IOException) { disconnected.TrySetResult(); }
            });
            using var second = await listener.AcceptTcpClientAsync(stop.Token);
            using var secondStream = second.GetStream();
            await ReadRequestAsync(secondStream, stop.Token);
            var response = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: 13\r\nConnection: close\r\n\r\n{\"result\":[]}");
            await secondStream.WriteAsync(response, stop.Token);
            await watchDisconnect;
        });
        var main = new MainViewModel { Session = Session($"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/ioc/RestService"), SelectedNavIndex = 4 };
        try
        {
            var firstLoad = main.LoadTabReportsAsync(4);
            await firstReceived.Task.WaitAsync(TimeSpan.FromSeconds(3));
            var nextLoad = main.LoadTabReportsAsync(4);
            await disconnected.Task.WaitAsync(TimeSpan.FromSeconds(3));
            await Task.WhenAll(firstLoad, nextLoad).WaitAsync(TimeSpan.FromSeconds(3));
            Check(!main.IsLoadingReports && !main.HasReportLoadError, "Canceled transport blocked the next load");
            await peer;
        }
        finally { stop.Cancel(); listener.Stop(); }
    }

    private static async Task ReadRequestAsync(NetworkStream stream, CancellationToken token)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);
        var length = 0;
        while (await reader.ReadLineAsync(token) is { Length: > 0 } line)
            if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) length = int.Parse(line[15..].Trim());
        await reader.ReadBlockAsync(new char[length].AsMemory(), token);
    }

    private static async Task ErrorAndRecoveryAsync()
    {
        var failure = true;
        var rows = JsonSerializer.Serialize(new { result = new[] { new {
            KEY = "1", OBJ_ID = "1", TITLE = "Báo cáo thử", TIME_ID = "202610", TIME_NAME = "Tháng 10/2026",
            STATUS = "Đã giao", START_DATE = DateTime.Today.ToString("dd/MM/yyyy"), END_DATE = DateTime.Today.AddDays(7).ToString("dd/MM/yyyy")
        } } });
        await using var server = new OrganizationServiceTests.LocalRestServer(_ => failure ? (503, "unavailable") : (200, rows));
        var main = new MainViewModel { Session = Session(server.Url), SelectedNavIndex = 4 };
        await main.LoadTabReportsAsync(4);
        Check(!main.IsLoadingReports && main.HasReportLoadError && main.EmptyStateTitle == "Không tải được danh sách báo cáo",
            "Failed API response was shown as a successful empty list");
        failure = false;
        await main.LoadTabReportsAsync(4);
        Check(main.TotalCount == 1 && !main.HasReportLoadError, "Retry did not recover");
        failure = true;
        await main.LoadTabReportsAsync(4);
        Check(main.TotalCount == 1 && main.HasReportLoadError, "Failed refresh erased the last successful same-tab data");
        main.SelectedNavIndex = 3;
        await main.LoadTabReportsAsync(3);
        Check(main.TotalCount == 0 && main.HasReportLoadError, "Failure in a different tab retained the wrong catalog");
        var log = File.ReadAllText(ReportQueryDiagnostics.LogPath);
        Check(log.Contains("query=FNC002_S08") && log.Contains("cancelled by caller") && log.Contains("headers status=503")
            && !log.Contains(main.Session!.CookieString) && !log.Contains(main.Session.Uuid), "Diagnostics missing transport phases or leaking authentication");
    }

    private static async Task ExpiredQueriesAreCoalescedAsync()
    {
        var requested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var server = new OrganizationServiceTests.LocalRestServer(200, _ =>
        {
            requested.TrySetResult();
            release.Task.WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
            return "{\"result\":[]}";
        });
        var main = new MainViewModel { Session = Session(server.Url, username: "hatinh.stc.nhap") };
        var method = typeof(MainViewModel).GetMethod("RefreshExpiredCountAsync", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        try
        {
            var first = (Task)method.Invoke(main, null)!;
            await requested.Task.WaitAsync(TimeSpan.FromSeconds(3));
            var next = (Task)method.Invoke(main, null)!;
            Check(ReferenceEquals(first, next), "Repeated refresh created duplicate expired-report queries");
            release.SetResult();
            await first.WaitAsync(TimeSpan.FromSeconds(3));
            Check(server.Requests.Count == 1, "Expired-report refresh sent more than one pending query");
        }
        finally { release.TrySetResult(); }
    }

    private static void Check(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
}
