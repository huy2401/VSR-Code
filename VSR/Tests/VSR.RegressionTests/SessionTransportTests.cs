using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using VSR.Models;
using VSR.Services;
using VSR.ViewModels;

internal static class SessionTransportTests
{
    public static async Task RunAsync()
    {
        await using var server = new KeepAliveServer();
        var first = new AuthSession { Username = "fixture.tonghop", CookieString = "session=first", Uuid = "fixture-one", ApiUrl = server.Url };
        var second = new AuthSession { Username = first.Username, CookieString = "session=second", Uuid = "fixture-two", ApiUrl = server.Url };
        var main = new MainViewModel { Session = first };
        async Task<string> Read(AuthSession session)
        {
            using var client = IocHttp.CreateClient(session, TimeSpan.FromSeconds(5));
            client.DefaultRequestHeaders.Add("Cookie", session.CookieString);
            return await client.GetStringAsync(server.Url);
        }
        var firstConnection = await Read(first);
        if (firstConnection != await Read(first)) throw new InvalidOperationException("Clients in one session no longer reuse their connection");
        using var blockedClient = IocHttp.CreateClient(first, TimeSpan.FromSeconds(5));
        var blocked = blockedClient.GetStringAsync(server.Url + "hold");
        await server.Waiting.Task.WaitAsync(TimeSpan.FromSeconds(3));
        main.Session = second;
        try { await blocked.WaitAsync(TimeSpan.FromSeconds(3)); throw new InvalidOperationException("Replacing session did not cancel the previous request"); }
        catch (OperationCanceledException) { }
        var secondConnection = await Read(second);
        if (secondConnection == firstConnection) throw new InvalidOperationException("New login inherited the previous login's connection");
        try { using var stale = IocHttp.CreateClient(first, TimeSpan.FromSeconds(5)); throw new InvalidOperationException("An old background task reopened a closed session"); }
        catch (OperationCanceledException) { }
        IocHttp.CloseSession(first);
        using var bodyClient = IocHttp.CreateClient(second, TimeSpan.FromSeconds(5));
        var blockedBody = bodyClient.GetStringAsync(server.Url + "bodyhold");
        await server.BodyWaiting.Task.WaitAsync(TimeSpan.FromSeconds(3));
        main.Session = null;
        try { await blockedBody.WaitAsync(TimeSpan.FromSeconds(3)); throw new InvalidOperationException("Logout did not cancel reading a response body"); }
        catch (OperationCanceledException) { }
        try { using var stale = IocHttp.CreateClient(second, TimeSpan.FromSeconds(5)); throw new InvalidOperationException("Logout left the session transport open"); }
        catch (OperationCanceledException) { }
        await QueryCancellationIsNotTimeout();
        Console.WriteLine("PASS: Sessions pool their own connections, same-account re-login uses a new connection, logout cancels pending requests and old tasks cannot reopen it");
    }

    private static async Task QueryCancellationIsNotTimeout()
    {
        await using var server = new KeepAliveServer();
        var session = new AuthSession { CookieString = "session=synthetic", Uuid = "synthetic", ApiUrl = server.Url + "hold" };
        var payload = new RestServicePayload { Params = new() { "", "FNC002_S08", null } };
        var query = IocResponse.ExecuteRestServiceQueryAsync(session, payload);
        await server.Waiting.Task.WaitAsync(TimeSpan.FromSeconds(3));
        IocHttp.CloseSession(session);
        try { await query.WaitAsync(TimeSpan.FromSeconds(3)); throw new InvalidOperationException("Logout query returned success"); }
        catch (IocSessionClosedException ex)
        {
            if (IocResponse.FormatExceptionError(ex).Contains("thời gian chờ")) throw new InvalidOperationException("Logout was mislabeled as a timeout");
        }
        if (!query.IsCanceled) throw new InvalidOperationException("Closed-session query lost canceled task state");
        if (!File.ReadAllText(ReportQueryDiagnostics.LogPath).Contains("cancelled because session closed")) throw new InvalidOperationException("Session cancellation was not diagnosed separately");
        try { await IocResponse.ExecuteRestServiceQueryAsync(session, payload); throw new InvalidOperationException("Closed session reopened its transport"); }
        catch (IocSessionClosedException) { }
        if (!IocResponse.FormatExceptionError(new TimeoutException()).Contains("thời gian chờ")) throw new InvalidOperationException("Real timeouts lost their error message");
        Console.WriteLine("PASS: Logout cancels report queries without a timeout/success result; closed sessions cannot retry and actual timeouts remain errors");
    }

    private sealed class KeepAliveServer : IAsyncDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource _stop = new();
        private readonly ConcurrentBag<Task> _connections = new();
        private readonly Task _accept;
        private int _nextConnection;
        public string Url { get; }
        public TaskCompletionSource Waiting { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource BodyWaiting { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public KeepAliveServer()
        {
            _listener.Start();
            Url = $"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}/";
            _accept = Accept();
        }
        private async Task Accept()
        {
            try
            {
                while (!_stop.IsCancellationRequested)
                {
                    var socket = await _listener.AcceptTcpClientAsync(_stop.Token);
                    _connections.Add(Serve(socket, Interlocked.Increment(ref _nextConnection)));
                }
            }
            catch (OperationCanceledException) when (_stop.IsCancellationRequested) { }
        }
        private async Task Serve(TcpClient socket, int id)
        {
            using (socket)
            {
                using var stream = socket.GetStream();
                using var reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);
                try
                {
                    while (await reader.ReadLineAsync(_stop.Token) is { } path)
                    {
                        var length = 0;
                        while (await reader.ReadLineAsync(_stop.Token) is { Length: > 0 } headerLine)
                            if (headerLine.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) length = int.Parse(headerLine[15..].Trim());
                        if (length > 0) await reader.ReadBlockAsync(new char[length], _stop.Token);
                        if (path.Contains("/bodyhold "))
                        {
                            await stream.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 100\r\n\r\n"), _stop.Token);
                            BodyWaiting.TrySetResult();
                            await reader.ReadLineAsync(_stop.Token);
                            return;
                        }
                        if (path.Contains("/hold "))
                        {
                            Waiting.TrySetResult();
                            await reader.ReadLineAsync(_stop.Token);
                            return;
                        }
                        var body = Encoding.UTF8.GetBytes(id.ToString());
                        var header = Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Length: {body.Length}\r\nConnection: keep-alive\r\n\r\n");
                        await stream.WriteAsync(header, _stop.Token);
                        await stream.WriteAsync(body, _stop.Token);
                    }
                }
                catch (OperationCanceledException) when (_stop.IsCancellationRequested) { }
                catch (IOException) { }
            }
        }
        public async ValueTask DisposeAsync()
        {
            await _stop.CancelAsync();
            await _accept;
            await Task.WhenAll(_connections);
            _listener.Stop();
            _stop.Dispose();
        }
    }
}
