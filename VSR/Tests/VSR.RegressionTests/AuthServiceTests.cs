using System.Net;
using System.Net.Sockets;
using System.Text;
using VSR.Helpers;
using VSR.Models;
using VSR.Services;

internal static class AuthServiceTests
{
    private const string Shell = "<script>var uuid='shell-uuid'; var user_id='321'; var tenant_id='42'; //var org_id='999';\n</script>";
    private const string Complete = "<script>const uuid=\"fixture-uuid\"; let user_id=321; var org_id=789; var org_type=7; var tenant_id=42;</script>";
    private const string SingleQuotes = "<script>var uuid='fixture-uuid'; var user_id='321'; var org_id='789'; var org_type='7'; var tenant_id='42';</script>";
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    public static async Task RunAsync()
    {
        SessionPageParsing();
        AdminRoleNames();
        await LandingSessionIsUsed();
        await FallbackPagesRespectRoles();
        await InvalidLoginCannotCreateSession();
        await TransientLoginRecovery();
    }

    private static void SessionPageParsing()
    {
        const string organization = "<script>var SysInfo={org_id:'{org_id}',org_name:'Sở Tài Chính',user_id:'{user_id}'};</script>";
        Check(IocLoginSessionReader.Read(Complete + organization)?.UnitName == "Sở Tài Chính", "Account organization name was not read from IOC SysInfo");
        Check(IocLoginSessionReader.Read(Complete + organization + organization.Replace("Sở Tài Chính", "Đơn vị khác"))?.UnitName == "", "Ambiguous organization names must not be guessed");
        var display = new VSR.ViewModels.MainViewModel { Session = new AuthSession { Username = "fixture.tonghop", UnitName = "Sở Tài Chính", OrgId = "789", UserId = "321" } };
        Check(display.UserDisplayInfo == "fixture.tonghop (Sở Tài Chính)", "Account header still exposes organization/user IDs instead of unit name");
        foreach (var html in new[] { Complete, SingleQuotes, SingleQuotes + Shell })
        {
            var values = IocLoginSessionReader.Read(html);
            Check(values is { Uuid: "fixture-uuid", UserId: "321", OrgId: "789", OrgType: "7", TenantId: "42" }, "Literal login-session values were not parsed consistently");
        }
        foreach (var html in new[]
        {
            Shell, "<p>var uuid='fixture-uuid'; var user_id='321'; var org_id='789';</p>",
            Complete.Replace("var org_id=789;", "/*var org_id=789;*/"),
            Complete.Replace("var org_id=789;", "var example=\"var org_id='789';\";"),
            Complete.Replace("var org_id=789;", "var org_id=0;"),
            Complete.Replace("var org_id=789;", "var org_id=789.5;"),
            Complete.Replace("fixture-uuid", "{uuid}"), Complete.Replace("fixture-uuid", "undefined"),
            Complete.Replace("const uuid=\"fixture-uuid\";", "const uuid=\"fixture-uuid\" + getSuffix();"),
            Complete + Complete.Replace("fixture-uuid", "another-report-uuid"),
            Complete + "<script>var org_id='555';</script>"
        }) Check(IocLoginSessionReader.Read(html) == null, "Missing/commented/computed/ambiguous session was accepted");
        Check(AuthService.ReadCsrfSalt("<input value='nonce&amp;123' name='csrfPreventionSalt'>") == "nonce&123", "Login CSRF HTML decoding failed");
        Console.WriteLine("PASS: Login session parser accepts server literals and rejects comments, incomplete, computed and ambiguous identities");
    }

