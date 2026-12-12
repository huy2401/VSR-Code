using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using VSR.Models;
using VSR.Helpers;

namespace VSR.Services;

public sealed class PasswordChangeChallenge
{
    public string Username { get; init; } = string.Empty;
    public string OldPassword { get; init; } = string.Empty;
    public string ApiUrl { get; init; } = string.Empty;
    public string TenantId { get; init; } = string.Empty;
    public string TxtName { get; init; } = string.Empty;
    public string TxtCode { get; init; } = string.Empty;
    public string CsrfSalt { get; init; } = string.Empty;
    public string ChangePassUrl { get; init; } = string.Empty;
    public bool IsConsumed { get; set; }
    public CookieContainer Cookies { get; init; } = new();
}

public class AuthService
{
    private static readonly string SavedCredentialFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VNPT");
    private static readonly string SavedCredentialFile = Path.Combine(SavedCredentialFolder, "saved_account.json");

    public static string ComputeRealPersonHash(string text)
    {
        unchecked
        {
            int h = 1324;
            foreach (char ch in text)
            {
                h = ((h << 5) + h) + (int)ch;
            }
            return h.ToString();
        }
    }

    public async Task<(AuthSession? Session, string ErrorMessage)> LoginAsync(string username, string password, string apiUrl = "https://baocao.hatinh.gov.vn/ioc/RestService")
    {
        var (session, error, _) = await LoginAttemptAsync(username, password, apiUrl, retryCodeOne: true);
        return (session, error);
    }

    public Task<(AuthSession? Session, string ErrorMessage, PasswordChangeChallenge? Challenge)> LoginWithChallengeAsync(
        string username, string password, string apiUrl = "https://baocao.hatinh.gov.vn/ioc/RestService")
        => LoginAttemptAsync(username, password, apiUrl, retryCodeOne: true);

