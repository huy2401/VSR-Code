using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using VSR.Models;

namespace VSR.Services;

internal static class IocHttp
{
    // Pool within one authenticated session only. A subsequent login, even with
    // the same username, must not inherit the previous session's connections.
    private static readonly ConditionalWeakTable<AuthSession, SessionTransport> Transports = new();

    public static HttpClient CreateClient(AuthSession session, TimeSpan timeout)
        => Transports.GetValue(session, _ => new SessionTransport()).CreateClient(timeout);

    public static void CloseSession(AuthSession session)
        => Transports.GetValue(session, _ => new SessionTransport()).Close();

    public static CancellationToken SessionCancellation(AuthSession session)
        => Transports.GetValue(session, _ => new SessionTransport()).Cancellation;

    private sealed class SessionTransport : DelegatingHandler
    {
        private readonly CancellationTokenSource _closed = new();
        private readonly object _gate = new();
        private readonly List<WeakReference<HttpClient>> _clients = new();
        private bool _isClosed;
        public CancellationToken Cancellation => _closed.Token;

        public SessionTransport() : base(new SocketsHttpHandler
        {
            UseCookies = false,
            AllowAutoRedirect = false,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            PooledConnectionIdleTimeout = TimeSpan.FromMinutes(2),
            MaxConnectionsPerServer = 20
        }) { }

        public HttpClient CreateClient(TimeSpan timeout)
        {
            lock (_gate)
            {
                if (_isClosed) throw new IocSessionClosedException(_closed.Token);
                var client = new HttpClient(this, disposeHandler: false) { Timeout = timeout };
                _clients.RemoveAll(reference => !reference.TryGetTarget(out _));
                _clients.Add(new WeakReference<HttpClient>(client));
                return client;
            }
        }

        [DebuggerDisableUserUnhandledExceptions]
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _closed.Token);
            try
            {
                stop.Token.ThrowIfCancellationRequested();
                return await base.SendAsync(request, stop.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested)
            {
                // Expected cancellation must stay canceled, rather than escape this
                // async handler as a debugger user-unhandled failure in HttpClient.
                throw;
            }
            catch (Exception ex)
            {
                Debugger.BreakForUserUnhandledException(ex);
                throw;
            }
        }

        public void Close()
        {
            WeakReference<HttpClient>[] clients;
            lock (_gate)
            {
                if (_isClosed) return;
                _isClosed = true;
                clients = _clients.ToArray();
                _clients.Clear();
            }
            _closed.Cancel();
            // Also cancel reads buffered by HttpClient after response headers arrived.
            foreach (var reference in clients)
            {
                if (!reference.TryGetTarget(out var client)) continue;
                try { client.CancelPendingRequests(); }
                catch (ObjectDisposedException) { }
            }
            Dispose();
        }
    }

    internal static void EnsureQuerySuccess(HttpResponseMessage response)
    {
        if ((int)response.StatusCode is 401 or 403 or 500)
            throw new HttpRequestException(IocResponse.SessionExpiredMessage, null, response.StatusCode);
        response.EnsureSuccessStatusCode();
    }
}

internal sealed class IocSessionClosedException(CancellationToken cancellationToken)
    : OperationCanceledException("Đã hủy yêu cầu vì phiên đăng nhập đã đóng.", cancellationToken);