    private static void AdminRoleNames()
    {
        foreach (var name in new[] { "hatinh.adm1", " ADM1 ", "fixture.adm2", "fixture.adm", "fixture.admin", "fixture.ADM10" })
            Check(AuthSession.ResolveRole(name, "7") == UserRole.Admin, "Admin account name resolved incorrectly: " + name);
        foreach (var name in new[] { "hatinh.adam1", "hatinh.admission", "notadm1", "fixture.nhap" })
            Check(AuthSession.ResolveRole(name, "7") == UserRole.InputOnly, "Unrelated account was classified as adm/admin: " + name);
        Check(AuthSession.ResolveRole("fixture.tonghop", "7") == UserRole.Aggregate, "Aggregate role changed");
        Console.WriteLine("PASS: adm account components resolve as Admin without matching unrelated account names");
    }

    private static async Task LandingSessionIsUsed()
    {
        await using var server = new LoginServer(new Scenario { Landing = Complete + Shell + "<script>var SysInfo={org_name:'Tỉnh Hà Tĩnh'};</script>" });
        var result = await new AuthService().LoginAsync("  hatinh.adm1  ", " synthetic password ", server.ApiUrl);
        Check(result.Session is { Role: UserRole.Admin, Uuid: "fixture-uuid", UserId: "321", OrgId: "789", TenantId: "42" } && result.ErrorMessage == "", "Complete admin landing session was discarded: " + result.ErrorMessage);
        var session = result.Session ?? throw new InvalidOperationException("Missing fixture session");
        Check(session.UnitName == "Tỉnh Hà Tĩnh", "Login discarded the authenticated organization's name");
        Check(session.Username == "hatinh.adm1" && session.ApiUrl == server.ApiUrl, "Username/endpoint changed incorrectly");
        Check(session.CookieString.Contains("JSESSIONID=fixture-auth"), "Login did not keep rotated authenticated cookie");
        Check(server.Requests.Count == 3 && !server.Requests.Any(r => r.Path.Contains("FNC002")), "Valid landing session unnecessarily opened the input page");
        var post = server.Requests.Single(r => r.Path.StartsWith("POST "));
        var form = post.Body.Split('&').Select(p => p.Split('=', 2)).ToDictionary(p => WebUtility.UrlDecode(p[0]), p => WebUtility.UrlDecode(p[1]));
        Check(form["txtName"] == "hatinh.adm1" && form["txtPass"] == " synthetic password " && form["csrfPreventionSalt"] == "nonce&123", "Login altered password or lost current CSRF salt");
        Check(form.Keys.Order().SequenceEqual(new[] { "csrfPreventionSalt", "defaultReal", "defaultRealHash", "txtName", "txtPass" }.Order())
            && form.Values.All(value => !string.IsNullOrEmpty(value)), "Normal login must send only the five required nonempty fields");
        Check(form["defaultRealHash"] == AuthService.ComputeRealPersonHash(form["defaultReal"]), "Login captcha text/hash no longer agree");
        Check(server.ValidationOrigin == server.ApiUrl.Replace("/ioc/RestService", "") && server.ValidationReferer == server.ApiUrl.Replace("RestService", "login/login.jsp"), "Login request omitted its browser origin/referrer");
        Check(post.Cookie.Contains("JSESSIONID=fixture-pre") && server.Requests[^1].Cookie.Contains("JSESSIONID=fixture-auth"), "Login requests did not preserve the same cookie flow");
        Console.WriteLine("PASS: Admin login uses validated landing-page identity, current CSRF and rotated cookie without forcing an input page");
    }

    private static async Task FallbackPagesRespectRoles()
    {
        foreach (var (username, deniedManagement, expectedFirst) in new[]
        {
            ("hatinh.adm1", false, "FNC011"), ("hatinh.adm1", true, "FNC011"),
            ("fixture.tonghop", false, "FNC011"), ("fixture.nhap", false, "FNC002")
        })
        {
            await using var server = new LoginServer(new Scenario
            {
                Landing = Shell, Management = deniedManagement ? new(403, Complete) : new(200, Complete),
                Input = new(200, SingleQuotes)
            });
            var result = await new AuthService().LoginAsync(username, "synthetic", server.ApiUrl);
            Check(result.Session is { OrgId: "789", UserId: "321" } && result.ErrorMessage == "", "Role-specific login fallback failed");
            Check(server.Requests[3].Path.Contains(expectedFirst), "Login fallback selected a page inappropriate to the role");
            Check(server.Requests.Count == (deniedManagement ? 5 : 4), "Login fallback retried validation or continued after confirming a session");
        }
        Console.WriteLine("PASS: Login fetches role-appropriate session pages and tolerates a page-specific 403 without inventing identity");
    }