    private async Task<(AuthSession? Session, string ErrorMessage, PasswordChangeChallenge? Challenge)> LoginAttemptAsync(string username, string password, string apiUrl, bool retryCodeOne)
    {
        if (string.IsNullOrWhiteSpace(username))
            return (null, "Vui lòng nhập tên tài khoản", null);
        if (string.IsNullOrWhiteSpace(password))
            return (null, "Vui lòng nhập mật khẩu", null);
        username = username.Trim();

        try
        {
            var uri = new Uri(apiUrl);
            var baseUrl = $"{uri.Scheme}://{uri.Authority}";

            var cookieContainer = new CookieContainer();
            var handler = new HttpClientHandler
            {
                CookieContainer = cookieContainer,
                AllowAutoRedirect = true
            };

            using var client = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(20)
            };
            client.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");

            // 1. Visit login page to initialize cookie session
            var loginPageUrl = $"{baseUrl}/ioc/login/login.jsp";
            string csrfSalt;
            try
            {
                using var loginPage = await client.GetAsync(loginPageUrl);
                loginPage.EnsureSuccessStatusCode();
                csrfSalt = ReadCsrfSalt(await loginPage.Content.ReadAsStringAsync());
                if (string.IsNullOrWhiteSpace(csrfSalt))
                    return (null, "Không khởi tạo được phiên đăng nhập IOC. Vui lòng thử lại.", null);
            }
            catch (Exception ex)
            {
                return (null, $"Không thể kết nối đến máy chủ IOC ({ex.Message})", null);
            }

            // 2. Bypass captcha with RealPerson algorithm & validate credentials
            const string captchaText = "ABCDEF";
            var captchaHash = ComputeRealPersonHash(captchaText);

            var postData = new Dictionary<string, string>
            {
                { "txtName", username },
                { "txtPass", password },
                { "defaultReal", captchaText },
                { "defaultRealHash", captchaHash },
                { "csrfPreventionSalt", csrfSalt }
            };

            var loginValidateUrl = $"{baseUrl}/ioc/servlet/login.ValidateUser";
            using var content = new FormUrlEncodedContent(postData);
            using var request = new HttpRequestMessage(HttpMethod.Post, loginValidateUrl) { Content = content };
            request.Headers.Referrer = new Uri(loginPageUrl);
            request.Headers.Add("Origin", baseUrl);
            using var response = await client.SendAsync(request);
            response.EnsureSuccessStatusCode();

            var finalUri = response.RequestMessage?.RequestUri;
            var finalUrl = finalUri?.ToString() ?? string.Empty;
            if (finalUrl.Contains("invalid="))
            {
                var match = Regex.Match(finalUrl, @"invalid=(\d+)");
                var code = match.Success ? match.Groups[1].Value : "0";
                // IOC can reject the first attempt with code 1 and accept the next.
                // Reinitialize cookies and CSRF once; never treat this error as success.
                if (code == "1" && retryCodeOne)
                {
                    await Task.Delay(250);
                    return await LoginAttemptAsync(username, password, apiUrl, retryCodeOne: false);
                }
                return (null, GetLoginErrorMessage(code), null);
            }

            string? landedHtml = await response.Content.ReadAsStringAsync();
            if (finalUri?.AbsolutePath.Contains("changePass.jsp", StringComparison.OrdinalIgnoreCase) == true)
            {
                return (null, "Tài khoản được hệ thống IOC yêu cầu đổi mật khẩu.", BuildPasswordChangeChallenge(username, password, apiUrl, finalUri, landedHtml, cookieContainer));
            }
            if (IsSsoRedirect(finalUri, uri))
            {
                var ssoResult = await LoginViaCasSsoAsync(client, finalUri!, landedHtml, username, password, uri);
                if (!string.IsNullOrEmpty(ssoResult.ErrorMessage))
                    return (null, ssoResult.ErrorMessage, null);
                landedHtml = ssoResult.Html;
            }
            else if (finalUri?.AbsolutePath.Contains("/login/", StringComparison.OrdinalIgnoreCase) == true)
            {
                return (null, $"IOC chưa xác nhận đăng nhập ({finalUri.AbsolutePath}). Vui lòng thử lại.", null);
            }

            // The validated landing page may already contain the complete session.
            // Admin accounts need not have access to the input-only FNC002 page.
            var variables = IocLoginSessionReader.Read(landedHtml ?? string.Empty);
            if (variables == null)
            {
                var inputPage = "/ioc/main/manager.jsp?func=page/olap/FNC002&mode=input&obj_type=1";
                var managementPage = "/ioc/main/manager.jsp?func=page/olap/FNC011";
                var isManager = AuthSession.ResolveRole(username, null) is UserRole.Admin or UserRole.Aggregate;
                var pages = isManager ? new[] { managementPage, inputPage } : new[] { inputPage, managementPage };
                foreach (var page in pages)
                {
                    using var mgrResponse = await client.GetAsync(baseUrl + page);
                    // A page-specific denial does not invalidate a successfully authenticated admin session.
                    if (mgrResponse.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.NotFound) continue;
                    mgrResponse.EnsureSuccessStatusCode();
                    var mgrUri = mgrResponse.RequestMessage?.RequestUri;
                    var managerUrl = mgrUri?.ToString() ?? "";
                    var invalid = Regex.Match(managerUrl, @"[?&]invalid=(\d+)");
                    if (invalid.Success) return (null, GetLoginErrorMessage(invalid.Groups[1].Value), null);
                    var mgrHtml = await mgrResponse.Content.ReadAsStringAsync();
                    if (IsSsoRedirect(mgrUri, uri))
                    {
                        var ssoResult = await LoginViaCasSsoAsync(client, mgrUri!, mgrHtml, username, password, uri);
                        if (!string.IsNullOrEmpty(ssoResult.ErrorMessage))
                            return (null, ssoResult.ErrorMessage, null);
                        mgrHtml = ssoResult.Html ?? mgrHtml;
                    }
                    else if (mgrUri?.AbsolutePath.Contains("changePass.jsp", StringComparison.OrdinalIgnoreCase) == true)
                    {
                        return (null, "Tài khoản được hệ thống IOC yêu cầu đổi mật khẩu.", BuildPasswordChangeChallenge(username, password, apiUrl, mgrUri, mgrHtml, cookieContainer));
                    }
                    else if (mgrUri?.AbsolutePath.Contains("/login/", StringComparison.OrdinalIgnoreCase) == true)
                    {
                        return (null, $"IOC chưa xác nhận đăng nhập ({mgrUri.AbsolutePath} từ {page}). Vui lòng thử lại.", null);
                    }
                    variables = IocLoginSessionReader.Read(mgrHtml);
                    if (variables != null) break;
                }
            }
            if (variables == null)
            {
                return (null, "Máy chủ chưa xác nhận phiên đăng nhập. Vui lòng thử lại.", null);
            }

            var cookies = cookieContainer.GetCookies(uri);
            var cookieList = new List<string>();
            foreach (Cookie c in cookies)
            {
                cookieList.Add($"{c.Name}={c.Value}");
            }
            var cookieString = string.Join("; ", cookieList);

            if (string.IsNullOrWhiteSpace(cookies["JSESSIONID"]?.Value))
            {
                return (null, "Không nhận được phiên đăng nhập JSESSIONID từ máy chủ", null);
            }

            var session = new AuthSession
            {
                Username = username,
                UnitName = variables.UnitName,
                CookieString = cookieString,
                Uuid = variables.Uuid,
                UserId = variables.UserId,
                OrgId = variables.OrgId,
                OrgType = variables.OrgType,
                TenantId = variables.TenantId,
                ApiUrl = apiUrl
            };

            return (session, string.Empty, null);
        }
        catch (Exception ex)
        {
            return (null, $"Lỗi đăng nhập: {ex.Message}", null);
        }
    }

    internal static string ReadCsrfSalt(string html)
    {
        foreach (Match input in Regex.Matches(html, @"<input\b[^>]*>", RegexOptions.IgnoreCase))
        {
            var attributes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match attribute in Regex.Matches(input.Value,
                "([\\w-]+)\\s*=\\s*(?:\"([^\"]*)\"|'([^']*)'|([^\\s>]+))"))
                attributes[attribute.Groups[1].Value] = WebUtility.HtmlDecode(
                    attribute.Groups[2].Success ? attribute.Groups[2].Value :
                    attribute.Groups[3].Success ? attribute.Groups[3].Value : attribute.Groups[4].Value);
            if (attributes.TryGetValue("name", out var name) && name == "csrfPreventionSalt" &&
                attributes.TryGetValue("value", out var value))
                return value;
        }
        return string.Empty;
    }

    private static readonly string[] ForbiddenPasswordDictionary =
    {
        "123456", "password", "123456789", "12345678", "12345", "1234567", "sunshine", "qwerty",
        "iloveyou", "princess", "admin", "welcome", "abc123", "123123", "monkey", "654321",
        "!@#$%^&*", "charlie", "aa123456", "donald", "password1", "qwerty123", "111111", "666666", "football"
    };

    private static string ReadQueryParam(string? query, string key)
    {
        if (string.IsNullOrWhiteSpace(query)) return string.Empty;
        var span = query.TrimStart('?');
        foreach (var pair in span.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var idx = pair.IndexOf('=');
            var k = idx >= 0 ? pair.Substring(0, idx) : pair;
            k = Uri.UnescapeDataString(k.Replace('+', ' '));
            if (string.Equals(k, key, StringComparison.OrdinalIgnoreCase))
            {
                var v = idx >= 0 ? pair.Substring(idx + 1) : string.Empty;
                return Uri.UnescapeDataString(v.Replace('+', ' '));
            }
        }
        return string.Empty;
    }

    private static string ValidatePasswordFormat(string newPassword, string confirmPassword, string oldPassword)
    {
        if (string.IsNullOrWhiteSpace(newPassword))
            return "Vui lòng nhập mật khẩu mới.";
        if (newPassword != confirmPassword)
            return "Mật khẩu xác nhận không khớp.";
        if (newPassword == oldPassword)
            return "Mật khẩu mới phải khác mật khẩu hiện tại.";
        if (newPassword.Length < 8)
            return "Mật khẩu phải chứa ít nhất 8 ký tự.";
        if (newPassword.Length > 50)
            return "Mật khẩu tối đa 50 ký tự.";

        foreach (char c in newPassword)
        {
            if (c > 127 || "$%;+'\"`&\\".IndexOf(c) >= 0)
                return "Mật khẩu không được nhập tiếng Việt có dấu và các ký tự: $ % ; + ' \" ` & \\";
        }

        foreach (var word in ForbiddenPasswordDictionary)
        {
            if (newPassword.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0)
                return $"Mật khẩu không được chứa chuỗi ký tự phổ biến ({word}).";
        }

        if (!Regex.IsMatch(newPassword, @"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[~!@#^*()_={}|:\[?/><.,\]-])[A-Za-z\d\s~!@#^*()_={}|:\[?/><.,\]-]{8,}$"))
            return "Mật khẩu phải chứa ít nhất 1 chữ hoa, 1 chữ thường, 1 chữ số và 1 ký tự đặc biệt (~!@#^*()_={}|:[?/><.,]-).";

        return string.Empty;
    }

    private static PasswordChangeChallenge BuildPasswordChangeChallenge(
        string username, string oldPassword, string apiUrl, Uri? changePassUri, string changePassHtml, CookieContainer cookies)
    {
        var query = changePassUri?.Query;
        var txtName = ReadQueryParam(query, "username");
        if (string.IsNullOrWhiteSpace(txtName)) txtName = ReadHtmlInputValue(changePassHtml, "txtName");
        if (string.IsNullOrWhiteSpace(txtName)) txtName = username;

        var tenantId = ReadQueryParam(query, "tenant_id");
        if (string.IsNullOrWhiteSpace(tenantId)) tenantId = ReadHtmlInputValue(changePassHtml, "txtTenant_id");

        var txtCode = ReadQueryParam(query, "code");
        if (string.IsNullOrWhiteSpace(txtCode)) txtCode = ReadHtmlInputValue(changePassHtml, "txt_code");

        return new PasswordChangeChallenge
        {
            Username = username,
            OldPassword = oldPassword,
            ApiUrl = apiUrl,
            TenantId = tenantId,
            TxtName = txtName,
            TxtCode = txtCode,
            CsrfSalt = ReadCsrfSalt(changePassHtml),
            ChangePassUrl = changePassUri?.ToString() ?? string.Empty,
            Cookies = cookies
        };
    }

    public async Task<(bool Success, string ErrorMessage)> ChangePasswordAsync(
        PasswordChangeChallenge challenge, string newPassword, string confirmPassword)
    {
        var validationError = ValidatePasswordFormat(newPassword, confirmPassword, challenge.OldPassword);
        if (!string.IsNullOrEmpty(validationError))
            return (false, validationError);

        try
        {
            var activeChallenge = challenge;
            if (activeChallenge.IsConsumed || string.IsNullOrWhiteSpace(activeChallenge.TxtCode) || string.IsNullOrWhiteSpace(activeChallenge.CsrfSalt))
            {
                var (_, _, refreshed) = await LoginWithChallengeAsync(challenge.Username, challenge.OldPassword, challenge.ApiUrl);
                if (refreshed != null)
                {
                    activeChallenge = refreshed;
                }
            }

            var uri = new Uri(activeChallenge.ApiUrl);
            var baseUrl = $"{uri.Scheme}://{uri.Authority}";
            var handler = new HttpClientHandler
            {
                CookieContainer = activeChallenge.Cookies,
                AllowAutoRedirect = true
            };
            using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(20) };
            client.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");

            var csrfSalt = activeChallenge.CsrfSalt;
            var txtName = activeChallenge.TxtName;
            var tenantId = activeChallenge.TenantId;
            var txtCode = activeChallenge.TxtCode;
            var changePassPageUrl = !string.IsNullOrWhiteSpace(activeChallenge.ChangePassUrl)
                ? activeChallenge.ChangePassUrl
                : $"{baseUrl}/ioc/login/changePass.jsp";

            if (string.IsNullOrWhiteSpace(csrfSalt))
            {
                using var pageResp = await client.GetAsync(changePassPageUrl);
                pageResp.EnsureSuccessStatusCode();
                var html = await pageResp.Content.ReadAsStringAsync();
                csrfSalt = ReadCsrfSalt(html);
                if (string.IsNullOrWhiteSpace(txtName)) txtName = ReadHtmlInputValue(html, "txtName");
                if (string.IsNullOrWhiteSpace(tenantId)) tenantId = ReadHtmlInputValue(html, "txtTenant_id");
                if (string.IsNullOrWhiteSpace(txtCode)) txtCode = ReadHtmlInputValue(html, "txt_code");
            }

            var postData = new Dictionary<string, string>
            {
                { "csrfPreventionSalt", csrfSalt },
                { "txtName", string.IsNullOrWhiteSpace(txtName) ? activeChallenge.Username : txtName },
                { "txtTenant_id", tenantId },
                { "txtPassOld", activeChallenge.OldPassword },
                { "txtNEW_PASSWORD", newPassword },
                { "txtRENEW_PASSWORD", confirmPassword },
                { "txt_code", txtCode }
            };

            challenge.IsConsumed = true;
            activeChallenge.IsConsumed = true;

            var changePassUrl = $"{baseUrl}/ioc/servlet/login.ChangePass";
            using var content = new FormUrlEncodedContent(postData);
            using var request = new HttpRequestMessage(HttpMethod.Post, changePassUrl) { Content = content };
            request.Headers.Referrer = new Uri(changePassPageUrl);
            request.Headers.Add("Origin", baseUrl);

            using var response = await client.SendAsync(request);
            response.EnsureSuccessStatusCode();

            var finalUri = response.RequestMessage?.RequestUri;
            var finalUrl = finalUri?.ToString() ?? string.Empty;
            var responseHtml = await response.Content.ReadAsStringAsync();

            var urlCodeMatch = Regex.Match(finalUrl, @"[?&](?:invalid|param)=(-?\d+)", RegexOptions.IgnoreCase);
            var paramCode = urlCodeMatch.Success ? urlCodeMatch.Groups[1].Value : string.Empty;
            if (string.IsNullOrEmpty(paramCode))
            {
                var htmlCodeMatch = Regex.Match(responseHtml, @"var\s+_param\s*=\s*[""'](-?\d+)[""']", RegexOptions.IgnoreCase);
                if (htmlCodeMatch.Success)
                    paramCode = htmlCodeMatch.Groups[1].Value;
            }

            if (paramCode == "1")
                return (true, string.Empty);
            if (paramCode == "-1")
                return (false, "Phiên đổi mật khẩu đã hết hạn (Mã -1). Vui lòng bấm Đổi mật khẩu lần nữa để thử lại.");
            if (paramCode == "-2")
                return (false, "Mật khẩu hiện tại không đúng (Mã -2).");
            if (paramCode == "-3")
                return (false, "Mật khẩu mới không được trùng với mật khẩu cũ (Mã -3).");
            if (paramCode == "-4")
                return (false, "Mật khẩu không đúng định dạng hoặc đã nằm trong danh sách mật khẩu bị lộ (Mã -4). Vui lòng chọn mật khẩu khác.");
            if (paramCode == "-6")
                return (false, "Có lỗi trong quá trình đổi mật khẩu trên máy chủ IOC (Mã -6). Vui lòng thử lại.");
            if (!string.IsNullOrEmpty(paramCode))
                return (false, $"Đổi mật khẩu không thành công (Mã lỗi: {paramCode}).");

            if (finalUri?.AbsolutePath.Contains("login.jsp", StringComparison.OrdinalIgnoreCase) == true)
                return (true, string.Empty);

            if (finalUri?.AbsolutePath.Contains("changePass.jsp", StringComparison.OrdinalIgnoreCase) == true)
                return (false, "Đổi mật khẩu chưa được IOC xác nhận. Vui lòng thử mật khẩu khác.");

            return (true, string.Empty);
        }
        catch (Exception ex)
        {
            return (false, $"Lỗi đổi mật khẩu: {ex.Message}");
        }
    }

    private static bool IsSsoRedirect(Uri? currentUri, Uri targetUri)
    {
        if (currentUri == null) return false;
        return !string.Equals(currentUri.Host, targetUri.Host, StringComparison.OrdinalIgnoreCase)
            && (currentUri.Host.Contains("sso", StringComparison.OrdinalIgnoreCase)
                || currentUri.Query.Contains("service=", StringComparison.OrdinalIgnoreCase));
    }

    private static async Task<(string? Html, string ErrorMessage)> LoginViaCasSsoAsync(
        HttpClient client, Uri ssoUri, string ssoHtml, string username, string password, Uri targetUri)
    {
        var execution = ReadHtmlInputValue(ssoHtml, "execution");
        var eventId = ReadHtmlInputValue(ssoHtml, "_eventId");
        if (string.IsNullOrWhiteSpace(eventId)) eventId = "submit";
        if (string.IsNullOrWhiteSpace(execution))
            return (null, "Không đọc được mã phiên SSO (execution). Vui lòng thử lại.");

        var actionMatch = Regex.Match(ssoHtml, @"<form\b[^>]*\baction\s*=\s*(?:""([^""]*)""|'([^']*)')", RegexOptions.IgnoreCase);
        var rawAction = actionMatch.Success
            ? WebUtility.HtmlDecode(actionMatch.Groups[1].Success ? actionMatch.Groups[1].Value : actionMatch.Groups[2].Value)
            : string.Empty;
        var postUri = !string.IsNullOrWhiteSpace(rawAction) && Uri.TryCreate(ssoUri, rawAction, out var resolved)
            ? resolved
            : ssoUri;

        var ssoPostData = new Dictionary<string, string>
        {
            { "username", username },
            { "password", password },
            { "execution", execution },
            { "_eventId", eventId }
        };

        using var ssoContent = new FormUrlEncodedContent(ssoPostData);
        using var ssoRequest = new HttpRequestMessage(HttpMethod.Post, postUri) { Content = ssoContent };
        ssoRequest.Headers.Referrer = ssoUri;
        ssoRequest.Headers.Add("Origin", $"{ssoUri.Scheme}://{ssoUri.Authority}");

        using var ssoResponse = await client.SendAsync(ssoRequest);
        ssoResponse.EnsureSuccessStatusCode();

        var landedUri = ssoResponse.RequestMessage?.RequestUri;
        var landedHtml = await ssoResponse.Content.ReadAsStringAsync();

        if (landedUri == null || !string.Equals(landedUri.Host, targetUri.Host, StringComparison.OrdinalIgnoreCase))
        {
            var errMatch = Regex.Match(landedHtml, @"<div[^>]*\bid\s*=\s*[""']msg[""'][^>]*>(.*?)</div>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
            if (errMatch.Success)
            {
                var errText = WebUtility.HtmlDecode(Regex.Replace(errMatch.Groups[1].Value, @"<[^>]+>", " ")).Trim();
                if (!string.IsNullOrWhiteSpace(errText))
                    return (null, $"Đăng nhập SSO thất bại: {errText}");
            }
            return (null, "Đăng nhập SSO không thành công. Vui lòng kiểm tra lại tài khoản/mật khẩu.");
        }

        if (landedUri.AbsolutePath.Contains("/login/", StringComparison.OrdinalIgnoreCase))
            return (null, "IOC chưa xác nhận đăng nhập sau khi xác thực SSO. Vui lòng thử lại.");

        return (landedHtml, string.Empty);
    }

    private static string ReadHtmlInputValue(string html, string inputName)
    {
        foreach (Match input in Regex.Matches(html, @"<input\b[^>]*>", RegexOptions.IgnoreCase))
        {
            var attributes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match attribute in Regex.Matches(input.Value,
                "([\\w-]+)\\s*=\\s*(?:\"([^\"]*)\"|'([^']*)'|([^\\s>]+))"))
                attributes[attribute.Groups[1].Value] = WebUtility.HtmlDecode(
                    attribute.Groups[2].Success ? attribute.Groups[2].Value :
                    attribute.Groups[3].Success ? attribute.Groups[3].Value : attribute.Groups[4].Value);
            if (attributes.TryGetValue("name", out var name) && string.Equals(name, inputName, StringComparison.OrdinalIgnoreCase) &&
                attributes.TryGetValue("value", out var value))
                return value;
        }
        return string.Empty;
    }

    private static string GetLoginErrorMessage(string code) => code switch
    {
        "1" => "Tên đăng nhập hoặc mật khẩu không chính xác (Mã 1)",
        "3" => "Mã kiểm tra Captcha không hợp lệ (Mã 3)",
        "4" => "Tài khoản đang bị tạm khóa (Mã 4)",
        "9" => "Sai mật khẩu đăng nhập (Mã 9)",
        "10" => "Tài khoản bị vô hiệu hóa do đăng nhập sai nhiều lần (Mã 10)",
        _ => $"Đăng nhập không thành công (Mã lỗi: {code})"
    };

    private static readonly System.Threading.SemaphoreSlim CredentialLock = new(1, 1);

    private static async Task WriteCredentialsAsync(List<AccountCredential> accounts)
    {
        Directory.CreateDirectory(SavedCredentialFolder);
        var json = CredentialFileCodec.Serialize(accounts);
        var temporary = SavedCredentialFile + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await File.WriteAllTextAsync(temporary, json);
            File.Move(temporary, SavedCredentialFile, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    private static async Task<List<AccountCredential>> ReadCredentialsAsync()
    {
        if (!File.Exists(SavedCredentialFile)) return new();
        var (accounts, migrate) = CredentialFileCodec.Deserialize(await File.ReadAllTextAsync(SavedCredentialFile));
        if (migrate) await WriteCredentialsAsync(accounts);
        return accounts;
    }

    public async Task SaveCredentialsAsync(AccountCredential credential)
    {
        await CredentialLock.WaitAsync();
        try
        {
            var list = await ReadCredentialsAsync();
            list.RemoveAll(x => string.Equals(x.Username, credential.Username, StringComparison.OrdinalIgnoreCase));
            list.Insert(0, credential);
            await WriteCredentialsAsync(list);
        }
        finally { CredentialLock.Release(); }
    }

    public async Task<List<AccountCredential>> LoadAllCredentialsAsync()
    {
        await CredentialLock.WaitAsync();
        try { return await ReadCredentialsAsync(); }
        finally { CredentialLock.Release(); }
    }


    public async Task DeleteCredentialAsync(string username)
    {
        await CredentialLock.WaitAsync();
        try
        {
            var list = await ReadCredentialsAsync();
            list.RemoveAll(x => string.Equals(x.Username, username, StringComparison.OrdinalIgnoreCase));
            await WriteCredentialsAsync(list);
        }
        finally { CredentialLock.Release(); }
    }

}
