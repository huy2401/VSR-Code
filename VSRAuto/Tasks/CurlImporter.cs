using System.Text;

namespace VSRAuto.Tasks;

/// <summary>Phân tích lệnh cURL (bash hoặc cmd) thành cấu hình nguồn API, giống chức năng Import cURL của Postman.</summary>
public static class CurlImporter
{
    public sealed record Result(ApiSourceConfig Source, string? PlainSecret, List<string> Notes);

    public static Result Parse(string curl)
    {
        var notes = new List<string>();
        var tokens = Tokenize(Normalize(curl));
        if (tokens.Count == 0 || !tokens[0].Equals("curl", StringComparison.OrdinalIgnoreCase) && !tokens[0].Equals("curl.exe", StringComparison.OrdinalIgnoreCase))
            throw new FormatException("Không phải lệnh cURL (phải bắt đầu bằng 'curl').");
        var cfg = new ApiSourceConfig { Method = ApiMethod.Get, Body = ApiBodyKind.Form };
        string? url = null, secret = null;
        var bodies = new List<string>();
        var forceGet = false;
        string? method = null;
        for (var i = 1; i < tokens.Count; i++)
        {
            var t = tokens[i];
            string Next() => i + 1 < tokens.Count ? tokens[++i] : "";
            switch (t)
            {
                case "-X" or "--request": method = Next().ToUpperInvariant(); break;
                case "-H" or "--header":
                    var h = Next(); var c = h.IndexOf(':');
                    if (c > 0) cfg.Headers.Add(new KeyValue { Name = h[..c].Trim(), Value = h[(c + 1)..].Trim() });
                    break;
                case "-d" or "--data" or "--data-raw" or "--data-binary" or "--data-ascii" or "--data-urlencode": bodies.Add(Next()); break;
                case "-u" or "--user":
                    var u = Next(); var k = u.IndexOf(':');
                    cfg.Auth = ApiAuthKind.Basic; cfg.Username = k < 0 ? u : u[..k]; secret = k < 0 ? "" : u[(k + 1)..]; break;
                case "-b" or "--cookie": cfg.Headers.Add(new KeyValue { Name = "Cookie", Value = Next() }); break;
                case "-G" or "--get": forceGet = true; break;
                case "--url": url = Next(); break;
                case "-A" or "--user-agent": cfg.Headers.Add(new KeyValue { Name = "User-Agent", Value = Next() }); break;
                case "-e" or "--referer": cfg.Headers.Add(new KeyValue { Name = "Referer", Value = Next() }); break;
                case "-L" or "--location" or "--compressed" or "-k" or "--insecure" or "-s" or "--silent" or "-S" or "-v" or "-i" or "--http1.1" or "--http2": break;
                case "-o" or "--output" or "-m" or "--max-time" or "--connect-timeout" or "-w" or "--proxy" or "-x": Next(); break;
                default:
                    if (!t.StartsWith('-') && url == null) url = t;
                    else if (t.StartsWith('-')) notes.Add("Bỏ qua tùy chọn: " + t);
                    break;
            }
        }
        if (string.IsNullOrWhiteSpace(url)) throw new FormatException("Không tìm thấy URL trong lệnh cURL.");

        var qi = url.IndexOf('?');
        if (qi >= 0)
        {
            foreach (var pair in url[(qi + 1)..].Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var e = pair.IndexOf('=');
                cfg.QueryParams.Add(new KeyValue { Name = Decode(e < 0 ? pair : pair[..e]), Value = e < 0 ? "" : Decode(pair[(e + 1)..]) });
            }
            url = url[..qi];
        }
        cfg.Url = url;

        // Authorization header → chuyển thành mục xác thực.
        var auth = cfg.Headers.FirstOrDefault(x => x.Name.Equals("Authorization", StringComparison.OrdinalIgnoreCase));
        if (auth != null)
        {
            if (auth.Value.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)) { cfg.Auth = ApiAuthKind.Bearer; secret = auth.Value[7..].Trim(); cfg.Headers.Remove(auth); }
            else if (auth.Value.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    var dec = Encoding.UTF8.GetString(Convert.FromBase64String(auth.Value[6..].Trim())); var k = dec.IndexOf(':');
                    cfg.Auth = ApiAuthKind.Basic; cfg.Username = k < 0 ? dec : dec[..k]; secret = k < 0 ? "" : dec[(k + 1)..]; cfg.Headers.Remove(auth);
                }
                catch (FormatException) { }
            }
        }

        var body = string.Join("&", bodies);
        var ctype = cfg.Headers.FirstOrDefault(x => x.Name.Equals("Content-Type", StringComparison.OrdinalIgnoreCase))?.Value ?? "";
        if (body.Length > 0 && !forceGet)
        {
            if (ctype.Contains("json", StringComparison.OrdinalIgnoreCase) || body.TrimStart().StartsWith('{') || body.TrimStart().StartsWith('['))
            { cfg.Body = ApiBodyKind.Json; cfg.RawBody = body; }
            else
            {
                cfg.Body = ApiBodyKind.Form;
                foreach (var pair in body.Split('&', StringSplitOptions.RemoveEmptyEntries))
                {
                    var e = pair.IndexOf('=');
                    cfg.Parameters.Add(new KeyValue { Name = Decode(e < 0 ? pair : pair[..e]), Value = e < 0 ? "" : Decode(pair[(e + 1)..]) });
                }
            }
            cfg.Headers.RemoveAll(x => x.Name.Equals("Content-Type", StringComparison.OrdinalIgnoreCase));
        }
        else if (body.Length > 0)
            foreach (var pair in body.Split('&', StringSplitOptions.RemoveEmptyEntries))
            { var e = pair.IndexOf('='); cfg.QueryParams.Add(new KeyValue { Name = Decode(e < 0 ? pair : pair[..e]), Value = e < 0 ? "" : Decode(pair[(e + 1)..]) }); }

        cfg.Method = method == "GET" || (method == null && (body.Length == 0 || forceGet)) ? ApiMethod.Get : ApiMethod.Post;
        if (method is not (null or "GET" or "POST")) notes.Add($"Phương thức {method} chưa hỗ trợ, dùng POST.");
        return new Result(cfg, secret, notes);
    }

    private static string Decode(string s) { try { return Uri.UnescapeDataString(s.Replace('+', ' ')); } catch { return s; } }

    /// <summary>Gộp dòng nối (\ hoặc ^) và bỏ ký tự thoát của cmd.</summary>
    private static string Normalize(string text)
    {
        text = text.Replace("\r\n", "\n").Trim();
        text = System.Text.RegularExpressions.Regex.Replace(text, @"\\\n\s*", " ");
        if (text.Contains("^\n") || text.Contains("^\""))
        {
            text = System.Text.RegularExpressions.Regex.Replace(text, @"\^\n\s*", " ");
            text = System.Text.RegularExpressions.Regex.Replace(text, @"\^(.)", "$1");
        }
        return text.Replace('\n', ' ');
    }

    private static List<string> Tokenize(string s)
    {
        var tokens = new List<string>(); var sb = new StringBuilder(); var has = false;
        for (var i = 0; i < s.Length; i++)
        {
            var c = s[i];
            if (char.IsWhiteSpace(c)) { if (has) { tokens.Add(sb.ToString()); sb.Clear(); has = false; } continue; }
            has = true;
            if (c == '$' && i + 1 < s.Length && s[i + 1] == '\'')
            {
                i += 2;
                for (; i < s.Length && s[i] != '\''; i++)
                {
                    if (s[i] == '\\' && i + 1 < s.Length) { i++; sb.Append(s[i] switch { 'n' => '\n', 't' => '\t', 'r' => '\r', _ => s[i] }); }
                    else sb.Append(s[i]);
                }
            }
            else if (c == '\'') { for (i++; i < s.Length && s[i] != '\''; i++) sb.Append(s[i]); }
            else if (c == '"')
            {
                for (i++; i < s.Length && s[i] != '"'; i++)
                {
                    if (s[i] == '\\' && i + 1 < s.Length && s[i + 1] is '"' or '\\' or '$' or '`') i++;
                    sb.Append(s[i]);
                }
            }
            else if (c == '\\' && i + 1 < s.Length) sb.Append(s[++i]);
            else sb.Append(c);
        }
        if (has) tokens.Add(sb.ToString());
        return tokens;
    }
}
