using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace VSRAuto.Tasks;

/// <summary>
/// Lấy và giữ token đăng nhập cho API kiểu "POST tên đăng nhập/mật khẩu → token".
/// Token dùng lại đến khi gần hết hạn (không đăng nhập mỗi lần gọi để tránh bị khóa tài khoản); lưu mã hóa DPAPI
/// trong LocalAppData\VSRAuto\token-cache.json để các lần chạy dòng lệnh khác nhau dùng chung.
/// </summary>
public static class ApiTokenProvider
{
    private static readonly object Gate = new();
    private static readonly TimeSpan Margin = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan DefaultLife = TimeSpan.FromHours(55); // tài liệu: hiệu lực 60 giờ

    private sealed record Entry(string ProtectedToken, DateTime ExpiresUtc);

    public static string? CachePath { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VSRAuto", "token-cache.json");

    private static string Key(string url, string user) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(url.Trim().ToLowerInvariant() + "|" + user.Trim().ToLowerInvariant())));

    private static Dictionary<string, Entry> Load()
    {
        try
        {
            if (CachePath != null && File.Exists(CachePath))
                return JsonSerializer.Deserialize<Dictionary<string, Entry>>(File.ReadAllText(CachePath)) ?? new();
        }
        catch { }
        return new();
    }

    private static void Save(Dictionary<string, Entry> all)
    {
        if (CachePath == null) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(CachePath)!);
            File.WriteAllText(CachePath, JsonSerializer.Serialize(all.Where(e => e.Value.ExpiresUtc > DateTime.UtcNow).ToDictionary(e => e.Key, e => e.Value)));
        }
        catch { }
    }

    /// <summary>Token còn hiệu lực trong bộ nhớ đệm (null nếu chưa có / sắp hết hạn).</summary>
    public static string? Cached(string tokenUrl, string user)
    {
        lock (Gate)
        {
            if (Load().TryGetValue(Key(tokenUrl, user), out var e) && e.ExpiresUtc - Margin > DateTime.UtcNow)
            {
                try { return SecretProtector.Unprotect(e.ProtectedToken); } catch { }
            }
            return null;
        }
    }

    public static void Invalidate(string tokenUrl, string user)
    {
        lock (Gate)
        {
            var all = Load();
            if (all.Remove(Key(tokenUrl, user))) Save(all);
        }
    }

    /// <summary>Lấy token: dùng lại bản còn hạn, nếu không thì đăng nhập (POST JSON userName/password).</summary>
    public static async Task<string> GetAsync(string tokenUrl, string user, string password, HttpClient? http, int timeoutSeconds, CancellationToken ct, string securityCode = "")
    {
        if (!Uri.TryCreate(tokenUrl, UriKind.Absolute, out var uri) || (uri.Scheme != "https" && uri.Scheme != "http"))
            throw new InvalidOperationException("Địa chỉ lấy token không hợp lệ.");
        if (string.IsNullOrWhiteSpace(user) || string.IsNullOrEmpty(password))
            throw new InvalidOperationException("Nhập tên đăng nhập và mật khẩu để lấy token.");
        var cached = Cached(tokenUrl, user);
        if (cached != null) return cached;

        using var message = new HttpRequestMessage(HttpMethod.Post, uri)
        {
            Content = new StringContent(JsonSerializer.Serialize(string.IsNullOrWhiteSpace(securityCode)
                ? (object)new { userName = user, password }
                : new { userName = user, password, securityCode = securityCode.Trim() }), Encoding.UTF8, "application/json")
        };
        message.Headers.Accept.ParseAdd("application/json");
        var client = http ?? new HttpClient { Timeout = TimeSpan.FromSeconds(Math.Clamp(timeoutSeconds, 5, 600)) };
        try
        {
            using var response = await client.SendAsync(message, ct);
            var body = await response.Content.ReadAsStringAsync(ct);
            if ((int)response.StatusCode == 401)
                throw new InvalidOperationException("Sai tên đăng nhập hoặc mật khẩu API (HTTP 401). Không thử lại để tránh khóa tài khoản.");
            if (!response.IsSuccessStatusCode)
                throw new HttpRequestException($"Lấy token lỗi HTTP {(int)response.StatusCode}: {(body.Length > 200 ? body[..200] : body)}");
            string? token;
            try
            {
                using var doc = JsonDocument.Parse(body);
                token = doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("token", out var t) ? t.GetString() : null;
            }
            catch (JsonException) { token = null; }
            if (string.IsNullOrWhiteSpace(token)) throw new InvalidDataException("Phản hồi lấy token không có trường 'token'.");
            Remember(tokenUrl, user, token);
            return token;
        }
        finally { if (http == null) client.Dispose(); }
    }

    /// <summary>Như GetAsync nhưng đăng nhập qua trang SSO (xem SsoLogin).</summary>
    public static async Task<string> GetSsoAsync(string entryUrl, string user, string password, int timeoutSeconds, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(user) || string.IsNullOrEmpty(password))
            throw new InvalidOperationException("Nhập tên đăng nhập và mật khẩu SSO.");
        var cached = Cached(entryUrl, user);
        if (cached != null) return cached;
        var token = await SsoLogin.GetTokenAsync(entryUrl, user, password, timeoutSeconds, ct);
        Remember(entryUrl, user, token);
        return token;
    }

    private static void Remember(string url, string user, string token)
    {
        lock (Gate)
        {
            var all = Load();
            all[Key(url, user)] = new Entry(SecretProtector.Protect(token), DateTime.UtcNow + (ExpiryOf(token) ?? DefaultLife));
            Save(all);
        }
    }

    /// <summary>Thời gian còn lại theo trường exp của JWT (nếu đọc được).</summary>
    internal static TimeSpan? ExpiryOf(string jwt)
    {
        try
        {
            var parts = jwt.Split('.');
            if (parts.Length < 2) return null;
            var p = parts[1].Replace('-', '+').Replace('_', '/');
            p = p.PadRight(p.Length + (4 - p.Length % 4) % 4, '=');
            using var doc = JsonDocument.Parse(Convert.FromBase64String(p));
            if (!doc.RootElement.TryGetProperty("exp", out var exp) || !exp.TryGetInt64(out var secs)) return null;
            var left = DateTimeOffset.FromUnixTimeSeconds(secs).UtcDateTime - DateTime.UtcNow;
            return left > TimeSpan.Zero ? left : null;
        }
        catch { return null; }
    }
}
