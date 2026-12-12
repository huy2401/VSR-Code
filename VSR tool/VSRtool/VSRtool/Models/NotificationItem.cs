using System;
using System.Text.Json.Serialization;

namespace VSRtool.Models;

public class NotificationItem
{
    [JsonPropertyName("ID")]
    public object? Id { get; set; }

    [JsonPropertyName("MSG_ID")]
    public object? MsgId { get; set; }

    [JsonPropertyName("OBJ_ID")]
    public object? ObjId { get; set; }

    [JsonPropertyName("INPUT_GRANT_ID")]
    public object? InputGrantId { get; set; }

    [JsonPropertyName("FULL_NAME")]
    public string? FullName { get; set; }

    [JsonPropertyName("ORG_NAME")]
    public string? OrgName { get; set; }

    [JsonPropertyName("OBJ_NAME")]
    public string? ObjName { get; set; }

    [JsonPropertyName("ACTION_NAME")]
    public string? ActionName { get; set; }

    [JsonPropertyName("SND_HOUR")]
    public string? SndHour { get; set; }

    [JsonPropertyName("SND_DT")]
    public string? SndDt { get; set; }

    [JsonPropertyName("SND_DT_CP")]
    public string? SndDtCp { get; set; }

    [JsonPropertyName("TIME_NAME")]
    public string? TimeName { get; set; }

    [JsonPropertyName("MSG_STATUS")]
    public object? MsgStatus { get; set; }

    [JsonPropertyName("STATE_ID")]
    public object? StateId { get; set; }

    [JsonPropertyName("OBJ_TYPE")]
    public object? ObjType { get; set; }

    [JsonPropertyName("ACTION")]
    public object? Action { get; set; }

    [JsonPropertyName("USERGROUP_ROLE")]
    public object? UserGroupRole { get; set; }

    public string ObjIdString
    {
        get
        {
            if (ObjId is System.Text.Json.JsonElement je)
            {
                if (je.ValueKind == System.Text.Json.JsonValueKind.Number)
                {
                    if (je.TryGetInt64(out var l)) return l.ToString();
                    if (je.TryGetDouble(out var d)) return ((long)Math.Round(d)).ToString();
                    return je.GetRawText().Split('.')[0].Trim();
                }
                if (je.ValueKind == System.Text.Json.JsonValueKind.String)
                {
                    var s = je.GetString() ?? string.Empty;
                    return s.Contains('.') ? s.Split('.')[0].Trim() : s.Trim();
                }
                return je.ToString().Split('.')[0].Trim();
            }
            if (ObjId is double dVal) return ((long)Math.Round(dVal)).ToString();
            if (ObjId is float fVal) return ((long)Math.Round(fVal)).ToString();
            if (ObjId is decimal decVal) return ((long)Math.Round(decVal)).ToString();
            if (ObjId is long lVal) return lVal.ToString();
            if (ObjId is int iVal) return iVal.ToString();
            var raw = ObjId?.ToString() ?? string.Empty;
            return raw.Contains('.') ? raw.Split('.')[0].Trim() : raw.Trim();
        }
    }

    public string MsgIdString
    {
        get
        {
            if (MsgId is System.Text.Json.JsonElement je)
            {
                if (je.ValueKind == System.Text.Json.JsonValueKind.Number)
                {
                    if (je.TryGetInt64(out var l)) return l.ToString();
                    if (je.TryGetDouble(out var d)) return ((long)Math.Round(d)).ToString();
                    return je.GetRawText().Split('.')[0].Trim();
                }
                if (je.ValueKind == System.Text.Json.JsonValueKind.String)
                {
                    var s = je.GetString() ?? string.Empty;
                    return s.Contains('.') ? s.Split('.')[0].Trim() : s.Trim();
                }
                return je.ToString().Split('.')[0].Trim();
            }
            if (MsgId is double dVal) return ((long)Math.Round(dVal)).ToString();
            if (MsgId is float fVal) return ((long)Math.Round(fVal)).ToString();
            if (MsgId is decimal decVal) return ((long)Math.Round(decVal)).ToString();
            if (MsgId is long lVal) return lVal.ToString();
            if (MsgId is int iVal) return iVal.ToString();
            var raw = MsgId?.ToString() ?? string.Empty;
            return raw.Contains('.') ? raw.Split('.')[0].Trim() : raw.Trim();
        }
    }

    public string IdString
    {
        get
        {
            if (Id is System.Text.Json.JsonElement je)
            {
                if (je.ValueKind == System.Text.Json.JsonValueKind.Number)
                {
                    if (je.TryGetInt64(out var l)) return l.ToString();
                    if (je.TryGetDouble(out var d)) return ((long)Math.Round(d)).ToString();
                    return je.GetRawText().Split('.')[0].Trim();
                }
                if (je.ValueKind == System.Text.Json.JsonValueKind.String)
                {
                    var s = je.GetString() ?? string.Empty;
                    return s.Contains('.') ? s.Split('.')[0].Trim() : s.Trim();
                }
                return je.ToString().Split('.')[0].Trim();
            }
            if (Id is double dVal) return ((long)Math.Round(dVal)).ToString();
            if (Id is float fVal) return ((long)Math.Round(fVal)).ToString();
            if (Id is decimal decVal) return ((long)Math.Round(decVal)).ToString();
            if (Id is long lVal) return lVal.ToString();
            if (Id is int iVal) return iVal.ToString();
            var raw = Id?.ToString() ?? string.Empty;
            return raw.Contains('.') ? raw.Split('.')[0].Trim() : raw.Trim();
        }
    }

    public bool IsUnread
    {
        get
        {
            var raw = MsgStatus?.ToString() ?? string.Empty;
            var s = raw.Contains('.') ? raw.Split('.')[0].Trim() : raw.Trim();
            return s == "1";
        }
    }

    public string StatusDisplay => IsUnread ? "Chưa đọc" : "Đã đọc";

    public string FormattedTime => $"{SndHour} {SndDt}".Trim();

        public long DateSortKey
    {
        get
        {
            try
            {
                if (string.IsNullOrWhiteSpace(SndDt)) return 0;
                var parts = SndDt.Trim().Split('/');
                if (parts.Length != 3) return 0;
                if (!int.TryParse(parts[0], out int d) ||
                    !int.TryParse(parts[1], out int m) ||
                    !int.TryParse(parts[2], out int y)) return 0;

                int hh = 0, mm = 0, ss = 0;
                if (!string.IsNullOrWhiteSpace(SndHour))
                {
                    var timeParts = SndHour.Trim().Split(':');
                    if (timeParts.Length >= 2)
                    {
                        int.TryParse(timeParts[0], out hh);
                        int.TryParse(timeParts[1], out mm);
                        if (timeParts.Length >= 3) int.TryParse(timeParts[2], out ss);
                    }
                }

                long datePart = (long)y * 10000 + m * 100 + d;
                long timePart = (long)hh * 10000 + mm * 100 + ss;
                return datePart * 1000000 + timePart;
            }
            catch
            {
                return 0;
            }
        }
    }

    public bool IsSelected { get; set; } = true;
}