    private static async Task InvalidLoginCannotCreateSession()
    {
        foreach (var scenario in new[]
        {
            new Scenario { Landing = Shell, Input = new(200, Shell), Management = new(200, Shell) },
            new Scenario { Landing = Complete, SetCookie = false },
            new Scenario { LoginPage = "<html>No CSRF</html>" },
            new Scenario { InvalidCode = "9" },
            new Scenario { ValidationStatus = 403 },
            new Scenario { Landing = Shell, Management = new(302, "", "Location: /ioc/login/login.jsp\r\n") }
        })
        {
            await using var server = new LoginServer(scenario);
            var result = await new AuthService().LoginAsync("hatinh.adm1", "synthetic", server.ApiUrl);
            Check(result.Session == null && !string.IsNullOrWhiteSpace(result.ErrorMessage), "Invalid/missing-cookie/unconfirmed login created a session");
            Check(server.Requests.Count(r => r.Path.StartsWith("POST ")) <= 1, "Login repeated credential submission");
            if (scenario.InvalidCode != null) Check(result.ErrorMessage.Contains("Mã 9"), "Password failure was disguised as missing session");
            if (!scenario.LoginPage.Contains("csrfPreventionSalt")) Check(server.Requests.Count == 1, "Credentials submitted without a current CSRF salt");
        }
        Console.WriteLine("PASS: Login rejects wrong passwords, missing CSRF/cookie/identity, HTTP failures and login redirects without repeated credential attempts");
    }

    private static async Task TransientLoginRecovery()
    {
        foreach (var permanent in new[] { false, true })
        {
            await using var server = new LoginServer(new Scenario { InvalidCode = "1", RecoverAfterFirstValidation = !permanent });
            var result = await new AuthService().LoginAsync("fixture.tonghop", " synthetic password ", server.ApiUrl);
            Check(permanent ? result.Session == null && result.ErrorMessage.Contains("Mã 1") : result.Session is { OrgId: "789" } && result.ErrorMessage == "", "Code 1 recovery returned an incorrect result");
            var posts = server.Requests.Where(r => r.Path.StartsWith("POST ")).ToArray();
            Check(posts.Length == 2 && posts[0].Body == posts[1].Body, "Recovery must submit unchanged credentials at most twice");
            Check(server.Requests.Count(r => r.Path.StartsWith("GET /ioc/login/login.jsp HTTP")) == 2, "Recovery did not reinitialize the login page");
            Check(server.Requests.Where(r => r.Path.StartsWith("GET /ioc/login/login.jsp HTTP")).All(r => r.Cookie == ""), "Recovery reused the rejected session cookie");
        }
        foreach (var code in new[] { "3", "4", "9", "10" })
        {
            await using var server = new LoginServer(new Scenario { InvalidCode = code });
            var result = await new AuthService().LoginAsync("fixture.tonghop", "synthetic", server.ApiUrl);
            Check(result.Session == null && result.ErrorMessage.Contains("Mã " + code), "Explicit login rejection was lost");
            Check(server.Requests.Count(r => r.Path.StartsWith("POST ")) == 1, "Explicit login rejection retried credentials");
        }
        Console.WriteLine("PASS: Transient code 1 retries once with fresh session; persistent and explicit rejections never create a session");
    }

