using System.Net;
using System.Text.RegularExpressions;

namespace VSRAuto.Tasks;

/// <summary>
/// Đăng nhập qua trang SSO (WSO2) như trình duyệt: mở địa chỉ vào của ứng dụng (vd https://motcua…/sso/wso2is),
/// theo chuyển hướng tới trang đăng nhập, gửi tên/mật khẩu một lần, rồi lấy token do ứng dụng cấp khi quay về.
/// Gặp CAPTCHA hoặc bước xác nhận thêm thì dừng, không tìm cách vượt.
/// </summary>
public static class SsoLogin
{
    private static readonly Regex Jwt = new(@"eyJ[\w-]+\.[\w-]+\.[\w-]+", RegexOptions.Compiled);

    public static async Task<string> GetTokenAsync(string entryUrl, string user, string password, int timeoutSeconds, CancellationToken ct)
    {
        if (!Uri.TryCreate(entryUrl, UriKind.Absolute, out var entry) || !Secure(entry))
            throw new InvalidOperationException("Địa chỉ vào SSO phải là https, ví dụ https://motcua.hatinh.gov.vn/sso/wso2is.");
        using var handler = new HttpClientHandler { AllowAutoRedirect = false, CookieContainer = new CookieContainer() };
        using var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(Math.Clamp(timeoutSeconds, 5, 600)) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) VSRAuto");

        var url = entry;
        HttpContent? form = null;
        var submitted = false;
        var trail = new List<string>(); // chỉ ghi đường dẫn và tên tham số, không ghi giá trị
        for (var hop = 0; hop < 15; hop++)
        {
            using var request = new HttpRequestMessage(form == null ? HttpMethod.Get : HttpMethod.Post, url) { Content = form };
            form = null;
            using var response = await http.SendAsync(request, ct);
            var body = await response.Content.ReadAsStringAsync(ct);
            var status = (int)response.StatusCode;
            var next = response.Headers.Location is { } l ? (l.IsAbsoluteUri ? l : new Uri(url, l)) : null;
            trail.Add($"{status} {url.Host}{url.AbsolutePath}{ParameterNames(url)}");

            // Chỉ nhận token từ chính ứng dụng (bỏ qua token của máy chủ đăng nhập).
            if (submitted && url.Authority == entry.Authority)
            {
                var cookies = response.Headers.TryGetValues("Set-Cookie", out var sc) ? string.Join(";", sc) : "";
                foreach (var text in new[] { next?.OriginalString ?? "", body, cookies })
                    if (Jwt.Match(Uri.UnescapeDataString(text)) is { Success: true } m) return m.Value;
            }

            if (status is >= 300 and < 400 && next != null)
            {
                if (next.Query.Contains("authFailure=true", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("SSO từ chối: sai tên đăng nhập hoặc mật khẩu (hoặc tài khoản bị khóa). Không thử lại.");
                if (!Secure(next)) throw new InvalidOperationException("SSO chuyển sang địa chỉ không an toàn (không phải https). Đã dừng.");
                url = next;
                continue;
            }

            if (status == 200 && body.Contains("id=\"loginForm\"", StringComparison.Ordinal))
            {
                if (submitted) throw new InvalidOperationException("SSO hiện lại trang đăng nhập: sai tên đăng nhập hoặc mật khẩu. Không thử lại.");
                if (Regex.IsMatch(body, "class=\"[^\"]*\\bg-recaptcha\\b|recaptcha/(api|enterprise)\\.js", RegexOptions.IgnoreCase))
                    throw new InvalidOperationException("Trang đăng nhập đang yêu cầu CAPTCHA — công cụ không tự vượt CAPTCHA. Cần tài khoản API.");
                var action = Regex.Match(body, "<form[^>]*action=[\"']([^\"']+)[\"'][^>]*id=[\"']loginForm[\"']|<form[^>]*id=[\"']loginForm[\"'][^>]*action=[\"']([^\"']+)[\"']", RegexOptions.IgnoreCase);
                var key = Regex.Match(body, "name=[\"']sessionDataKey[\"']\\s+value=[\"']([^\"']+)[\"']", RegexOptions.IgnoreCase);
                if (!action.Success || !key.Success) throw new InvalidDataException("Không đọc được biểu mẫu đăng nhập SSO (trang đã đổi?).");
                var target = new Uri(url, WebUtility.HtmlDecode(action.Groups[1].Success ? action.Groups[1].Value : action.Groups[2].Value));
                if (!Secure(target) || target.Authority != url.Authority)
                    throw new InvalidOperationException("Biểu mẫu đăng nhập gửi mật khẩu sang máy chủ khác. Đã dừng.");
                form = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["username"] = user.Trim(), ["password"] = password, ["sessionDataKey"] = WebUtility.HtmlDecode(key.Groups[1].Value)
                });
                url = target;
                submitted = true;
                continue;
            }
            break;
        }
        throw new InvalidDataException((submitted ? "Đã đăng nhập SSO nhưng không tìm thấy token ứng dụng trả về." : "Không tới được trang đăng nhập SSO.")
            + " Các bước đã đi: " + string.Join(" → ", trail));
    }

    private static bool Secure(Uri u) => u.Scheme == Uri.UriSchemeHttps || (u.Scheme == Uri.UriSchemeHttp && u.IsLoopback);

    private static string ParameterNames(Uri u) => u.Query.Length <= 1 ? ""
        : "?" + string.Join(",", u.Query[1..].Split('&').Select(p => p.Split('=')[0]));
}
