using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using VSR.Models;

namespace VSR.Services;

internal static class IocResponse
{
    public const string SessionExpiredMessage = "Có thể đã hết phiên đăng nhập. Hãy thử đăng xuất và đăng nhập lại.";

    internal static string FormatExceptionError(Exception ex, string? prefix = null)
    {
        if (ex is IocSessionClosedException) return ex.Message;
        if (ex is TimeoutException || ex is OperationCanceledException)
            return "Quá thời gian chờ phản hồi. Hãy nhấn Làm mới để thử lại.";
        if (ex.Message.Contains("500") ||
            ex.Message.Contains("Internal Server Error", StringComparison.OrdinalIgnoreCase) ||
            ex.Message.Contains("hết phiên đăng nhập", StringComparison.OrdinalIgnoreCase) ||
            (ex is HttpRequestException hex && (int?)hex.StatusCode is 401 or 403 or 500))
        {
            return SessionExpiredMessage;
        }

        return string.IsNullOrWhiteSpace(prefix) ? ex.Message : $"{prefix}: {ex.Message}";
    }

    internal static async Task<List<JsonElement>> ExecuteRestServiceQueryAsync(AuthSession session, RestServicePayload payload,
        CancellationToken cancellationToken = default, bool requireArrayResult = false)
    {
        var resultList = new List<JsonElement>();
        var isCatalogQuery = payload.Params.Count > 1 && payload.Params[1]?.ToString() is
            "FNC002_S107_1" or "FNC010_S22_2" or "FNC010_S24" or "FNC002_S08" or "FNC010_S20" or "ASSIGN027" or "FNC019_S12_V3";
        var diagnostics = isCatalogQuery ? new ReportQueryDiagnostics(payload) : null;
        var sessionCancellation = IocHttp.SessionCancellation(session);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, sessionCancellation);
        deadline.CancelAfter(TimeSpan.FromSeconds(20));
        try
        {
            // The deadline above covers both response headers and the response body.
            using var client = IocHttp.CreateClient(session, Timeout.InfiniteTimeSpan);
            client.DefaultRequestHeaders.Add("Cookie", session.CookieString);
            client.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");

            var jsonBody = JsonSerializer.Serialize(payload);
            using var content = new StringContent(jsonBody, Encoding.UTF8, "application/json");

            using var request = new HttpRequestMessage(HttpMethod.Post, session.ApiUrl) { Content = content };
            diagnostics?.Step("sending");
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
            diagnostics?.Step($"headers status={(int)response.StatusCode}");
            IocHttp.EnsureQuerySuccess(response);

            var respText = await response.Content.ReadAsStringAsync(deadline.Token);
            diagnostics?.Step($"body characters={respText.Length}");
            if (respText.Contains("Internal Server Error") || respText.Contains("HTTP Status 500") || respText.Contains("500 Internal Server Error"))
            {
                throw new HttpRequestException(SessionExpiredMessage, null, System.Net.HttpStatusCode.InternalServerError);
            }

            using var doc = JsonDocument.Parse(respText);

            JsonElement rowsElement;
            if (doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("result", out var resProp))
            {
                if (resProp.ValueKind == JsonValueKind.String)
                {
                    var innerJson = resProp.GetString() ?? "[]";
                    using var innerDoc = JsonDocument.Parse(innerJson);
                    rowsElement = innerDoc.RootElement.Clone();
                }
                else
                {
                    rowsElement = resProp.Clone();
                }
            }
            else if (doc.RootElement.ValueKind == JsonValueKind.Array)
            {
                rowsElement = doc.RootElement.Clone();
            }
            else
            {
                if (requireArrayResult)
                    throw new JsonException("IOC không trả về danh sách dữ liệu hợp lệ; không thể coi phản hồi này là dữ liệu trống.");
                diagnostics?.Step("complete rows=0");
                return resultList;
            }

            if (rowsElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var r in rowsElement.EnumerateArray())
                {
                    resultList.Add(r.Clone());
                }
            }
            else if (requireArrayResult)
                throw new JsonException("IOC không trả về danh sách dữ liệu hợp lệ; không thể coi phản hồi này là dữ liệu trống.");

            diagnostics?.Step($"complete rows={resultList.Count}");
            return resultList;
        }
        catch (OperationCanceledException) when (sessionCancellation.IsCancellationRequested)
        {
            diagnostics?.Step("cancelled because session closed");
            throw new IocSessionClosedException(sessionCancellation);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            diagnostics?.Step("cancelled by caller");
            throw;
        }
        catch (OperationCanceledException ex)
        {
            diagnostics?.Step("timeout waiting for response");
            throw new TimeoutException("Quá thời gian chờ phản hồi truy vấn báo cáo.", ex);
        }
        catch (Exception ex)
        {
            diagnostics?.Step($"failed type={ex.GetType().Name}");
            throw;
        }
    }

    internal static string NormalizeIdString(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        var s = raw.Trim();
        if (double.TryParse(s, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var d))
        {
            return ((long)Math.Round(d)).ToString();
        }
        return s;
    }

    internal static string GetFirstNonEmpty(JsonElement elem, params string[] propNames)
    {
        foreach (var name in propNames)
        {
            var val = GetString(elem, name);
            if (!string.IsNullOrWhiteSpace(val) && val != "null")
                return val;
        }
        return string.Empty;
    }

    internal static string GetString(JsonElement elem, string propName, string defaultVal = "")
    {
        if (elem.TryGetProperty(propName, out var prop))
        {
            if (prop.ValueKind == JsonValueKind.String)
                return prop.GetString()?.Trim() ?? defaultVal;
            if (prop.ValueKind == JsonValueKind.Number)
            {
                if (prop.TryGetInt64(out var longVal))
                    return longVal.ToString();
                if (prop.TryGetDouble(out var dblVal))
                    return ((long)Math.Round(dblVal)).ToString();
                return prop.ToString();
            }
        }
        return defaultVal;
    }

    internal static bool IsSessionExpiredResponse(HttpResponseMessage response, string responseText)
    {
        if ((int)response.StatusCode is 401 or 403 or 500)
            return true;

        var responseUrl = response.RequestMessage?.RequestUri?.AbsolutePath ?? string.Empty;
        if (responseUrl.Contains("login", StringComparison.OrdinalIgnoreCase))
            return true;

        var text = responseText.ToLowerInvariant();
        return text.Contains("login.jsp") ||
               text.Contains("j_username") ||
               text.Contains("session expired") ||
               text.Contains("phiên đăng nhập đã hết hạn") ||
               text.Contains("het phien dang nhap") ||
               text.Contains("500 internal server error") ||
               text.Contains("internal server error") ||
               text.Contains("http status 500");
    }
}
