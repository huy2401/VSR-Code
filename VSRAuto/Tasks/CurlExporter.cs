using System.Text.Json;
using System.Text.RegularExpressions;
using VSRAuto.ApiSources;

namespace VSRAuto.Tasks;

/// <summary>
/// Xuất nguồn API thành lệnh cURL (kiểu bash cho Postman, Git Bash, nút "Import cURL"; hoặc kiểu PowerShell), dựng từ đúng yêu cầu mà VSRAuto gửi.
/// Tài khoản, mật khẩu, token không bao giờ được xuất: thay bằng chữ để người nhận tự điền.
/// </summary>
public static class CurlExporter
{
    public const string User = "TEN_DANG_NHAP", Password = "MAT_KHAU", Token = "TOKEN", Secret = "DIEN_VAO_DAY";

    private const string SecretNames = @"pass|pwd|secret|token|api[-_]?key|security[-_]?code|user[-_]?name|^user$|^account$|^cookie$|^authorization$";
    private static bool IsSecret(string name) => Regex.IsMatch(name, SecretNames, RegexOptions.IgnoreCase);

    /// <summary>Danh sách lệnh theo thứ tự chạy: (tên bước, lệnh cURL).</summary>
    public static async Task<List<(string Title, string Command)>> ExportAsync(ApiSourceConfig source, DateTime now, PeriodInfo? period, bool powerShell = false)
    {
        string Quote(string s) => powerShell ? "'" + s.Replace("'", "''") + "'" : "'" + s.Replace("'", "'\\''") + "'";
        string Header(string name, string value) => "-H " + Quote(name + ": " + value);
        // PowerShell 5 làm mất dấu " khi truyền tham số cho curl.exe, nên thân có dấu " được đưa qua ống dẫn (chỉ dùng ký tự ASCII vì ống dẫn không giữ dấu tiếng Việt).
        string Command(string start, IEnumerable<string> options, string? body)
        {
            var piped = powerShell && body != null && body.Contains('"');
            var parts = new List<string> { (piped ? Quote(Ascii(body!)) + " | " : "") + (powerShell ? "curl.exe " : "curl ") + start };
            parts.AddRange(options);
            if (body != null) parts.Add(piped ? "--data-binary '@-'" : "--data-raw " + Quote(body));
            return string.Join(powerShell ? " `\n  " : " \\\n  ", parts);
        }

        // Che trên bản sao rồi mới dựng yêu cầu, nên giá trị thật không đi vào lệnh.
        var cfg = JsonSerializer.Deserialize<ApiSourceConfig>(JsonSerializer.Serialize(source))!;
        foreach (var p in cfg.QueryParams.Concat(cfg.Parameters).Concat(cfg.Headers).Where(p => p.Value.Length > 0 && IsSecret(p.Name))) p.Value = Secret;
        cfg.RawBody = Regex.Replace(cfg.RawBody, "\"([^\"]+)\"(\\s*:\\s*)(\"(?:[^\"\\\\]|\\\\.)*\"|[0-9][0-9.]*)", m => IsSecret(m.Groups[1].Value) ? $"\"{m.Groups[1].Value}\"{m.Groups[2].Value}\"{Secret}\"" : m.Value);
        cfg.Url = Regex.Replace(cfg.Url, @"([?&])([^=&]+)=([^&]*)", m => IsSecret(m.Groups[2].Value) ? $"{m.Groups[1].Value}{m.Groups[2].Value}={Secret}" : m.Value);

        Dictionary<string, string>? page = null;
        if (cfg.Paging.Enabled)
        {
            page = new(StringComparer.OrdinalIgnoreCase) { [cfg.Paging.PageField] = cfg.Paging.StartPage.ToString() };
            if (!string.IsNullOrWhiteSpace(cfg.Paging.SizeField)) page[cfg.Paging.SizeField] = cfg.Paging.PageSize.ToString();
        }
        using var message = new ConfigurableApiSource(cfg).BuildMessage(now, period, page);

        var steps = new List<(string, string)>();
        var parts = new List<string>();
        switch (cfg.Auth)
        {
            case ApiAuthKind.Basic: parts.Add($"-u {Quote(User + ":" + Password)}"); break;
            case ApiAuthKind.Header when !string.IsNullOrWhiteSpace(cfg.AuthHeaderName): parts.Add(Header(cfg.AuthHeaderName, Secret)); break;
            case ApiAuthKind.Bearer or ApiAuthKind.BearerLogin or ApiAuthKind.SsoLogin: parts.Add(Header("Authorization", "Bearer " + Token)); break;
        }
        if (cfg.Auth == ApiAuthKind.BearerLogin)
        {
            var login = new Dictionary<string, string> { ["userName"] = User, ["password"] = Password };
            if (cfg.ProtectedSecurityCode.Length > 0) login["securityCode"] = Secret;
            steps.Add(("Lấy token", Command($"-X POST {Quote(cfg.TokenUrl)}", new[] { Header("Content-Type", "application/json") }, JsonSerializer.Serialize(login))));
        }
        if (cfg.Auth == ApiAuthKind.SsoLogin) parts.Add(Header("Tenant", "root"));
        foreach (var h in message.Headers) parts.Add(Header(h.Key, string.Join(", ", h.Value)));
        string? content = null;
        if (message.Content != null)
        {
            foreach (var h in message.Content.Headers.Where(h => !h.Key.Equals("Content-Length", StringComparison.OrdinalIgnoreCase))) parts.Add(Header(h.Key, string.Join(", ", h.Value)));
            content = await message.Content.ReadAsStringAsync();
        }
        steps.Add(("Gọi số liệu", Command($"-X {message.Method} {Quote(message.RequestUri!.AbsoluteUri)}", parts, content)));
        return steps;
    }

    private static string Ascii(string json) => string.Concat(json.Select(c => c < 128 ? c.ToString() : $"\\u{(int)c:x4}"));
}
