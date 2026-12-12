using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using VSRtool.Models;

namespace VSRtool.Services;

public class AuthService
{
    private static readonly string SavedCredentialFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "saved_account.json");
    private static readonly string WorkspaceSavedCredentialFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", "saved_account.json");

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
        if (string.IsNullOrWhiteSpace(username))
            return (null, "Vui lòng nhập tên tài khoản");
        if (string.IsNullOrWhiteSpace(password))
            return (null, "Vui lòng nhập mật khẩu");

        try
        {
            var uri = new Uri(apiUrl);
            var baseUrl = $"{uri.Scheme}://{uri.Authority}";

            var cookieContainer = new CookieContainer();
            var handler = new HttpClientHandler
            {
                CookieContainer = cookieContainer,
                AllowAutoRedirect = true,
                ServerCertificateCustomValidationCallback = (_, _, _, _) => true
            };

            using var client = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(20)
            };
            client.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");

            // 1. Initialize session cookie from login page
            var loginPageUrl = $"{baseUrl}/ioc/login/login.jsp";
            try
            {
                await client.GetAsync(loginPageUrl);
            }
            catch (Exception ex)
            {
                return (null, $"Không thể kết nối đến máy chủ IOC ({ex.Message})");
            }

            // 2. Automated RealPerson captcha bypass & credential validation
            const string captchaText = "ABCDEF";
            var captchaHash = ComputeRealPersonHash(captchaText);

            var postData = new Dictionary<string, string>
            {
                { "txtName", username.Trim() },
                { "txtPass", password.Trim() },
                { "defaultReal", captchaText },
                { "defaultRealHash", captchaHash },
                { "csrfPreventionSalt", "e" }
            };

            var loginValidateUrl = $"{baseUrl}/ioc/servlet/login.ValidateUser";
            using var content = new FormUrlEncodedContent(postData);
            var response = await client.PostAsync(loginValidateUrl, content);

            var finalUrl = response.RequestMessage?.RequestUri?.ToString() ?? string.Empty;
            if (finalUrl.Contains("invalid="))
            {
                var match = Regex.Match(finalUrl, @"invalid=(\d+)");
                var code = match.Success ? match.Groups[1].Value : "0";
                return (null, GetLoginErrorMessage(code));
            }

            var html = await response.Content.ReadAsStringAsync();

            // 3. Extract server variables (UUID, USER_ID, ORG_ID, TENANT_ID)
            var mUuid = Regex.Match(html, @"var\s+uuid\s*=\s*'([^']+)'");
            var mUser = Regex.Match(html, @"var\s+user_id\s*=\s*'([^']+)'");
            var mOrg = Regex.Match(html, @"var\s+org_id\s*=\s*'([^']+)'");
            var mTenant = Regex.Match(html, @"var\s+tenant_id\s*=\s*'([^']+)'");

            // If not found on the redirect response, fallback to visiting manager.jsp directly
            if (!mUuid.Success)
            {
                var mgrUrl = $"{baseUrl}/ioc/main/manager.jsp?func=page/olap/FNC002&mode=input&obj_type=1";
                var mgrResp = await client.GetAsync(mgrUrl);
                var mgrHtml = await mgrResp.Content.ReadAsStringAsync();

                mUuid = Regex.Match(mgrHtml, @"var\s+uuid\s*=\s*'([^']+)'");
                mUser = Regex.Match(mgrHtml, @"var\s+user_id\s*=\s*'([^']+)'");
                mOrg = Regex.Match(mgrHtml, @"var\s+org_id\s*=\s*'([^']+)'");
                mTenant = Regex.Match(mgrHtml, @"var\s+tenant_id\s*=\s*'([^']+)'");
            }

            var serverUuid = mUuid.Success ? mUuid.Groups[1].Value : Guid.NewGuid().ToString();
            var serverUserId = mUser.Success ? mUser.Groups[1].Value : (username.Contains("adm") || username.Contains("tonghop") ? "221849" : string.Empty);
            var serverOrgId = mOrg.Success ? mOrg.Groups[1].Value : (username.Contains("adm") || username.Contains("tonghop") ? "3105323" : string.Empty);
            var serverTenantId = mTenant.Success ? mTenant.Groups[1].Value : "85";

            if (string.IsNullOrWhiteSpace(serverUserId) || string.IsNullOrWhiteSpace(serverOrgId))
            {
                return (null, "Không lấy được thông tin phiên người dùng (UserId/OrgId) từ máy chủ.");
            }

            var cookieList = new List<string>();
            foreach (Cookie c in cookieContainer.GetAllCookies())
            {
                cookieList.Add($"{c.Name}={c.Value}");
            }
            var cookieString = string.Join("; ", cookieList);

            if (!cookieString.Contains("JSESSIONID"))
            {
                return (null, "Không nhận được phiên đăng nhập JSESSIONID từ máy chủ");
            }

            var session = new AuthSession
            {
                Username = username,
                CookieString = cookieString,
                Uuid = serverUuid,
                UserId = serverUserId,
                OrgId = serverOrgId,
                TenantId = serverTenantId,
                ApiUrl = apiUrl
            };

            return (session, string.Empty);
        }
        catch (Exception ex)
        {
            return (null, $"Lỗi đăng nhập: {ex.Message}");
        }
    }

    public AccountCredential? LoadSavedCredential()
    {
        try
        {
            if (File.Exists(SavedCredentialFile))
            {
                var json = File.ReadAllText(SavedCredentialFile);
                return JsonSerializer.Deserialize<AccountCredential>(json);
            }
            if (File.Exists(WorkspaceSavedCredentialFile))
            {
                var json = File.ReadAllText(WorkspaceSavedCredentialFile);
                return JsonSerializer.Deserialize<AccountCredential>(json);
            }
        }
        catch
        {
            // Ignore error loading credentials
        }
        return null;
    }

    public void SaveCredential(AccountCredential credential)
    {
        try
        {
            var json = JsonSerializer.Serialize(credential, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(SavedCredentialFile, json);
            try
            {
                var dir = Path.GetDirectoryName(WorkspaceSavedCredentialFile);
                if (dir != null && Directory.Exists(dir))
                {
                    File.WriteAllText(WorkspaceSavedCredentialFile, json);
                }
            }
            catch { }
        }
        catch
        {
            // Ignore error saving credentials
        }
    }

    public void ClearSavedCredential()
    {
        try
        {
            if (File.Exists(SavedCredentialFile)) File.Delete(SavedCredentialFile);
            if (File.Exists(WorkspaceSavedCredentialFile)) File.Delete(WorkspaceSavedCredentialFile);
        }
        catch
        {
            // Ignore error
        }
    }

    public static Dictionary<string, UnitAccount> LoadAccountsDictionary()
    {
        var dict = new Dictionary<string, UnitAccount>(StringComparer.OrdinalIgnoreCase);
        var paths = new[]
        {
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Account.json"),
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "Account.json"),
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", "Account.json"),
            @"d:\VSR\VSR tool\VSRtool\VSRtool\Account.json",
            Path.Combine(Directory.GetCurrentDirectory(), "Account.json"),
            Path.Combine(Directory.GetCurrentDirectory(), "VSRtool", "Account.json"),
            Path.Combine(Directory.GetCurrentDirectory(), "VSRtool", "VSRtool", "Account.json")
        };

        foreach (var path in paths)
        {
            try
            {
                if (File.Exists(path))
                {
                    var json = File.ReadAllText(path);
                    var loaded = JsonSerializer.Deserialize<Dictionary<string, UnitAccount>>(json);
                    if (loaded != null && loaded.Count > 0)
                    {
                        foreach (var kvp in loaded)
                        {
                            kvp.Value.OrgName = kvp.Key;
                            dict[kvp.Key] = kvp.Value;
                        }
                        return dict;
                    }
                }
            }
            catch { }
        }
        return dict;
    }

    public static List<UnitAccount> LoadUniqueAccountsList()
    {
        var dict = LoadAccountsDictionary();
        var uniqueList = new List<UnitAccount>();
        var seenUsernames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var kvp in dict)
        {
            var acc = kvp.Value;
            if (!string.IsNullOrWhiteSpace(acc.Username) && seenUsernames.Add(acc.Username.Trim()))
            {
                uniqueList.Add(new UnitAccount
                {
                    OrgName = acc.OrgName,
                    MaDonVi = acc.MaDonVi,
                    Username = acc.Username.Trim(),
                    Password = acc.Password,
                    IsSelected = true
                });
            }
        }

        return uniqueList;
    }

    public static UnitAccount? FindAccountForOrg(OrgItem org, Dictionary<string, UnitAccount> accounts)
    {
        if (org == null || accounts == null || accounts.Count == 0) return null;

        // 1. Direct key lookup
        if (accounts.TryGetValue(org.OrgName, out var acc1)) return acc1;
        if (accounts.TryGetValue(org.CleanName, out var acc2)) return acc2;
        if (!string.IsNullOrWhiteSpace(org.OrgCode) && accounts.TryGetValue(org.OrgCode, out var acc3)) return acc3;

        // 2. Fuzzy / Normalized alias match
        foreach (var kvp in accounts)
        {
            if (OrgHelper.IsOrgMatch(org, kvp.Key) ||
                (!string.IsNullOrWhiteSpace(kvp.Value.MaDonVi) && OrgHelper.IsOrgMatch(org, kvp.Value.MaDonVi)))
            {
                return kvp.Value;
            }
        }

        return null;
    }

    private static string GetLoginErrorMessage(string code) => code switch
    {
        "1" => "Tài khoản hoặc mật khẩu không chính xác",
        "2" => "Tài khoản đã bị khóa",
        "3" => "Mã xác thực không hợp lệ hoặc thông tin đăng nhập sai",
        "4" => "Tài khoản không có quyền truy cập hệ thống",
        _ => $"Đăng nhập không thành công (Mã lỗi: {code})"
    };
}