    private sealed record Response(int Status, string Body, string Headers = "");
    private sealed class Scenario
    {
        public string LoginPage { get; init; } = "<input name='csrfPreventionSalt' value='nonce&amp;123'>";
        public string Landing { get; init; } = Complete;
        public Response Management { get; init; } = new(200, Complete);
        public Response Input { get; init; } = new(200, SingleQuotes);
        public bool SetCookie { get; init; } = true;
        public string? InvalidCode { get; init; }
        public bool RecoverAfterFirstValidation { get; init; }
        public int ValidationStatus { get; init; } = 302;
    }

    private sealed class LoginServer : IAsyncDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource _stop = new(TimeSpan.FromSeconds(15));
        private readonly Task _server;
        public string ApiUrl { get; }
        public List<(string Path, string Cookie, string Body)> Requests { get; } = new();
        public string ValidationOrigin { get; private set; } = "";
        public string ValidationReferer { get; private set; } = "";
        public LoginServer(Scenario scenario)
        {
            _listener.Start();
            ApiUrl = $"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}/ioc/RestService";
            _server = Serve(scenario);
        }

        private async Task Serve(Scenario scenario)
        {
            try
            {
                while (true)
                {
                    using var socket = await _listener.AcceptTcpClientAsync(_stop.Token);
                    using var stream = socket.GetStream();
                    using var reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);
                    var path = await reader.ReadLineAsync(_stop.Token) ?? "";
                    var length = 0; var cookie = "";
                    while (await reader.ReadLineAsync(_stop.Token) is { Length: > 0 } line)
                    {
                        if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) length = int.Parse(line[15..].Trim());
                        if (line.StartsWith("Cookie:", StringComparison.OrdinalIgnoreCase)) cookie = line[7..].Trim();
                        if (path.StartsWith("POST ") && line.StartsWith("Origin:", StringComparison.OrdinalIgnoreCase)) ValidationOrigin = line[7..].Trim();
                        if (path.StartsWith("POST ") && line.StartsWith("Referer:", StringComparison.OrdinalIgnoreCase)) ValidationReferer = line[8..].Trim();
                    }
                    var body = new char[length];
                    if (length > 0 && await reader.ReadBlockAsync(body.AsMemory(), _stop.Token) != length) throw new EndOfStreamException();
                    Requests.Add((path, cookie, new string(body)));
                    Response response;
                    if (path.Contains("/login/login.jsp")) response = new(200, scenario.LoginPage, scenario.SetCookie ? "Set-Cookie: JSESSIONID=fixture-pre; Path=/ioc; HttpOnly\r\n" : "");
                    else if (path.StartsWith("POST /ioc/servlet/login.ValidateUser"))
                    {
                        var recovered = scenario.RecoverAfterFirstValidation && Requests.Count(r => r.Path.StartsWith("POST ")) > 1;
                        var location = scenario.InvalidCode == null || recovered ? "/ioc/main/manager.jsp?func=page/main/report" : "/ioc/login/login.jsp?invalid=" + scenario.InvalidCode;
                        response = new(scenario.ValidationStatus, "", "Location: " + location + "\r\n" + (scenario.SetCookie ? "Set-Cookie: JSESSIONID=fixture-auth; Path=/ioc; HttpOnly\r\n" : ""));
                    }
                    else if (path.Contains("FNC011")) response = scenario.Management;
                    else if (path.Contains("FNC002")) response = scenario.Input;
                    else response = new(200, scenario.Landing);
                    var bytes = Encoding.UTF8.GetBytes(response.Body);
                    var header = Encoding.ASCII.GetBytes($"HTTP/1.1 {response.Status} Test\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {bytes.Length}\r\n{response.Headers}Connection: close\r\n\r\n");
                    await stream.WriteAsync(header, _stop.Token);
                    await stream.WriteAsync(bytes, _stop.Token);
                }
            }
            catch (OperationCanceledException) when (_stop.IsCancellationRequested) { }
        }

        public async ValueTask DisposeAsync()
        {
            await _stop.CancelAsync(); await _server;
            _listener.Stop(); _stop.Dispose();
        }
    }
}
