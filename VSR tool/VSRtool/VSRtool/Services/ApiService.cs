using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using VSRtool.Models;

namespace VSRtool.Services;

public class ApiService
{
    private static readonly HttpClient HttpClient = CreateHttpClient();

    private static HttpClient CreateHttpClient()
    {
        var handler = new SocketsHttpHandler
        {
            UseCookies = false, // Critical: Disables internal cookie container so manual per-session Cookie headers are strictly respected and never cross-pollinated between accounts
            // Recycle connections every 60s to avoid stale TCP connections
            PooledConnectionLifetime = TimeSpan.FromSeconds(60),
            PooledConnectionIdleTimeout = TimeSpan.FromSeconds(30),
            ConnectTimeout = TimeSpan.FromSeconds(15),
            SslOptions = new System.Net.Security.SslClientAuthenticationOptions
            {
                RemoteCertificateValidationCallback = (_, _, _, _) => true
            },
            // Allow HTTP/1.1 keep-alive but limit per-server to avoid flooding
            MaxConnectionsPerServer = 10
        };
        return new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(60)
        };
    }

    #region 1. DYNAMIC API DISCOVERY: REPORTS & ORGANIZATIONS (NO HARDCODING)

    private static bool IsReportName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        var upper = name.ToUpperInvariant();
        return upper.StartsWith("BCSTU") ||
               upper.StartsWith("BCSPV") ||
               upper.StartsWith("CTKTXH") ||
               upper.StartsWith("CT53") ||
               upper.StartsWith("CT57") ||
               upper.StartsWith("CTDB") ||
               upper.StartsWith("NQ66") ||
               upper.StartsWith("NQ59") ||
               upper.StartsWith("NQ68") ||
               upper.StartsWith("NQ72") ||
               upper.StartsWith("NQ79") ||
               upper.StartsWith("NQ80") ||
               upper.StartsWith("DHCP_") ||
               upper.StartsWith("KYBC_") ||
               upper.StartsWith("LV_") ||
               upper.StartsWith("GD_") ||
               upper.Contains("BỘ CHỈ SỐ") ||
               upper.Contains("BỘ CHỈ TIÊU") ||
               upper.Contains("CHỈ TIÊU KTXH") ||
               upper.Contains("CHỈ TIÊU 53") ||
               upper.Contains("CHỈ TIÊU 57") ||
               upper.Contains("NGHỊ QUYẾT") ||
               upper.Contains("DASHBOARD") ||
               upper.Contains("MÔI TRƯỜNG ĐIỆN TỬ");
    }

    private static (string Code, string Name) CleanReportCodeAndName(string rawCode, string rawName)
    {
        var code = (rawCode ?? "").Trim();
        var name = (rawName ?? "").Trim();

        if (string.IsNullOrWhiteSpace(code))
        {
            var sepIdx = name.IndexOf(" - ", StringComparison.Ordinal);
            if (sepIdx > 0)
            {
                code = name.Substring(0, sepIdx).Trim();
                name = name.Substring(sepIdx + 3).Trim();
            }
            else
            {
                code = name;
            }
        }

        // Clean redundant code prefix from start of name
        bool stripped;
        do
        {
            stripped = false;
            name = name.Trim();
            if (!string.IsNullOrWhiteSpace(code) && name.StartsWith(code, StringComparison.OrdinalIgnoreCase))
            {
                var after = name.Substring(code.Length).TrimStart();
                if (after.Length == 0)
                {
                    name = "";
                    stripped = true;
                }
                else if (after.StartsWith("-") || after.StartsWith("–") || after.StartsWith("—") || after.StartsWith(":") || after.StartsWith("_"))
                {
                    name = after.Substring(1).TrimStart();
                    stripped = true;
                }
                else if (name.Length > code.Length && char.IsWhiteSpace(name[code.Length]))
                {
                    name = after;
                    stripped = true;
                }
            }
        } while (stripped && !string.IsNullOrWhiteSpace(name));

        if (string.IsNullOrWhiteSpace(name) || name.Equals(code, StringComparison.OrdinalIgnoreCase))
            name = code;

        return (code, name);
    }

    public async Task<List<ReportItem>> FetchReportsAsync(AuthSession session)
    {
        var reportsMap = new Dictionary<string, ReportItem>(StringComparer.OrdinalIgnoreCase);

        // 1. Fetch from ASSIGN025 (FNC001 Report Tree - primary source of all report templates)
        try
        {
            var pAssign025 = new RestServicePayload
            {
                Func = "ajaxExecuteQueryO",
                Params = new List<object?> { "", "ASSIGN025", null },
                Fcode = "FNC001",
                Uuid = session.Uuid,
                Options = new List<QueryOption>
                {
                    new() { Name = "[0]", Value = "0" },
                    new() { Name = "[1]", Value = "0" },
                    new() { Name = "[2]", Value = "0" },
                    new() { Name = "[3]", Value = "0" },
                    new() { Name = "[4]", Value = "0" },
                    new() { Name = "[5]", Value = "0" },
                    new() { Name = "[6]", Value = "" },
                    new() { Name = "[7]", Value = "" },
                    new() { Name = "[8]", Value = string.IsNullOrWhiteSpace(session.OrgId) ? "3105323" : session.OrgId }
                }
            };

            var elements = await ExecuteQueryAsync(session, pAssign025);
            if (elements != null && elements.Count > 0)
            {
                foreach (var el in elements)
                {
                    var id = NormalizeId(GetString(el, "OBJ_ID", GetString(el, "KEY", GetString(el, "ID"))));
                    var rawName = GetString(el, "TITLE", GetString(el, "OBJ_NAME", GetString(el, "NAME")));
                    var rawCode = GetString(el, "OBJ_CODE", GetString(el, "CODE"));
                    var (code, name) = CleanReportCodeAndName(rawCode, rawName);
                    var submitType = GetString(el, "SUBMIT_TYPE", GetString(el, "PERIOD_TYPE", "2"));
                    var periodType = GetString(el, "PERIOD_TYPE_NAME", "");
                    var isGroup = GetString(el, "IS_GROUP", "0");

                    // Add leaf reports (IS_GROUP != 1)
                    if (!string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(name) && isGroup != "1")
                    {
                        var cat = DetectCategory(string.IsNullOrWhiteSpace(code) ? name : $"{code} - {name}");
                        reportsMap[id] = new ReportItem
                        {
                            ObjId = id,
                            ObjCode = code,
                            ObjName = name,
                            Category = cat,
                            SubmitType = submitType,
                            PeriodTypeName = periodType
                        };
                    }
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error fetching reports from ASSIGN025: {ex.Message}");
        }

        // 2. Fetch reports from FNC001_S01H / FNC001_S01
        try
        {
            var p1 = new RestServicePayload
            {
                Func = "ajaxExecuteQuery",
                Params = new List<object?> { "", "FNC001_S01H", null },
                Fcode = "FNC001",
                Uuid = session.Uuid
            };

            var elements = await ExecuteQueryAsync(session, p1);
            if (elements == null || elements.Count == 0)
            {
                p1.Params = new List<object?> { "", "FNC001_S01", null };
                elements = await ExecuteQueryAsync(session, p1);
            }

            if (elements != null && elements.Count > 0)
            {
                foreach (var el in elements)
                {
                    var id = NormalizeId(GetString(el, "OBJ_ID", GetString(el, "KEY", GetString(el, "ID"))));
                    var rawName = GetString(el, "TITLE", GetString(el, "OBJ_NAME", GetString(el, "NAME")));
                    var rawCode = GetString(el, "OBJ_CODE", GetString(el, "CODE"));
                    var (code, name) = CleanReportCodeAndName(rawCode, rawName);
                    var submitType = GetString(el, "SUBMIT_TYPE", GetString(el, "PERIOD_TYPE", "2"));
                    var periodType = GetString(el, "PERIOD_TYPE_NAME", "");

                    if (!string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(name))
                    {
                        if (!reportsMap.ContainsKey(id))
                        {
                            var cat = DetectCategory(name);
                            reportsMap[id] = new ReportItem
                            {
                                ObjId = id,
                                ObjCode = code,
                                ObjName = name,
                                Category = cat,
                                SubmitType = submitType,
                                PeriodTypeName = periodType
                            };
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error fetching reports from FNC001: {ex.Message}");
        }

        // 3. Fetch from FNC002_S107_1
        try
        {
            var payload = new RestServicePayload
            {
                Func = "ajaxExecuteQueryO",
                Params = new List<object?> { "", "FNC002_S107_1", null },
                Fcode = "FNC002",
                Uuid = session.Uuid,
                Options = new List<QueryOption>
                {
                    new() { Name = "[0]", Value = session.TenantId },
                    new() { Name = "[1]", Value = "-1" },
                    new() { Name = "[2]", Value = "-1" },
                    new() { Name = "[3]", Value = "-1" },
                    new() { Name = "[4]", Value = "-1" },
                    new() { Name = "[5]", Value = ",1," },
                    new() { Name = "[6]", Value = session.TenantId },
                    new() { Name = "[7]", Value = session.OrgId },
                    new() { Name = "[8]", Value = "5" },
                    new() { Name = "[9]", Value = -1 },
                    new() { Name = "[10]", Value = -1 },
                    new() { Name = "[11]", Value = session.OrgId },
                    new() { Name = "[12]", Value = session.TenantId },
                    new() { Name = "[13]", Value = session.UserId },
                    new() { Name = "[14]", Value = session.TenantId },
                    new() { Name = "[15]", Value = session.OrgId },
                    new() { Name = "[16]", Value = session.TenantId },
                    new() { Name = "[17]", Value = session.OrgId },
                    new() { Name = "[18]", Value = session.TenantId },
                    new() { Name = "[19]", Value = session.OrgId },
                    new() { Name = "[20]", Value = ",null," },
                    new() { Name = "[21]", Value = $",{session.UserId}," }
                }
            };

            var elements = await ExecuteQueryAsync(session, payload);
            if (elements != null && elements.Count > 0)
            {
                foreach (var el in elements)
                {
                    var id = NormalizeId(GetString(el, "OBJ_ID"));
                    var rawName = GetString(el, "TITLE");
                    if (string.IsNullOrWhiteSpace(rawName)) rawName = GetString(el, "OBJ_NAME");
                    var rawCode = GetString(el, "OBJ_CODE", GetString(el, "CODE"));
                    var (code, name) = CleanReportCodeAndName(rawCode, rawName);
                    var periodType = GetString(el, "PERIOD_TYPE_NAME");
                    var submitType = GetString(el, "SUBMIT_TYPE", "2");

                    if (!string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(name))
                    {
                        if (!reportsMap.ContainsKey(id))
                        {
                            var cat = DetectCategory(name);
                            reportsMap[id] = new ReportItem
                            {
                                ObjId = id,
                                ObjCode = code,
                                ObjName = name,
                                Category = cat,
                                SubmitType = submitType,
                                PeriodTypeName = periodType
                            };
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error fetching reports from FNC002: {ex.Message}");
        }

        return reportsMap.Values.OrderBy(r => r.Category).ThenBy(r => r.ObjName).ToList();
    }

    public async Task<List<OrgItem>> FetchOrganizationsAsync(AuthSession session)
    {
        var orgsMap = new Dictionary<string, OrgItem>(StringComparer.OrdinalIgnoreCase);

        // 1. Core provincial departments with standard names and IDs from IOC
        var coreOrgs = new List<(string Id, string Name, string Code)>
        {
            ("3105323", "Tỉnh Hà Tĩnh", "000.00.00.H27"),
            ("23299495", "/Tỉnh Hà Tĩnh/Văn phòng Ủy ban nhân dân tỉnh", "VPUBT"),
            ("23301004", "/Tỉnh Hà Tĩnh/Cục Thuế", "CT"),
            ("23299491", "/Tỉnh Hà Tĩnh/Sở Tài chính", "STC"),
            ("23299487", "/Tỉnh Hà Tĩnh/Sở Nội vụ", "SNV"),
            ("23300993", "/Tỉnh Hà Tĩnh/Cục Thống kê", "CTK"),
            ("23299489", "/Tỉnh Hà Tĩnh/Sở Công thương", "SCT"),
            ("23299490", "/Tỉnh Hà Tĩnh/Sở Văn hóa, Thể thao và Du lịch", "SVHTTDL"),
            ("23299494", "/Tỉnh Hà Tĩnh/Sở Nông nghiệp và Phát triển nông thôn", "SNNMT"),
            ("23299485", "/Tỉnh Hà Tĩnh/Sở Y tế", "SYT"),
            ("23300995", "/Tỉnh Hà Tĩnh/Bảo hiểm Xã hội tỉnh", "BHXH"),
            ("23299484", "/Tỉnh Hà Tĩnh/Sở Giáo dục và Đào tạo", "SGDDT"),
            ("23299492", "/Tỉnh Hà Tĩnh/Sở Xây dựng", "SXD"),
            ("23300992", "/Tỉnh Hà Tĩnh/Ban Quản lý Khu kinh tế tỉnh", "BQLKKT"),
            ("23300996", "/Tỉnh Hà Tĩnh/Chi cục Hải quan Khu vực XI", "CCHQ"),
            ("23299488", "/Tỉnh Hà Tĩnh/Sở Tư pháp", "STP"),
            ("23308700", "/Tỉnh Hà Tĩnh/Công an tỉnh", "CAT"),
            ("23300998", "/Tỉnh Hà Tĩnh/Bộ Chỉ huy Quân sự tỉnh", "BCHQS"),
            ("23300999", "/Tỉnh Hà Tĩnh/Sở Khoa học và Công nghệ", "SKHCN"),
            ("23308725", "/Tỉnh Hà Tĩnh/Tỉnh ủy", "TU"),
            ("23308726", "/Tỉnh Hà Tĩnh/MTTQ", "MTTQ"),
            ("23308727", "/Tỉnh Hà Tĩnh/HĐND", "HDND"),
            ("23299486", "/Tỉnh Hà Tĩnh/Thanh tra tỉnh", "TTT"),
            ("23299496", "/Tỉnh Hà Tĩnh/Sở Ngoại vụ", "SNgV"),
            ("23299500", "/Tỉnh Hà Tĩnh/Sở Lao động - Thương binh và Xã hội", "SLDTBXH"),
            ("23299501", "/Tỉnh Hà Tĩnh/Sở Giao thông vận tải", "SGTVT")
        };

        foreach (var (cId, cName, cCode) in coreOrgs)
        {
            orgsMap[cId] = new OrgItem
            {
                OrgId = cId,
                OrgName = cName,
                OrgCode = cCode
            };
        }

        // 2. Fetch from FNC001_S17 (cboOrg - assigning / managed organizations)
        try
        {
            var pS17 = new RestServicePayload
            {
                Func = "ajaxExecuteQuery",
                Params = new List<object?> { "", "FNC001_S17", null },
                Fcode = "FNC001",
                Uuid = session.Uuid,
                Options = new List<QueryOption>
                {
                    new() { Name = "[0]", Value = string.IsNullOrWhiteSpace(session.UserId) ? session.OrgId : session.UserId }
                }
            };

            var elements = await ExecuteQueryAsync(session, pS17);
            if (elements != null && elements.Count > 0)
            {
                foreach (var el in elements)
                {
                    string id = "";
                    string name = "";
                    string code = "";

                    if (el.ValueKind == JsonValueKind.Array && el.GetArrayLength() >= 2)
                    {
                        var el0 = el[0];
                        var el1 = el[1];
                        id = NormalizeId(el0.ValueKind == JsonValueKind.String ? el0.GetString() ?? "" : el0.ToString());
                        name = el1.ValueKind == JsonValueKind.String ? el1.GetString() ?? "" : el1.ToString();
                    }
                    else if (el.ValueKind == JsonValueKind.Object)
                    {
                        id = NormalizeId(GetString(el, "ORG_ID", GetString(el, "KEY", GetString(el, "ID"))));
                        name = GetString(el, "ORG_NAME", GetString(el, "TITLE", GetString(el, "NAME")));
                        code = GetString(el, "ORG_CODE", GetString(el, "CODE"));
                    }

                    if (!string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(name) && !IsReportName(name))
                    {
                        if (orgsMap.TryGetValue(id, out var existing))
                        {
                            if (!string.IsNullOrWhiteSpace(name)) existing.OrgName = name;
                            if (!string.IsNullOrWhiteSpace(code)) existing.OrgCode = code;
                        }
                        else
                        {
                            orgsMap[id] = new OrgItem { OrgId = id, OrgName = name, OrgCode = code };
                        }
                    }
                }
            }
        }
        catch { }

        // 5. Fetch from FNC002_S01 (all organizations in province tree)
        try
        {
            var pS01 = new RestServicePayload
            {
                Func = "ajaxExecuteQueryO",
                Params = new List<object?> { "", "FNC002_S01", null },
                Fcode = "FNC002",
                Uuid = session.Uuid,
                Options = new List<QueryOption>
                {
                    new() { Name = "[0]", Value = session.TenantId }
                }
            };

            var elements = await ExecuteQueryAsync(session, pS01);
            if (elements != null && elements.Count > 0)
            {
                foreach (var el in elements)
                {
                    var id = NormalizeId(GetString(el, "ORG_ID", GetString(el, "KEY", GetString(el, "ID"))));
                    var name = GetString(el, "ORG_NAME", GetString(el, "TITLE", GetString(el, "NAME")));
                    var code = GetString(el, "ORG_CODE", GetString(el, "CODE"));

                    if (!string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(name) && !IsReportName(name))
                    {
                        if (orgsMap.TryGetValue(id, out var existing))
                        {
                            if (!string.IsNullOrWhiteSpace(name)) existing.OrgName = name;
                            if (!string.IsNullOrWhiteSpace(code)) existing.OrgCode = code;
                        }
                        else
                        {
                            orgsMap[id] = new OrgItem { OrgId = id, OrgName = name, OrgCode = code };
                        }
                    }
                }
            }
        }
        catch { }

        // 6. Fetch from SYS002_S01
        try
        {
            var payload = new RestServicePayload
            {
                Func = "ajaxExecuteQueryO",
                Params = new List<object?> { "", "SYS002_S01", null },
                Fcode = "SYS002",
                Uuid = session.Uuid,
                Options = new List<QueryOption>
                {
                    new() { Name = "[0]", Value = session.TenantId }
                }
            };

            var elements = await ExecuteQueryAsync(session, payload);
            if (elements != null && elements.Count > 0)
            {
                foreach (var el in elements)
                {
                    var id = NormalizeId(GetString(el, "ORG_ID", GetString(el, "KEY", GetString(el, "ID"))));
                    var name = GetString(el, "ORG_NAME", GetString(el, "TITLE", GetString(el, "NAME")));
                    var code = GetString(el, "ORG_CODE", GetString(el, "CODE"));

                    if (!string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(name) && !IsReportName(name))
                    {
                        if (orgsMap.TryGetValue(id, out var existing))
                        {
                            if (!string.IsNullOrWhiteSpace(name)) existing.OrgName = name;
                            if (!string.IsNullOrWhiteSpace(code)) existing.OrgCode = code;
                        }
                        else
                        {
                            orgsMap[id] = new OrgItem { OrgId = id, OrgName = name, OrgCode = code };
                        }
                    }
                }
            }
        }
        catch { }

        // 7. Fetch from ADM037_S01 / ADM037_S02
        try
        {
            var pAdm = new RestServicePayload
            {
                Func = "ajaxExecuteQueryO",
                Params = new List<object?> { "", "ADM037_S02", null },
                Fcode = "FNC001",
                Uuid = session.Uuid,
                Options = new List<QueryOption>
                {
                    new() { Name = "[0]", Value = session.TenantId }
                }
            };

            var elements = await ExecuteQueryAsync(session, pAdm);
            if (elements != null && elements.Count > 0)
            {
                foreach (var el in elements)
                {
                    var id = NormalizeId(GetString(el, "ORG_ID", GetString(el, "KEY", GetString(el, "ID"))));
                    var name = GetString(el, "ORG_NAME", GetString(el, "TITLE", GetString(el, "NAME")));
                    var code = GetString(el, "ORG_CODE", GetString(el, "CODE"));

                    if (!string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(name) && !IsReportName(name))
                    {
                        if (!orgsMap.ContainsKey(id))
                        {
                            orgsMap[id] = new OrgItem { OrgId = id, OrgName = name, OrgCode = code };
                        }
                    }
                }
            }
        }
        catch { }

        var userOrgId = session?.OrgId?.Trim() ?? "";

        OrgItem? userOrg = null;
        if (!string.IsNullOrEmpty(userOrgId) && orgsMap.TryGetValue(userOrgId, out var directOrg))
        {
            userOrg = directOrg;
        }
        else if (!string.IsNullOrEmpty(userOrgId))
        {
            userOrg = orgsMap.Values.FirstOrDefault(o => string.Equals(o.OrgId, userOrgId, StringComparison.OrdinalIgnoreCase));
        }

        if (userOrg == null)
        {
            userOrg = orgsMap.Values.FirstOrDefault(o => o.OrgName.Equals("Tỉnh Hà Tĩnh", StringComparison.OrdinalIgnoreCase) || o.OrgId == "3105323")
                      ?? orgsMap.Values.FirstOrDefault(o => o.OrgName.Equals("/Tỉnh Hà Tĩnh", StringComparison.OrdinalIgnoreCase));
        }

        var otherOrgs = orgsMap.Values
            .Where(o => userOrg == null || !string.Equals(o.OrgId, userOrg.OrgId, StringComparison.OrdinalIgnoreCase))
            .OrderBy(o => o.OrgName.TrimStart('/', ' '))
            .ToList();

        var result = new List<OrgItem>();
        if (userOrg != null)
        {
            result.Add(userOrg);
        }
        result.AddRange(otherOrgs);

        return result;
    }

    public Task<List<OrgItem>> FetchOrganizationsForReportAsync(AuthSession session, string objId)
    {
        var targetOrgId = string.IsNullOrWhiteSpace(session.OrgId) ? "3105323" : session.OrgId;
        return FetchOrganizationsForReportCoreAsync(session, objId, targetOrgId, false, CancellationToken.None);
    }

    public virtual Task<List<OrgItem>> FetchOrganizationsForReportAsync(
        AuthSession session, string objId, string assignOrgId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(assignOrgId))
            throw new ArgumentException("Chưa chọn đơn vị giao báo cáo.", nameof(assignOrgId));

        return FetchOrganizationsForReportCoreAsync(session, objId, NormalizeId(assignOrgId), true, cancellationToken);
    }

    private async Task<List<OrgItem>> FetchOrganizationsForReportCoreAsync(
        AuthSession session, string objId, string targetOrgId, bool requireValidResponse, CancellationToken cancellationToken)
    {
        var orgsMap = new Dictionary<string, OrgItem>(StringComparer.OrdinalIgnoreCase);
        var orgTypes = new[] { "0", "1", "2", "3", "4", "5", "-1" };

        foreach (var ot in orgTypes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var pS19 = new RestServicePayload
                {
                    Func = "ajaxExecuteQueryO",
                    Params = new List<object?> { "", "FNC001_S19", null },
                    Fcode = "FNC001",
                    Uuid = session.Uuid,
                    Options = new List<QueryOption>
                    {
                        new() { Name = "[0]", Value = targetOrgId },
                        new() { Name = "[1]", Value = ot },
                        new() { Name = "[2]", Value = ot },
                        new() { Name = "[3]", Value = string.IsNullOrWhiteSpace(objId) ? "0" : objId },
                        new() { Name = "[4]", Value = "0" },
                        new() { Name = "[5]", Value = session.TenantId }
                    }
                };

                var elements = await ExecuteQueryAsync(session, pS19, cancellationToken, requireValidResponse);
                if (elements != null && elements.Count > 0)
                {
                    foreach (var el in elements)
                    {
                        if (el.ValueKind != JsonValueKind.Object) continue;
                        var id = NormalizeId(GetString(el, "ORG_ID", GetString(el, "KEY", GetString(el, "ID"))));
                        var name = GetString(el, "ORG_NAME", GetString(el, "TITLE", GetString(el, "NAME")));
                        var code = GetString(el, "ORG_CODE", GetString(el, "CODE"));
                        var isSend = GetString(el, "IS_SEND", "0");

                        if (!string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(name) && !IsReportName(name))
                        {
                            if (!orgsMap.TryGetValue(id, out var existing))
                            {
                                orgsMap[id] = new OrgItem
                                {
                                    OrgId = id,
                                    OrgName = name,
                                    OrgCode = code,
                                    IsSelected = isSend == "1"
                                };
                            }
                            else if (isSend == "1")
                            {
                                existing.IsSelected = true;
                            }
                        }
                    }
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception) when (!requireValidResponse) { }
        }

        return orgsMap.Values.OrderBy(o => o.OrgName).ToList();
    }

    #endregion

    #region 2. TAB 1: BATCH REPORT ASSIGNMENT (GIAO BÁO CÁO)

    public async Task<(int Total, int Success, int Failed)> AssignReportsBatchAsync(
        AuthSession session,
        string objId,
        string reportTypeId, // 1: Nhập liệu, 3: Tổng hợp cha con
        string assignOrgId,
        List<string> recipientOrgIds,
        string periodType,
        string periodId,
        bool isAuto,
        string openTime,
        string closeTime,
        Dictionary<string, object> rangeParams,
        Action<string> logCallback,
        bool isSendNotification = false,
        CancellationToken cancellationToken = default)
    {
        int total = 0;
        int success = 0;

        var sendVal = isSendNotification ? "1" : "0";
        var orgList = recipientOrgIds.Select(id => new { KEY = id, IS_SEND = sendVal }).ToList();
        var isAutoStr = isAuto ? "1" : "0";

        var periodPayloads = GeneratePeriodPayloads(periodType, periodId, rangeParams);
        if (periodPayloads.Count == 0)
        {
            logCallback("⚠️ Không có chu kỳ nào phù hợp để giao báo cáo.");
            return (0, 0, 0);
        }

        logCallback($"▶ Bắt đầu giao {periodPayloads.Count} chu kỳ cho {orgList.Count} đơn vị nhận...");

        var userId = string.IsNullOrWhiteSpace(session.UserId) ? "221849" : session.UserId;

        foreach (var p in periodPayloads)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                logCallback("⛔ Tiến trình đã bị hủy bởi người dùng.");
                break;
            }

            var innerParams = new Dictionary<string, object>
            {
                ["SHOW_TIME"] = "0",
                ["ORG"] = orgList,
                ["OBJ_ID"] = new List<object> { new { OBJ_ID = objId } },
                ["ASSIGN_ORG"] = assignOrgId,
                ["TENANT_ID"] = session.TenantId,
                ["START_DATE"] = openTime,
                ["END_DATE"] = closeTime,
                ["PERIOD_ID"] = periodId,
                ["IS_AUTO"] = isAutoStr,
                ["ASSIGN_CHILD"] = "0",
                ["INPUT_FR"] = p.InputFr,
                ["INPUT_TO"] = p.InputTo,
                ["TIME_FR"] = p.TimeFr,
                ["TIME_TO"] = p.TimeTo,
                ["TIME_ID"] = p.TimeId,
                ["TIME_NAME"] = p.TimeName
            };

            var innerJson = JsonSerializer.Serialize(innerParams) + $"${userId}${reportTypeId}";

            var payload = new RestServicePayload
            {
                Func = "ajaxCALL_SP_S",
                Params = new List<object?> { "FNC001_P15H", innerJson },
                Fcode = "FNC001",
                Uuid = session.Uuid
            };

            logCallback($"Đang gửi API cho {p.DisplayLabel} (TIME_ID={p.TimeId})...");

            try
            {
                var resp = await PostRestAsync(session, payload);
                total++;
                if (resp.IsSuccess)
                {
                    logCallback($"  ✅ Thành công: {p.DisplayLabel}");
                    success++;
                }
                else
                {
                    logCallback($"  ❌ Thất bại: {p.DisplayLabel} (Lỗi: {resp.RawResponse})");
                }
            }
            catch (Exception ex)
            {
                total++;
                logCallback($"  ❌ Lỗi kết nối: {p.DisplayLabel} ({ex.Message})");
            }
        }

        logCallback($"🏁 Hoàn tất: Gửi {total}, Thành công {success}, Thất bại {total - success}.");
        return (total, success, total - success);
    }

    private class PeriodPayloadInfo
    {
        public string DisplayLabel { get; set; } = string.Empty;
        public string TimeId { get; set; } = string.Empty;
        public string TimeName { get; set; } = string.Empty;
        public string TimeFr { get; set; } = string.Empty;
        public string TimeTo { get; set; } = string.Empty;
        public string InputFr { get; set; } = string.Empty;
        public string InputTo { get; set; } = string.Empty;
    }

    private static List<PeriodPayloadInfo> GeneratePeriodPayloads(string periodType, string periodId, Dictionary<string, object> rangeParams)
    {
        var result = new List<PeriodPayloadInfo>();

        switch (periodType)
        {
            case "Báo cáo ngày":
                {
                    var from = (DateTime)rangeParams["DateFrom"];
                    var to = (DateTime)rangeParams["DateTo"];
                    for (var dt = from.Date; dt <= to.Date; dt = dt.AddDays(1))
                    {
                        var str = dt.ToString("dd/MM/yyyy");
                        var timeId = dt.ToString("yyyyMMdd");
                        result.Add(new PeriodPayloadInfo
                        {
                            DisplayLabel = $"Ngày {str}",
                            TimeId = timeId,
                            TimeName = str,
                            TimeFr = str,
                            TimeTo = str,
                            InputFr = str,
                            InputTo = str
                        });
                    }
                    break;
                }

            case "Báo cáo tuần":
                {
                    var year = Convert.ToInt32(rangeParams["WeekYear"]);
                    var fromW = Convert.ToInt32(rangeParams["WeekFrom"]);
                    var toW = Convert.ToInt32(rangeParams["WeekTo"]);

                    var jan1 = new DateTime(year, 1, 1);
                    var shift = ((int)jan1.DayOfWeek + 1) % 7;
                    var startOfWeek1 = jan1.AddDays(-shift);

                    for (var w = fromW; w <= toW; w++)
                    {
                        var timeFrDate = startOfWeek1.AddDays((w - 1) * 7);
                        var timeToDate = timeFrDate.AddDays(6);
                        var inputFrDate = timeFrDate.AddDays(1);
                        var inputToDate = timeFrDate.AddDays(7);

                        result.Add(new PeriodPayloadInfo
                        {
                            DisplayLabel = $"Tuần {w:D2}/{year}",
                            TimeId = $"{year}{w:D3}",
                            TimeName = $"\n                    Tuần {w:D2} năm {year}\n                 ",
                            TimeFr = timeFrDate.ToString("dd/MM/yyyy"),
                            TimeTo = timeToDate.ToString("dd/MM/yyyy"),
                            InputFr = inputFrDate.ToString("dd/MM/yyyy"),
                            InputTo = inputToDate.ToString("dd/MM/yyyy")
                        });
                    }
                    break;
                }

            case "Báo cáo tháng":
                {
                    var year = Convert.ToInt32(rangeParams["MonthYear"]);
                    var fromM = Convert.ToInt32(rangeParams["MonthFrom"]);
                    var toM = Convert.ToInt32(rangeParams["MonthTo"]);

                    for (var m = fromM; m <= toM; m++)
                    {
                        var lastDay = DateTime.DaysInMonth(year, m);
                        result.Add(new PeriodPayloadInfo
                        {
                            DisplayLabel = $"Tháng {m:D2}/{year}",
                            TimeId = $"{year}{m:D2}",
                            TimeName = $"Tháng {m:D2}/{year}",
                            TimeFr = $"01/{m:D2}/{year}",
                            TimeTo = $"{lastDay:D2}/{m:D2}/{year}",
                            InputFr = $"1/{m}/{year}",
                            InputTo = $"{lastDay:D2}/{m:D2}/{year}"
                        });
                    }
                    break;
                }

            case "Báo cáo quý":
                {
                    var year = Convert.ToInt32(rangeParams["QuarterYear"]);
                    var fromQ = Convert.ToInt32(rangeParams["QuarterFrom"]);
                    var toQ = Convert.ToInt32(rangeParams["QuarterTo"]);

                    for (var q = fromQ; q <= toQ; q++)
                    {
                        string sDm = "01/01", eDm = "31/03";
                        if (q == 2) { sDm = "01/04"; eDm = "30/06"; }
                        else if (q == 3) { sDm = "01/07"; eDm = "30/09"; }
                        else if (q == 4) { sDm = "01/10"; eDm = "31/12"; }

                        result.Add(new PeriodPayloadInfo
                        {
                            DisplayLabel = $"Quý {q}/{year}",
                            TimeId = $"{year}{q}",
                            TimeName = $"Quý {q}/{year}",
                            TimeFr = $"{sDm}/{year}",
                            TimeTo = $"{eDm}/{year}",
                            InputFr = $"{sDm}/{year}",
                            InputTo = $"{eDm}/{year}"
                        });
                    }
                    break;
                }

            case "Báo cáo 6 tháng":
                {
                    var year = Convert.ToInt32(rangeParams["HalfYearYear"]);
                    var periodSelection = rangeParams["HalfYearPeriod"].ToString();

                    var periods = new List<string>();
                    if (periodSelection == "6 tháng đầu năm") periods.Add("06");
                    else if (periodSelection == "6 tháng cuối năm") periods.Add("12");
                    else { periods.Add("06"); periods.Add("12"); }

                    foreach (var h in periods)
                    {
                        if (h == "06")
                        {
                            result.Add(new PeriodPayloadInfo
                            {
                                DisplayLabel = $"6 tháng đầu năm {year}",
                                TimeId = $"{year}06",
                                TimeName = $"6 tháng đầu năm {year}",
                                TimeFr = $"01/06/{year}",
                                TimeTo = $"30/06/{year}",
                                InputFr = $"01/01/{year}",
                                InputTo = $"30/06/{year}"
                            });
                        }
                        else
                        {
                            result.Add(new PeriodPayloadInfo
                            {
                                DisplayLabel = $"6 tháng cuối năm {year}",
                                TimeId = $"{year}12",
                                TimeName = $"6 tháng cuối năm {year}",
                                TimeFr = $"01/12/{year}",
                                TimeTo = $"31/12/{year}",
                                InputFr = $"01/07/{year}",
                                InputTo = $"31/12/{year}"
                            });
                        }
                    }
                    break;
                }

            case "Báo cáo năm":
                {
                    var fromY = Convert.ToInt32(rangeParams["YearFrom"]);
                    var toY = Convert.ToInt32(rangeParams["YearTo"]);

                    for (var y = fromY; y <= toY; y++)
                    {
                        result.Add(new PeriodPayloadInfo
                        {
                            DisplayLabel = $"Năm {y}",
                            TimeId = $"{y}",
                            TimeName = $"Năm {y}",
                            TimeFr = $"01/01/{y}",
                            TimeTo = $"31/12/{y}",
                            InputFr = $"1/1/{y}",
                            InputTo = $"31/12/{y}"
                        });
                    }
                    break;
                }

            case "9 Tháng":
            case "9 tháng":
                {
                    var fromY = rangeParams.ContainsKey("YearFrom") ? Convert.ToInt32(rangeParams["YearFrom"]) :
                               rangeParams.ContainsKey("QuarterYear") ? Convert.ToInt32(rangeParams["QuarterYear"]) : DateTime.Now.Year;
                    var toY = rangeParams.ContainsKey("YearTo") ? Convert.ToInt32(rangeParams["YearTo"]) : fromY;

                    for (var y = fromY; y <= toY; y++)
                    {
                        result.Add(new PeriodPayloadInfo
                        {
                            DisplayLabel = $"9 tháng năm {y}",
                            TimeId = $"{y}0009",
                            TimeName = $"9 tháng năm {y}",
                            TimeFr = $"01/01/{y}",
                            TimeTo = $"30/09/{y}",
                            InputFr = $"01/01/{y}",
                            InputTo = $"30/09/{y}"
                        });
                    }
                    break;
                }

            case "2 Tháng":
            case "2 tháng":
                {
                    var year = Convert.ToInt32(rangeParams["MonthYear"]);
                    var fromM = Convert.ToInt32(rangeParams["MonthFrom"]);
                    var toM = Convert.ToInt32(rangeParams["MonthTo"]);

                    for (var m = fromM; m <= toM; m++)
                    {
                        var lastDay = DateTime.DaysInMonth(year, m);
                        result.Add(new PeriodPayloadInfo
                        {
                            DisplayLabel = $"2 Tháng ({m:D2}/{year})",
                            TimeId = $"{year}{m:D2}",
                            TimeName = $"2 Tháng ({m:D2}/{year})",
                            TimeFr = $"01/01/{year}",
                            TimeTo = $"{lastDay:D2}/{m:D2}/{year}",
                            InputFr = $"1/{m}/{year}",
                            InputTo = $"{lastDay:D2}/{m:D2}/{year}"
                        });
                    }
                    break;
                }

            case "Đột xuất":
                {
                    var from = (DateTime)rangeParams["DateFrom"];
                    var to = (DateTime)rangeParams["DateTo"];
                    for (var dt = from.Date; dt <= to.Date; dt = dt.AddDays(1))
                    {
                        var str = dt.ToString("dd/MM/yyyy");
                        var timeId = dt.ToString("yyyyMMdd");
                        result.Add(new PeriodPayloadInfo
                        {
                            DisplayLabel = $"Đột xuất {str}",
                            TimeId = timeId,
                            TimeName = $"Đột xuất ngày {str}",
                            TimeFr = str,
                            TimeTo = str,
                            InputFr = str,
                            InputTo = str
                        });
                    }
                    break;
                }
        }

        return result;
    }

    #endregion

    #region 3. TAB 2: REVOKE / DELETE ASSIGNED REPORTS (THU HỒI BÁO CÁO)

        public async Task<(int Total, int Success, int Failed)> RevokeReportsBatchAsync(
        AuthSession session,
        string objId,
        string assignOrgId,
        List<string> targetOrgIds,
        string periodType,
        string periodId,
        Dictionary<string, object> rangeParams,
        Action<string> logCallback,
        CancellationToken cancellationToken = default)
    {
        var periods = GeneratePeriodPayloads(periodType, periodId, rangeParams);
        if (periods.Count == 0)
        {
            logCallback("⚠️ Không có chu kỳ nào phù hợp để thu hồi báo cáo.");
            return (0, 0, 0);
        }

        int totalSent = 0;
        int totalSuccess = 0;

        logCallback($"🚀 Bắt đầu kiểm tra thu hồi báo cáo đã giao cho {periods.Count} chu kỳ (Cơ chế thích ứng chống nghẽn mạng)...");

        foreach (var p in periods)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                logCallback("🛑 Tiến trình đã bị hủy.");
                break;
            }

            logCallback($"Đang truy vấn danh sách đã giao: {p.DisplayLabel} (TIME_ID={p.TimeId})...");

            var assignedRows = await QueryAssignedReportsAsync(session, objId, assignOrgId, periodId, p.TimeId);
            if (assignedRows == null || assignedRows.Count == 0)
            {
                logCallback($"  ℹ️ Không tìm thấy bản ghi nào đã giao cho {p.DisplayLabel}.");
                continue;
            }

            var matchingRecords = new List<Dictionary<string, string>>();
            foreach (var row in assignedRows)
            {
                var rowOrgId = NormalizeId(GetString(row, "ORG_ID", GetString(row, "org_id", GetString(row, "KEY"))));
                var inputGrantId = NormalizeId(GetString(row, "INPUT_GRANT_ID", GetString(row, "ID", GetString(row, "id"))));
                var rowObjId = NormalizeId(GetString(row, "OBJ_ID", objId));
                var rowTimeId = NormalizeId(GetString(row, "TIME_ID", p.TimeId));
                var startDate = GetString(row, "START_DATE1", GetString(row, "START_DATE", GetString(row, "start_date", "")));
                var endDate = GetString(row, "END_DATE1", GetString(row, "END_DATE", GetString(row, "end_date", "")));
                var showTime = GetString(row, "SHOW_TIME", GetString(row, "show_time", "0"));
                var objType = GetString(row, "OBJ_TYPE", GetString(row, "obj_type", "1"));
                var orObjectOrgId = GetString(row, "OR_OBJECT_ORG_ID", GetString(row, "or_object_org_id", ""));
                var stateId = GetString(row, "STATE_ID", GetString(row, "state_id", "0"));

                if (!string.IsNullOrWhiteSpace(rowOrgId) && !string.IsNullOrWhiteSpace(inputGrantId))
                {
                    if (targetOrgIds.Count == 0 || targetOrgIds.Contains(rowOrgId))
                    {
                        matchingRecords.Add(new Dictionary<string, string>
                        {
                            ["org_id"] = rowOrgId,
                            ["time_id"] = string.IsNullOrWhiteSpace(rowTimeId) ? p.TimeId : rowTimeId,
                            ["input_grant_id"] = inputGrantId,
                            ["obj_id"] = string.IsNullOrWhiteSpace(rowObjId) ? objId : rowObjId,
                            ["start_date"] = startDate,
                            ["end_date"] = endDate,
                            ["show_time"] = showTime,
                            ["obj_type"] = objType,
                            ["or_object_org_id"] = orObjectOrgId,
                            ["state_id"] = stateId
                        });
                    }
                }
            }

            if (matchingRecords.Count == 0)
            {
                logCallback($"  ℹ️ Không có bản ghi khớp với đơn vị nhận đã chọn trong {p.DisplayLabel}.");
                continue;
            }

            logCallback($"  -> Tìm thấy {matchingRecords.Count} bản ghi cần thu hồi trong {p.DisplayLabel}. Đang thực hiện theo lô chống nghẽn mạng...");

            // Gom nhóm theo TIME_ID để truyền đúng kỳ vào Stored Procedure FNC019_P01
            var timeGroups = matchingRecords.GroupBy(r => r["time_id"]);
            foreach (var group in timeGroups)
            {
                if (cancellationToken.IsCancellationRequested) break;

                var groupTimeId = group.Key;
                var recordsInGroup = group.ToList();
                
                // CẢI TIẾN 1: Giảm chunkSize từ 50 xuống 10 (Payload siêu nhẹ < 2KB, phản hồi < 100ms, không nghẽn mạng)
                const int chunkSize = 10;

                for (int i = 0; i < recordsInGroup.Count; i += chunkSize)
                {
                    if (cancellationToken.IsCancellationRequested) break;

                    var chunk = recordsInGroup.Skip(i).Take(chunkSize).ToList();
                    var chunkResult = await ExecuteRevokeChunkAsync(session, groupTimeId, chunk, logCallback, cancellationToken);

                    totalSent += chunk.Count;
                    totalSuccess += chunkResult.SuccessCount;
                }
            }
        }

        // CẢI TIẾN 4: VÒNG QUÉT VÉT TỰ ĐỘNG (AUTO-SWEEP VERIFICATION LOOP)
        // Kiểm tra lại trên máy chủ xem có đơn vị nào bị sót do rớt gói tin lúc nghẽn mạng không
        if (!cancellationToken.IsCancellationRequested && totalSent > 0)
        {
            logCallback("🔍 Đang chạy vòng quét vét tự động (Auto-Sweep) để rà soát các bản ghi có thể bị sót do mạng nghẽn...");
            int sweptCount = 0;
            foreach (var p in periods)
            {
                if (cancellationToken.IsCancellationRequested) break;

                var checkRows = await QueryAssignedReportsAsync(session, objId, assignOrgId, periodId, p.TimeId);
                if (checkRows != null && checkRows.Count > 0)
                {
                    var leftover = new List<Dictionary<string, string>>();
                    foreach (var row in checkRows)
                    {
                        var rowOrgId = NormalizeId(GetString(row, "ORG_ID", GetString(row, "org_id", GetString(row, "KEY"))));
                        var inputGrantId = NormalizeId(GetString(row, "INPUT_GRANT_ID", GetString(row, "ID", GetString(row, "id"))));
                        var rowObjId = NormalizeId(GetString(row, "OBJ_ID", objId));
                        var rowTimeId = NormalizeId(GetString(row, "TIME_ID", p.TimeId));
                        var startDate = GetString(row, "START_DATE1", GetString(row, "START_DATE", GetString(row, "start_date", "")));
                        var endDate = GetString(row, "END_DATE1", GetString(row, "END_DATE", GetString(row, "end_date", "")));
                        var showTime = GetString(row, "SHOW_TIME", GetString(row, "show_time", "0"));
                        var objType = GetString(row, "OBJ_TYPE", GetString(row, "obj_type", "1"));
                        var orObjectOrgId = GetString(row, "OR_OBJECT_ORG_ID", GetString(row, "or_object_org_id", ""));
                        var stateId = GetString(row, "STATE_ID", GetString(row, "state_id", "0"));

                        if (!string.IsNullOrWhiteSpace(rowOrgId) && !string.IsNullOrWhiteSpace(inputGrantId))
                        {
                            if (targetOrgIds.Count == 0 || targetOrgIds.Contains(rowOrgId))
                            {
                                leftover.Add(new Dictionary<string, string>
                                {
                                    ["org_id"] = rowOrgId,
                                    ["time_id"] = string.IsNullOrWhiteSpace(rowTimeId) ? p.TimeId : rowTimeId,
                                    ["input_grant_id"] = inputGrantId,
                                    ["obj_id"] = string.IsNullOrWhiteSpace(rowObjId) ? objId : rowObjId,
                                    ["start_date"] = startDate,
                                    ["end_date"] = endDate,
                                    ["show_time"] = showTime,
                                    ["obj_type"] = objType,
                                    ["or_object_org_id"] = orObjectOrgId,
                                    ["state_id"] = stateId
                                });
                            }
                        }
                    }

                    if (leftover.Count > 0)
                    {
                        logCallback($"  ⚠️ Phát hiện {leftover.Count} bản ghi sót trong {p.DisplayLabel} do mạng chập chờn. Đang quét xóa vét từng bản ghi (1-by-1)...");
                        var leftoverGroups = leftover.GroupBy(r => r["time_id"]);
                        foreach (var lg in leftoverGroups)
                        {
                            var gTime = lg.Key;
                            foreach (var singleRec in lg)
                            {
                                if (cancellationToken.IsCancellationRequested) break;
                                var res = await ExecuteRevokeChunkAsync(session, gTime, new List<Dictionary<string, string>> { singleRec }, logCallback, cancellationToken);
                                if (res.SuccessCount > 0)
                                {
                                    sweptCount++;
                                    totalSuccess++;
                                }
                            }
                        }
                    }
                }
            }
            if (sweptCount > 0)
            {
                logCallback($"  ✅ Đã quét xóa vét thành công thêm {sweptCount} bản ghi bị sót do nghẽn mạng.");
            }
            else
            {
                logCallback("  ✅ Quét vét hoàn tất: Không còn bản ghi phân công nào bị sót.");
            }
        }

        var actualSuccess = Math.Min(totalSent, totalSuccess);
        var failedCount = Math.Max(0, totalSent - actualSuccess);
        logCallback($"🏁 Hoàn tất thu hồi: Yêu cầu {totalSent}, Thành công {actualSuccess}, Thất bại {failedCount}.");

        // HẬU KIỂM TỔNG QUAN BẰNG INT007_S05:
        // Tự động hậu kiểm và xóa các bản ghi bị nghẽn mạng nhân lúc vẫn còn INPUT_GRANT
        if (totalSent > 0 || totalSuccess > 0)
        {
            logCallback("🔍 Đang tiến hành hậu kiểm tổng số liệu toàn biểu mẫu (INT007_S05)...");
            var remainingDataCount = await CheckReportDataCountAsync(session, objId);
            if (remainingDataCount == 0)
            {
                logCallback("  ✨ [HẬU KIỂM HOÀN TẤT] Bảng REPORT_DATA sạch 100% (0 bản ghi tồn đọng trên toàn hệ thống). Biểu mẫu đã sẵn sàng Hủy kích hoạt trên IOC!");
            }
            else if (remainingDataCount > 0)
            {
                logCallback($"  ⚠️ [CẢNH BÁO HẬU KIỂM] Phát hiện vẫn còn {remainingDataCount} bản ghi số liệu tồn đọng trong REPORT_DATA gắn với OBJ_ID={objId}!");
                logCallback("  ℹ️ (Các bản ghi này có thể là các chu kỳ khác chưa được thu hồi hoặc dữ liệu mồ côi do phiên xóa trên web trước đó bị nghẽn mạng).");
            }
            else
            {
                logCallback("  ℹ️ Không thể truy vấn số lượng bản ghi tồn đọng qua INT007_S05.");
            }
        }

        return (totalSent, actualSuccess, failedCount);
    }

    private async Task<(bool IsSuccess, int SuccessCount)> ExecuteRevokeChunkAsync(
        AuthSession session,
        string groupTimeId,
        List<Dictionary<string, string>> chunk,
        Action<string> logCallback,
        CancellationToken cancellationToken)
    {
        if (chunk == null || chunk.Count == 0) return (true, 0);

        var chunkIds = "," + string.Join(",", chunk.Select(r => r["input_grant_id"])) + ",";
        var innerParams = new
        {
            ids = chunkIds,
            selecteds = chunk
        };

        var userId = string.IsNullOrWhiteSpace(session.UserId) ? "221849" : session.UserId;
        // BẮT BUỘC: Truyền đúng groupTimeId thực tế (không dùng -1) để Oracle Stored Procedure dọn sạch bảng REPORT_DATA
        var jsonParams = JsonSerializer.Serialize(innerParams);
        var paramStr = session.TenantId + "$" + jsonParams + "$" + groupTimeId + "$" + userId;
        var payload = new RestServicePayload
        {
            Func = "ajaxCALL_SP_S",
            Params = new List<object?> { "FNC019_P01", paramStr },
            Fcode = "FNC019",
            Uuid = session.Uuid
        };

        const int maxRetries = 3;
        bool isSuccess = false;
        string? lastErr = null;

        for (int attempt = 1; attempt <= maxRetries; attempt++)
        {
            if (cancellationToken.IsCancellationRequested) break;

            try
            {
                var resp = await PostRestAsync(session, payload);
                if (resp.IsSuccess && IsValidRevokeResponse(resp.RawResponse))
                {
                    isSuccess = true;
                    break;
                }
                else
                {
                    lastErr = resp.RawResponse ?? "Phản hồi rỗng từ máy chủ";
                }
            }
            catch (Exception ex)
            {
                lastErr = ex.Message;
            }

            if (attempt < maxRetries && !cancellationToken.IsCancellationRequested)
            {
                logCallback($"    ⏳ Thử lại lô ({chunk.Count} đơn vị) lần {attempt + 1}/{maxRetries} do nghẽn mạng: {lastErr}...");
                await Task.Delay(attempt * 1000, cancellationToken);
            }
        }

        if (isSuccess)
        {
            logCallback($"    ✅ Thu hồi thành công lô {chunk.Count} đơn vị (Kỳ: {groupTimeId})");
            return (true, chunk.Count);
        }

        // CẢI TIẾN 2: Adaptive 1-by-1 Fallback
        // Nếu gửi theo lô nhiều đơn vị thất bại do nghẽn mạng, tự động hạ cấp xuống xóa từng đơn vị một
        if (chunk.Count > 1)
        {
            logCallback($"    🔄 Lô {chunk.Count} đơn vị bị gián đoạn mạng. Tự động chuyển sang cơ chế xóa từng đơn vị (1-by-1 fallback)...");
            int fallbackSuccess = 0;
            foreach (var singleItem in chunk)
            {
                if (cancellationToken.IsCancellationRequested) break;
                var singleRes = await ExecuteRevokeChunkAsync(session, groupTimeId, new List<Dictionary<string, string>> { singleItem }, logCallback, cancellationToken);
                if (singleRes.IsSuccess)
                {
                    fallbackSuccess++;
                }
            }
            return (fallbackSuccess > 0, fallbackSuccess);
        }

        logCallback($"    ❌ Thu hồi thất bại đơn vị (Kỳ: {groupTimeId}, Lỗi: {lastErr})");
        return (false, 0);
    }

    /// <summary>
    /// CẢI TIẾN 3: Kiểm tra phản hồi nghiêm ngặt (Strict Result Validation)
    /// Chỉ chấp nhận kết quả 1 hoặc "1", loại bỏ trường hợp nhận lỗi {"result": 0} / {"result": false} do nghẽn mạng
    /// </summary>
        private static bool IsValidRevokeResponse(string? rawResponse)
    {
        if (string.IsNullOrWhiteSpace(rawResponse)) return false;

        var trimmed = rawResponse.Trim();

        // 1. Phản hồi chuẩn từ IOC ajaxCALL_SP_S: error_code == 0 (Thành công tuyệt đối)
        if (trimmed.Contains("\"error_code\": 0") || trimmed.Contains("\"error_code\":0") ||
            trimmed.Contains("\"error_code\": \"0\"") || trimmed.Contains("\"error_code\":\"0\""))
        {
            if (!trimmed.Contains("ORA-") && !trimmed.Contains("Exception") && !trimmed.Contains("\"error_code\": -") && !trimmed.Contains("\"error_code\":-"))
            {
                return true;
            }
        }

        // 2. Phản hồi số 1 hoặc chuỗi "1" hoặc result = 1 / "1"
        if (trimmed == "1" || trimmed == "\"1\"" ||
            trimmed.Contains("\"result\":1") || trimmed.Contains("\"result\": 1") ||
            trimmed.Contains("\"result\":\"1\"") || trimmed.Contains("\"result\": \"1\""))
        {
            return true;
        }

        // 3. Phản hồi rỗng nhưng error_code = 0 (ví dụ {"result": "","out_var": "[]","error_code": 0,"error_msg": ""})
        if (trimmed.Contains("\"out_var\"") && (trimmed.Contains("\"error_code\": 0") || trimmed.Contains("\"error_code\":0")))
        {
            return true;
        }

        // 4. Phản hồi mảng JSON hợp lệ
        if (trimmed.StartsWith("[") && trimmed.EndsWith("]") && !trimmed.Contains("\"error\""))
        {
            return true;
        }

        return false;
    }

        public async Task<int> CheckReportDataCountAsync(AuthSession session, string objId)
    {
        try
        {
            var tenantId = string.IsNullOrWhiteSpace(session.TenantId) ? "85" : session.TenantId;
            var payload = new RestServicePayload
            {
                Func = "getOneValue",
                Params = new List<object?> { "", "INT007_S05" },
                Fcode = "INT007",
                Uuid = session.Uuid,
                Options = new List<QueryOption>
                {
                    new() { Name = "[0]", Value = tenantId },
                    new() { Name = "[1]", Value = objId }
                }
            };

            var resp = await PostRestAsync(session, payload);
            if (resp.IsSuccess && !string.IsNullOrWhiteSpace(resp.RawResponse))
            {
                var cleanRaw = resp.RawResponse.Trim().Trim('"');
                if (cleanRaw.Equals("null", StringComparison.OrdinalIgnoreCase))
                {
                    return 0;
                }
                if (int.TryParse(cleanRaw, out var directCnt))
                {
                    return directCnt;
                }

                try
                {
                    using var doc = JsonDocument.Parse(resp.RawResponse);
                    if (doc.RootElement.ValueKind == JsonValueKind.Number && doc.RootElement.TryGetInt32(out var n))
                    {
                        return n;
                    }
                    if (doc.RootElement.ValueKind == JsonValueKind.String && int.TryParse(doc.RootElement.GetString(), out var sN))
                    {
                        return sN;
                    }
                    if (doc.RootElement.ValueKind == JsonValueKind.Object)
                    {
                        if (doc.RootElement.TryGetProperty("result", out var resProp))
                        {
                            if (resProp.ValueKind == JsonValueKind.Number && resProp.TryGetInt32(out var cnt)) return cnt;
                            if (resProp.ValueKind == JsonValueKind.String && int.TryParse(resProp.GetString(), out var cntStr)) return cntStr;
                        }
                    }
                }
                catch { }
            }

            // Fallback sang ajaxExecuteQuery nếu getOneValue không trả kết quả trực tiếp
            var queryPayload = new RestServicePayload
            {
                Func = "ajaxExecuteQuery",
                Params = new List<object?> { "", "INT007_S05", null },
                Fcode = "INT007",
                Uuid = session.Uuid,
                Options = new List<QueryOption>
                {
                    new() { Name = "[0]", Value = tenantId },
                    new() { Name = "[1]", Value = objId }
                }
            };

            var rows = await ExecuteQueryAsync(session, queryPayload);
            if (rows != null && rows.Count > 0)
            {
                var first = rows[0];
                var cntStr = GetString(first, "CNT", GetString(first, "COUNT", GetString(first, "TOTAL", "-1")));
                if (int.TryParse(cntStr, out var cnt))
                {
                    return cnt;
                }
            }
        }
        catch { }
        return -1;
    }

    private async Task<List<JsonElement>?> QueryAssignedReportsAsync(AuthSession session, string objId, string assignOrgId, string periodId, string timeId)
    {
        var effectiveAssignOrg = string.IsNullOrWhiteSpace(assignOrgId) ? (string.IsNullOrWhiteSpace(session.OrgId) ? "3105323" : session.OrgId) : assignOrgId;

        // 1. Primary: Query via FNC001_S13 (Direct assignment check from IOC web app)
        try
        {
            var payloadS13 = new RestServicePayload
            {
                Func = "ajaxExecuteQueryO",
                Params = new List<object?> { "", "FNC001_S13", null },
                Fcode = "FNC001",
                Uuid = session.Uuid,
                Options = new List<QueryOption>
                {
                    new() { Name = "[0]", Value = effectiveAssignOrg },
                    new() { Name = "[1]", Value = objId },
                    new() { Name = "[2]", Value = timeId }
                }
            };

            var resS13 = await ExecuteQueryAsync(session, payloadS13);
            if (resS13 != null && resS13.Count > 0)
            {
                return resS13;
            }
        }
        catch
        {
            // Fallback to FNC019_S12_V3 if S13 throws
        }

        // 2. Secondary / Fallback: Query via FNC019_S12_V3
        var payloadS12 = new RestServicePayload
        {
            Func = "ajaxExecuteQueryO",
            Params = new List<object?> { "", "FNC019_S12_V3", null },
            Fcode = "FNC019",
            Uuid = session.Uuid,
            Options = new List<QueryOption>
            {
                new() { Name = "[0]", Value = session.TenantId },
                new() { Name = "[1]", Value = $",{objId}," },
                new() { Name = "[2]", Value = effectiveAssignOrg },
                new() { Name = "[3]", Value = periodId },
                new() { Name = "[4]", Value = periodId },
                new() { Name = "[5]", Value = timeId },
                new() { Name = "[6]", Value = timeId },
                new() { Name = "[7]", Value = "-1" },
                new() { Name = "[8]", Value = "-1" },
                new() { Name = "[9]", Value = "" }
            }
        };

        return await ExecuteQueryAsync(session, payloadS12);
    }

    #endregion

    #region 4. TAB 3: CATALOG INDICATOR HIERARCHY & DELETION (XÓA DANH MỤC)

    public async Task<List<KeyValuePair<string, string>>> FetchCatalogTypesAsync(AuthSession session)
    {
        var list = new List<KeyValuePair<string, string>>();
        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var tenantId = string.IsNullOrWhiteSpace(session.TenantId) ? "85" : session.TenantId;

        // 1. Fetch from ADM007_S10 (Official Catalog Categories List)
        try
        {
            var payload = new RestServicePayload
            {
                Func = "ajaxExecuteQuery",
                Params = new List<object?> { "", "ADM007_S10", null },
                Fcode = "ADM007",
                Uuid = session.Uuid,
                Options = new List<QueryOption>
                {
                    new() { Name = "[0]", Value = tenantId }
                }
            };

            var elements = await ExecuteQueryAsync(session, payload);
            if (elements != null && elements.Count > 0)
            {
                foreach (var el in elements)
                {
                    string id = "";
                    string name = "";

                    // Case A: Row is an Array [id, name] (standard ajaxExecuteQuery response)
                    if (el.ValueKind == JsonValueKind.Array && el.GetArrayLength() >= 2)
                    {
                        var el0 = el[0];
                        var el1 = el[1];
                        id = NormalizeId(el0.ValueKind == JsonValueKind.String ? el0.GetString() ?? "" : el0.ToString());
                        name = el1.ValueKind == JsonValueKind.String ? el1.GetString() ?? "" : el1.ToString();
                    }
                    // Case B: Row is an Object { ID: "...", NAME: "..." }
                    else if (el.ValueKind == JsonValueKind.Object)
                    {
                        id = NormalizeId(GetString(el, "OBJ_ID", GetString(el, "ID", GetString(el, "KEY"))));
                        name = GetString(el, "OBJ_NAME", GetString(el, "NAME", GetString(el, "TITLE", GetString(el, "TEXT"))));
                    }

                    if (!string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(name) && seenIds.Add(id))
                    {
                        list.Add(new(name, id));
                    }
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error fetching catalog types from ADM007_S10: {ex.Message}");
        }

        // 2. Fallback default if API returns empty
        if (list.Count == 0)
        {
            list.Add(new("CTDB_CÁC CHỈ SỐ, CHỈ TIÊU PHÁT TRIỂN KTXH TRỌNG TÂM  DỰ KIẾN ĐƯA LÊN DASHBOARD", "15824"));
            list.Add(new("CTKTXH_Chỉ tiêu kinh tế xã hội", "15223"));
            list.Add(new("CT53_Bộ 53 chỉ tiêu phát triển KTXH giai đoạn 2026-2030", "15828"));
            list.Add(new("BCSPV_Bộ chỉ số phục vụ công tác chỉ đạo, điều hành  trên môi trường điện tử", "14423"));
            list.Add(new("BCSTU-MTTQ-HĐND_Bộ chỉ số Tỉnh ủy - MTTQ - HĐND", "15943"));
        }

        return list;
    }

    public async Task<List<CatalogNodeItem>> FetchCatalogTreeAsync(AuthSession session, string objId)
    {
        var rootNodes = new List<CatalogNodeItem>();
        var allNodesMap = new Dictionary<string, CatalogNodeItem>();
        var tenantId = string.IsNullOrWhiteSpace(session.TenantId) ? "85" : session.TenantId;

        var payload = new RestServicePayload
        {
            Func = "ajaxExecuteQueryO",
            Params = new List<object?> { "", "ADM007_S01", null },
            Fcode = "ADM007",
            Uuid = session.Uuid,
            Options = new List<QueryOption>
            {
                new() { Name = "[0]", Value = objId },
                new() { Name = "[1]", Value = tenantId }
            }
        };

        var elements = await ExecuteQueryAsync(session, payload);
        if (elements == null || elements.Count == 0)
        {
            payload.Options = new List<QueryOption>
            {
                new() { Name = "[0]", Value = objId },
                new() { Name = "[1]", Value = tenantId },
                new() { Name = "[0]", Value = 10000 },
                new() { Name = "[1]", Value = 0 }
            };
            elements = await ExecuteQueryAsync(session, payload);
        }

        if (elements == null || elements.Count == 0)
            return rootNodes;

        foreach (var row in elements)
        {
            var fid = NormalizeId(GetString(row, "ID", GetString(row, "DATA")));
            var code = GetString(row, "FIELD_CODE");
            var name = GetString(row, "FIELD_NAME", GetString(row, "TEXT"));
            var parentRaw = GetString(row, "PARENT_ID", GetString(row, "PARENTID", "0"));
            var parentId = (parentRaw == "0" || parentRaw == "0.0") ? "" : NormalizeId(parentRaw);

            if (!string.IsNullOrWhiteSpace(fid))
            {
                allNodesMap[fid] = new CatalogNodeItem
                {
                    FieldId = fid,
                    Code = code,
                    Name = name,
                    ParentId = parentId
                };
            }
        }

        foreach (var node in allNodesMap.Values)
        {
            if (!string.IsNullOrWhiteSpace(node.ParentId) && allNodesMap.TryGetValue(node.ParentId, out var parentNode))
            {
                node.Parent = parentNode;
                node.Level = parentNode.Level + 1;
                parentNode.Children.Add(node);
            }
            else
            {
                node.Level = 0;
                rootNodes.Add(node);
            }
        }

        return rootNodes;
    }

    public async Task<(int Success, int Failed)> DeleteCatalogNodesAsync(
        AuthSession session,
        List<CatalogNodeItem> orderedNodesToDelete,
        Action<string> logCallback,
        CancellationToken cancellationToken = default)
    {
        int success = 0;
        int failed = 0;

        logCallback($"▶ Bắt đầu xóa {orderedNodesToDelete.Count} chỉ tiêu theo thứ tự an toàn (con trước, cha sau)...");

        foreach (var node in orderedNodesToDelete)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                logCallback("⛔ Tiến trình đã bị hủy.");
                break;
            }

            logCallback($"  → Đang xóa: {node.DisplayText} (ID={node.FieldId})...");

            var fieldsPayload = new { FIELDS = new List<object> { new { FIELD_ID = node.FieldId } } };
            var paramStr = $"{session.TenantId}${JsonSerializer.Serialize(fieldsPayload)}";

            var payload = new RestServicePayload
            {
                Func = "ajaxCALL_SP_S",
                Params = new List<object?> { "ADM007_008", paramStr },
                Fcode = "ADM007",
                Uuid = session.Uuid
            };

            try
            {
                var resp = await PostRestAsync(session, payload);
                if (resp.IsSuccess)
                {
                    logCallback($"      ✅ Thành công: {node.Name}");
                    success++;
                }
                else
                {
                    logCallback($"      ❌ Thất bại: {node.Name} ({resp.RawResponse})");
                    failed++;
                }
            }
            catch (Exception ex)
            {
                logCallback($"      ❌ Lỗi kết nối: {node.Name} ({ex.Message})");
                failed++;
            }
        }

        logCallback($"🏁 Hoàn tất xóa danh mục: Thành công {success}/{orderedNodesToDelete.Count}, Thất bại {failed}.");
        return (success, failed);
    }

    #endregion

    #region 8. CORE REST SERVICE & SERIALIZATION HELPERS

    private class RestResult
    {
        public bool IsSuccess { get; set; }
        public string RawResponse { get; set; } = string.Empty;
    }

    private static async Task<RestResult> PostRestAsync(AuthSession session, RestServicePayload payload)
    {
        const int maxRetries = 2;
        int attempt = 0;
        while (true)
        {
            attempt++;
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, session.ApiUrl);
                request.Headers.Add("Cookie", session.CookieString);
                request.Headers.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
                request.Headers.Add("X-Requested-With", "XMLHttpRequest");
                request.Headers.Add("Accept", "*/*");
                request.Headers.Add("Accept-Language", "vi,en;q=0.9");
                request.Headers.Add("Origin", "https://baocao.hatinh.gov.vn");

                var json = JsonSerializer.Serialize(payload);
                request.Content = new StringContent(json, Encoding.UTF8, "text/plain");

                var response = await HttpClient.SendAsync(request);
                var respText = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    return new RestResult { IsSuccess = false, RawResponse = $"HTTP {(int)response.StatusCode}: {respText}" };
                }

                try
                {
                    using var doc = JsonDocument.Parse(respText);
                    if (doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("result", out var resProp))
                    {
                        if (resProp.ValueKind == JsonValueKind.String)
                        {
                            var innerStr = resProp.GetString() ?? "";
                            if (!string.IsNullOrWhiteSpace(innerStr))
                            {
                                using var innerDoc = JsonDocument.Parse(innerStr);
                                if (innerDoc.RootElement.ValueKind == JsonValueKind.Array && innerDoc.RootElement.GetArrayLength() > 0)
                                {
                                    var first = innerDoc.RootElement[0];
                                    if (first.TryGetProperty("MSG_CODE", out var codeProp))
                                    {
                                        var code = codeProp.ToString();
                                        return new RestResult { IsSuccess = (code == "1" || code == "2"), RawResponse = innerStr };
                                    }
                                }
                            }
                        }
                    }
                    return new RestResult { IsSuccess = true, RawResponse = respText };
                }
                catch
                {
                    return new RestResult { IsSuccess = true, RawResponse = respText };
                }
            }
            catch (HttpRequestException ex) when (attempt < maxRetries &&
                (ex.InnerException is System.Net.Sockets.SocketException se &&
                 (se.SocketErrorCode == System.Net.Sockets.SocketError.ConnectionReset ||
                  se.SocketErrorCode == System.Net.Sockets.SocketError.ConnectionAborted ||
                  se.SocketErrorCode == System.Net.Sockets.SocketError.TimedOut)))
            {
                System.Diagnostics.Debug.WriteLine($"[Retry {attempt}] Connection reset in PostRestAsync, retrying... ({ex.Message})");
                await Task.Delay(500 * attempt);
            }
            catch (TaskCanceledException ex) when (attempt < maxRetries && ex.InnerException is TimeoutException)
            {
                System.Diagnostics.Debug.WriteLine($"[Retry {attempt}] Timeout in PostRestAsync, retrying...");
                await Task.Delay(500 * attempt);
            }
        }
    }

    private static async Task<List<JsonElement>?> ExecuteQueryAsync(
        AuthSession session, RestServicePayload payload, CancellationToken cancellationToken = default, bool requireValidResponse = false)
    {
        const int maxRetries = 2;
        int attempt = 0;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            attempt++;
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, session.ApiUrl);
                request.Headers.Add("Cookie", session.CookieString);
                request.Headers.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
                request.Headers.Add("X-Requested-With", "XMLHttpRequest");
                request.Headers.Add("Accept", "*/*");
                request.Headers.Add("Accept-Language", "vi,en;q=0.9");
                request.Headers.Add("Origin", "https://baocao.hatinh.gov.vn");

                var json = JsonSerializer.Serialize(payload);
                request.Content = new StringContent(json, Encoding.UTF8, "text/plain");

                using var response = await HttpClient.SendAsync(request, cancellationToken);
                if (requireValidResponse) response.EnsureSuccessStatusCode();
                if (!response.IsSuccessStatusCode) return null;

                var respText = await response.Content.ReadAsStringAsync(cancellationToken);
                if (string.IsNullOrWhiteSpace(respText) || respText.TrimStart().StartsWith("<"))
                {
                    if (requireValidResponse)
                        throw new InvalidOperationException("Máy chủ không trả về danh sách đơn vị hợp lệ. Vui lòng kiểm tra phiên đăng nhập.");
                    return new List<JsonElement>();
                }

                try
                {
                    using var doc = JsonDocument.Parse(respText);

                    if (doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("result", out var resProp))
                    {
                        if (resProp.ValueKind == JsonValueKind.String)
                        {
                            var innerStr = resProp.GetString()?.Trim();
                            if (string.IsNullOrWhiteSpace(innerStr) || innerStr == "null" || innerStr == "[]" || innerStr == "\"\"")
                            {
                                return new List<JsonElement>();
                            }
                            try
                            {
                                using var innerDoc = JsonDocument.Parse(innerStr);
                                if (requireValidResponse && innerDoc.RootElement.ValueKind != JsonValueKind.Array)
                                    throw new InvalidOperationException("Máy chủ không trả về danh sách đơn vị hợp lệ.");
                                return innerDoc.RootElement.ValueKind == JsonValueKind.Array
                                    ? innerDoc.RootElement.EnumerateArray().Select(x => x.Clone()).ToList()
                                    : new List<JsonElement> { innerDoc.RootElement.Clone() };
                            }
                            catch (JsonException) when (!requireValidResponse)
                            {
                                return new List<JsonElement>();
                            }
                        }
                        if (resProp.ValueKind == JsonValueKind.Array)
                        {
                            return resProp.EnumerateArray().Select(x => x.Clone()).ToList();
                        }
                    }
                    else if (doc.RootElement.ValueKind == JsonValueKind.Array)
                    {
                        return doc.RootElement.EnumerateArray().Select(x => x.Clone()).ToList();
                    }
                }
                catch (JsonException) when (!requireValidResponse)
                {
                    return new List<JsonElement>();
                }

                if (requireValidResponse)
                    throw new InvalidOperationException("Máy chủ không trả về danh sách đơn vị hợp lệ.");
                return new List<JsonElement>();
            }
            catch (HttpRequestException ex) when (attempt < maxRetries &&
                (ex.InnerException is System.Net.Sockets.SocketException se &&
                 (se.SocketErrorCode == System.Net.Sockets.SocketError.ConnectionReset ||
                  se.SocketErrorCode == System.Net.Sockets.SocketError.ConnectionAborted ||
                  se.SocketErrorCode == System.Net.Sockets.SocketError.TimedOut)))
            {
                // Transient TCP reset - wait briefly then retry
                System.Diagnostics.Debug.WriteLine($"[Retry {attempt}] Connection reset, retrying... ({ex.Message})");
                await Task.Delay(500 * attempt, cancellationToken);
            }
            catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested && attempt < maxRetries && ex.InnerException is TimeoutException)
            {
                System.Diagnostics.Debug.WriteLine($"[Retry {attempt}] Timeout, retrying...");
                await Task.Delay(500 * attempt, cancellationToken);
            }
        }
    }

    public static string NormalizePeriodForIoc(string? period)
    {
        if (string.IsNullOrWhiteSpace(period)) return string.Empty;
        var p = period.Trim();
        // Hỗ trợ chuyển đổi kỳ 6 tháng: 20266T1 -> 202606, 20266T2 -> 202612
        if (p.EndsWith("6T1", StringComparison.OrdinalIgnoreCase))
            return p.Substring(0, p.Length - 3) + "06";
        if (p.EndsWith("6T2", StringComparison.OrdinalIgnoreCase))
            return p.Substring(0, p.Length - 3) + "12";
        return p;
    }

    private static string NormalizeId(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        var s = raw.Trim();
        if (double.TryParse(s, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var d))
        {
            return ((long)Math.Round(d)).ToString();
        }
        return s;
    }

    private static string DetectCategory(string reportName)
    {
        if (reportName.Contains("53")) return "CT53";
        if (reportName.Contains("57")) return "CT57";
        if (reportName.Contains("KTXH")) return "CTKTXH";
        if (reportName.Contains("MTTQ") || reportName.Contains("Tỉnh ủy") || reportName.Contains("HĐND")) return "BCSTU";
        if (reportName.Contains("NQ59") || reportName.Contains("59")) return "NQ59";
        if (reportName.Contains("NQ66") || reportName.Contains("66")) return "NQ66";
        return "Khác";
    }

    private static string GetString(JsonElement elem, string propName, string defaultVal = "")
    {
        if (elem.TryGetProperty(propName, out var prop))
        {
            if (prop.ValueKind == JsonValueKind.String)
                return prop.GetString() ?? defaultVal;
            if (prop.ValueKind == JsonValueKind.Number)
                return prop.ToString();
            return prop.ToString();
        }
        return defaultVal;
    }

    #endregion

    #region 5. TAB 4: EXTRACT REPORT INDICATOR VALUES & DYNAMIC TABLE COLUMNS FROM IOC

    public static string RemoveVietnameseAccents(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        var normalized = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var c in normalized)
        {
            var unicodeCategory = System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c);
            if (unicodeCategory != System.Globalization.UnicodeCategory.NonSpacingMark)
            {
                sb.Append(c);
            }
        }
        var res = sb.ToString().Normalize(NormalizationForm.FormC);
        res = res.Replace("đ", "d").Replace("Đ", "D");
        return res;
    }

    public static string ToSnakeCase(string text, string defaultName = "gia_tri")
    {
        if (string.IsNullOrWhiteSpace(text)) return defaultName;
        var noAccents = RemoveVietnameseAccents(text).ToLowerInvariant();
        var cleaned = Regex.Replace(noAccents, @"[^a-z0-9_]+", "_").Trim('_');
        return string.IsNullOrWhiteSpace(cleaned) ? defaultName : cleaned;
    }

    public async Task<List<ReportColumnDefinition>> GetReportColumnDefinitionsAsync(AuthSession session, string objId)
    {
        var columns = new List<ReportColumnDefinition>();
        if (!session.IsAuthenticated || string.IsNullOrWhiteSpace(objId)) return columns;

        try
        {
            var tenantId = string.IsNullOrWhiteSpace(session.TenantId) ? "85" : session.TenantId;

            // 1. Call FNC003_P03 to get primary ATTR_ID
            var p03Payload = new RestServicePayload
            {
                Func = "ajaxCALL_SP_O",
                Params = new List<object?> { "FNC003_P03", objId, 0 },
                Fcode = "FNC003",
                Uuid = session.Uuid
            };

            var p03Rows = await ExecuteQueryAsync(session, p03Payload);
            string attrId = "";
            if (p03Rows != null && p03Rows.Count > 0)
            {
                attrId = GetString(p03Rows[0], "ATTR_ID", GetString(p03Rows[0], "attr_id"));
            }

            // 2. Call FNC003_S13 to get hidden attributes
            var hiddenAttrIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var hiddenList = new List<string>();
            try
            {
                var s13Payload = new RestServicePayload
                {
                    Func = "ajaxExecuteQueryO",
                    Params = new List<object?> { "", "FNC003_S13", null },
                    Fcode = "FNC003",
                    Uuid = session.Uuid,
                    Options = new List<QueryOption>
                    {
                        new() { Name = "[0]", Value = objId }
                    }
                };
                var s13Rows = await ExecuteQueryAsync(session, s13Payload);
                if (s13Rows != null)
                {
                    foreach (var r in s13Rows)
                    {
                        var hId = GetString(r, "ATTR_ID");
                        if (!string.IsNullOrWhiteSpace(hId) && hId != "null")
                        {
                            hiddenAttrIds.Add(hId);
                            hiddenList.Add(hId);
                        }
                    }
                }
            }
            catch { }

            string hiddenStr = hiddenList.Count > 0 ? $",{string.Join(",", hiddenList)}," : "";

            // 3. Call FNC003_S315 (if hidden attributes exist) or FNC003_S312 to get dynamic column headers
            List<JsonElement>? headerRows = null;
            try
            {
                RestServicePayload headerPayload;
                if (!string.IsNullOrWhiteSpace(hiddenStr))
                {
                    headerPayload = new RestServicePayload
                    {
                        Func = "ajaxExecuteQueryO",
                        Params = new List<object?> { "", "FNC003_S315", null },
                        Fcode = "FNC003",
                        Uuid = session.Uuid,
                        Options = new List<QueryOption>
                        {
                            new() { Name = "[0]", Value = objId },
                            new() { Name = "[1]", Value = tenantId },
                            new() { Name = "[2]", Value = objId },
                            new() { Name = "[3]", Value = tenantId },
                            new() { Name = "[4]", Value = attrId },
                            new() { Name = "[5]", Value = objId },
                            new() { Name = "[6]", Value = tenantId },
                            new() { Name = "[7]", Value = objId },
                            new() { Name = "[8]", Value = tenantId },
                            new() { Name = "[9]", Value = attrId },
                            new() { Name = "[10]", Value = hiddenStr }
                        }
                    };
                }
                else
                {
                    headerPayload = new RestServicePayload
                    {
                        Func = "ajaxExecuteQueryO",
                        Params = new List<object?> { "", "FNC003_S312", null },
                        Fcode = "FNC003",
                        Uuid = session.Uuid,
                        Options = new List<QueryOption>
                        {
                            new() { Name = "[0]", Value = objId },
                            new() { Name = "[1]", Value = tenantId },
                            new() { Name = "[2]", Value = objId },
                            new() { Name = "[3]", Value = tenantId },
                            new() { Name = "[4]", Value = attrId },
                            new() { Name = "[5]", Value = objId },
                            new() { Name = "[6]", Value = tenantId },
                            new() { Name = "[7]", Value = objId },
                            new() { Name = "[8]", Value = tenantId },
                            new() { Name = "[9]", Value = attrId }
                        }
                    };
                }

                headerRows = await ExecuteQueryAsync(session, headerPayload);
            }
            catch { }

            var usedColNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (headerRows != null && headerRows.Count > 0)
            {
                int order = 0;
                foreach (var h in headerRows)
                {
                    var isLeaf = GetFirstNonEmptyVal(h, "IS_LEAF", "CNT_LEAF");
                    if (isLeaf != "1" && isLeaf != "1.0") continue;

                    var isHidden = GetString(h, "IS_HIDDEN", "0");
                    var visible = GetString(h, "VISIBLE", "1");
                    var colAttrId = GetString(h, "ATTR_ID");
                    if (isHidden == "1" || visible == "0" || hiddenAttrIds.Contains(colAttrId)) continue;

                    var attrCode = GetString(h, "ATTR_CODE");
                    if (attrCode.Equals("IND_UNIT", StringComparison.OrdinalIgnoreCase) ||
                        attrCode.Equals("RN", StringComparison.OrdinalIgnoreCase) ||
                        attrCode.Equals("IND_CODE", StringComparison.OrdinalIgnoreCase) ||
                        attrCode.Equals("IND_NAME", StringComparison.OrdinalIgnoreCase) ||
                        attrCode.Equals("STT", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var attrName = GetFirstNonEmptyVal(h, "SHORT_NAME", "ATTR_NAME", "NAME", "TITLE");
                    if (string.IsNullOrWhiteSpace(attrName)) attrName = "Giá trị";

                    var colName = ToSnakeCase(attrName);
                    if (usedColNames.Contains(colName))
                    {
                        int suffix = 2;
                        while (usedColNames.Contains($"{colName}_{suffix}")) suffix++;
                        colName = $"{colName}_{suffix}";
                    }
                    usedColNames.Add(colName);

                    columns.Add(new ReportColumnDefinition
                    {
                        AttrId = colAttrId,
                        AttrCode = attrCode,
                        FldCode = GetFirstNonEmptyVal(h, "FLD_CODE", "FIELD_CODE") ?? attrCode,
                        HeaderName = attrName,
                        ColumnName = colName,
                        DataType = "TEXT",
                        FieldKey = !string.IsNullOrWhiteSpace(colAttrId) ? $"C{colAttrId}" : "VAL_0",
                        OrderIndex = ++order
                    });
                }
            }

            // Fallback if no specific dynamic columns found
            if (columns.Count == 0)
            {
                columns.Add(new ReportColumnDefinition
                {
                    AttrId = attrId,
                    AttrCode = "VAL",
                    FldCode = "VAL",
                    HeaderName = "Giá trị",
                    ColumnName = "gia_tri",
                    DataType = "TEXT",
                    FieldKey = !string.IsNullOrWhiteSpace(attrId) ? $"C{attrId}" : "VAL_0",
                    OrderIndex = 1
                });
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Lỗi đọc cấu trúc cột từ API: {ex.Message}");
            if (columns.Count == 0)
            {
                columns.Add(new ReportColumnDefinition
                {
                    AttrId = "",
                    AttrCode = "VAL",
                    FldCode = "VAL",
                    HeaderName = "Giá trị",
                    ColumnName = "gia_tri",
                    DataType = "TEXT",
                    FieldKey = "VAL_0",
                    OrderIndex = 1
                });
            }
        }

        return columns;
    }

    /// <summary>
    /// Thông tin trạng thái và ngày cập nhật báo cáo của đơn vị.
    /// </summary>
    public class UnitReportStatusInfo
    {
        public string OrgId { get; set; } = string.Empty;
        public string OrgCode { get; set; } = string.Empty;
        public string OrgName { get; set; } = string.Empty;
        public string UpdateDate { get; set; } = string.Empty;
        public string RawStatus { get; set; } = string.Empty;
        public string StatusName { get; set; } = string.Empty;
        public int StatusCode { get; set; } = 1; // 0: Đã giao, 1: Đang nhập/đính chính/từ chối, 2: Đã trình, 3: Đã gửi/duyệt
    }

    /// <summary>
    /// Chuyển đổi trạng thái từ STATE_ID của IOC thành 4 nhóm chuẩn theo thiết kế VSRtool:
    /// - STATE_ID = 1       => 0: Đã giao
    /// - STATE_ID = 7,6,5.. => 1: Đang nhập liệu, tổng hợp / Báo cáo cần đính chính / Bị từ chối
    /// - STATE_ID = 2       => 2: Đã trình lãnh đạo
    /// - STATE_ID = 3, 4    => 3: Đã gửi, Đã duyệt
    /// </summary>
    public static int ResolveReportStatusCode(string? rawStateId, string? statusName = null)
    {
        // Dùng trực tiếp mã số STATE_ID từ IOC
        if (int.TryParse(rawStateId, out var stateId))
        {
            return stateId switch
            {
                1 => 0,          // Đã giao
                2 => 2,          // Đã trình lãnh đạo
                3 or 4 => 3,     // Đã gửi / Lãnh đạo đã duyệt / Cấp trên duyệt
                _ => 1           // 7 (đang nhập), 6 (đính chính), 5, 8, 9 (từ chối)...
            };
        }

        // Dự phòng trường hợp hy hữu hệ thống IOC trả về null/trống cho cột số
        if (!string.IsNullOrWhiteSpace(statusName))
        {
            var s = statusName.ToLowerInvariant();
            if (s.Contains("gửi") || s.Contains("duyệt")) return 3;
            if (s.Contains("trình")) return 2;
            if (s.Contains("giao")) return 0;
        }

        return 1;
    }

    /// <summary>
    /// Tra cứu chi tiết trạng thái báo cáo (0, 1, 2, 3) và ngày gửi/cập nhật từ API FNC006_S200 cho từng đơn vị.
    /// </summary>
    public async Task<Dictionary<string, UnitReportStatusInfo>> GetUnitsReportStatusInfoMapAsync(
        AuthSession session,
        string objId,
        string periodId,
        string? assigningOrgId = null)
    {
        var map = new Dictionary<string, UnitReportStatusInfo>(StringComparer.OrdinalIgnoreCase);
        if (!session.IsAuthenticated || string.IsNullOrWhiteSpace(objId) || string.IsNullOrWhiteSpace(periodId))
            return map;

        try
        {
            var tenantId = string.IsNullOrWhiteSpace(session.TenantId) ? "85" : session.TenantId;
            var orgId = !string.IsNullOrWhiteSpace(assigningOrgId) ? assigningOrgId
                : string.IsNullOrWhiteSpace(session.OrgId) ? "3105323" : session.OrgId;

            var payload = new RestServicePayload
            {
                Func = "ajaxExecuteQueryO",
                Params = new List<object?> { "", "FNC006_S200", null },
                Fcode = "FNC006",
                Uuid = session.Uuid,
                Options = new List<QueryOption>
                {
                    new() { Name = "[0]", Value = tenantId },
                    new() { Name = "[1]", Value = tenantId },
                    new() { Name = "[2]", Value = tenantId },
                    new() { Name = "[3]", Value = $",{objId}," },
                    new() { Name = "[4]", Value = orgId },
                    new() { Name = "[5]", Value = NormalizePeriodForIoc(periodId) },
                    new() { Name = "[6]", Value = "" }
                }
            };

            var rows = await ExecuteQueryAsync(session, payload);
            if (rows != null)
            {
                foreach (var r in rows)
                {
                    var oId = NormalizeId(GetString(r, "ORG_ID", GetString(r, "UNIT_ID")));
                    var oCode = GetString(r, "ORG_CODE", GetString(r, "UNIT_CODE"));
                    var oTitle = GetString(r, "TITLE", GetString(r, "ORG_NAME"));
                    var sndDate = GetFirstNonEmptyVal(r, "UPDATE_DATE", "MODIFY_DATE", "SND_DATE", "SUBMIT_DATE", "CREATE_DATE");
                    var rawStatus = GetFirstNonEmptyVal(r, "STATE_ID", "STATUS", "STATUS_ID") ?? "";
                    var statusStr = GetFirstNonEmptyVal(r, "STATUS_STR", "STATUS_NAME", "STATE_NAME");

                    var statusCode = ResolveReportStatusCode(rawStatus, statusStr);

                    var info = new UnitReportStatusInfo
                    {
                        OrgId = oId,
                        OrgCode = oCode,
                        OrgName = oTitle,
                        UpdateDate = sndDate ?? "",
                        RawStatus = rawStatus,
                        StatusName = statusStr ?? "",
                        StatusCode = statusCode
                    };

                    if (!string.IsNullOrWhiteSpace(oId)) map[oId] = info;
                    if (!string.IsNullOrWhiteSpace(oCode)) map[oCode] = info;
                    if (!string.IsNullOrWhiteSpace(oTitle)) map[oTitle] = info;
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Lỗi tra cứu FNC006_S200 StatusInfo: {ex.Message}");
        }

        return map;
    }

    /// <summary>
    /// Tra cứu danh sách ngày gửi/cập nhật báo cáo thực tế từ API FNC006_S200 cho từng đơn vị và kỳ báo cáo.
    /// </summary>
    public async Task<Dictionary<string, string>> GetUnitsSendingStatusMapAsync(
        AuthSession session,
        string objId,
        string periodId)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!session.IsAuthenticated || string.IsNullOrWhiteSpace(objId) || string.IsNullOrWhiteSpace(periodId))
            return map;

        try
        {
            var tenantId = string.IsNullOrWhiteSpace(session.TenantId) ? "85" : session.TenantId;
            var orgId = string.IsNullOrWhiteSpace(session.OrgId) ? "3105323" : session.OrgId;

            var payload = new RestServicePayload
            {
                Func = "ajaxExecuteQueryO",
                Params = new List<object?> { "", "FNC006_S200", null },
                Fcode = "FNC006",
                Uuid = session.Uuid,
                Options = new List<QueryOption>
                {
                    new() { Name = "[0]", Value = tenantId },
                    new() { Name = "[1]", Value = tenantId },
                    new() { Name = "[2]", Value = tenantId },
                    new() { Name = "[3]", Value = $",{objId}," },
                    new() { Name = "[4]", Value = orgId },
                    new() { Name = "[5]", Value = NormalizePeriodForIoc(periodId) },
                    new() { Name = "[6]", Value = "" }
                }
            };

            var rows = await ExecuteQueryAsync(session, payload);
            if (rows != null)
            {
                foreach (var r in rows)
                {
                    var oId = NormalizeId(GetString(r, "ORG_ID", GetString(r, "UNIT_ID")));
                    var oCode = GetString(r, "ORG_CODE", GetString(r, "UNIT_CODE"));
                    var oTitle = GetString(r, "TITLE", GetString(r, "ORG_NAME"));
                    var sndDate = GetFirstNonEmptyVal(r, "UPDATE_DATE", "MODIFY_DATE", "SND_DATE", "SUBMIT_DATE", "CREATE_DATE");

                    if (!string.IsNullOrWhiteSpace(sndDate))
                    {
                        if (!string.IsNullOrWhiteSpace(oId)) map[oId] = sndDate.Trim();
                        if (!string.IsNullOrWhiteSpace(oCode)) map[oCode] = sndDate.Trim();
                        if (!string.IsNullOrWhiteSpace(oTitle)) map[oTitle] = sndDate.Trim();
                    }
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Lỗi tra cứu FNC006_S200: {ex.Message}");
        }

        return map;
    }

    /// <summary>
    /// Lấy ngày cập nhật báo cáo có kèm ngày giờ đầy đủ (UPDATE_DATE) từ API FNC002_S08 theo ObjId và PeriodId.
    /// Trả về chuỗi ngày giờ dạng "dd/MM/yyyy HH:mm:ss" nếu có.
    /// </summary>
    public async Task<string?> GetReportUpdateDateFromFNC002Async(
        AuthSession session,
        string objId,
        string periodId,
        string? assigningOrgId = null)
    {
        if (!session.IsAuthenticated || string.IsNullOrWhiteSpace(objId))
            return null;

        try
        {
            var tenantId = string.IsNullOrWhiteSpace(session.TenantId) ? "85" : session.TenantId;
            var orgId = !string.IsNullOrWhiteSpace(assigningOrgId) ? assigningOrgId
                : string.IsNullOrWhiteSpace(session.OrgId) ? "3105323" : session.OrgId;
            var orgType = "2";

            var payload = new RestServicePayload
            {
                Func = "ajaxExecuteQueryO",
                Params = new List<object?> { "", "FNC002_S08", null },
                Fcode = "FNC002",
                Uuid = session.Uuid,
                Options = new List<QueryOption>
                {
                    new() { Name = "[0]", Value = tenantId },
                    new() { Name = "[1]", Value = "-1" },
                    new() { Name = "[2]", Value = "-1" },
                    new() { Name = "[3]", Value = -1 },
                    new() { Name = "[4]", Value = -1 },
                    new() { Name = "[5]", Value = "1" },
                    new() { Name = "[6]", Value = tenantId },
                    new() { Name = "[7]", Value = orgId },
                    new() { Name = "[8]", Value = orgType },
                    new() { Name = "[9]", Value = orgType },
                    new() { Name = "[10]", Value = -1 },
                    new() { Name = "[11]", Value = -1 },
                    new() { Name = "[12]", Value = orgId }
                }
            };

            var rows = await ExecuteQueryAsync(session, payload);
            if (rows != null)
            {
                var cleanObjId = NormalizeId(objId);
                var cleanPeriod = NormalizePeriodForIoc(periodId);

                foreach (var r in rows)
                {
                    var rObjId = NormalizeId(GetString(r, "OBJ_ID"));
                    var rTimeId = NormalizeId(GetString(r, "TIME_ID"));

                    if (string.Equals(rObjId, cleanObjId, StringComparison.OrdinalIgnoreCase))
                    {
                        if (string.IsNullOrWhiteSpace(cleanPeriod) || string.Equals(rTimeId, cleanPeriod, StringComparison.OrdinalIgnoreCase))
                        {
                            var updateDate = GetFirstNonEmptyVal(r, "UPDATE_DATE", "MODIFY_DATE");
                            if (!string.IsNullOrWhiteSpace(updateDate))
                            {
                                return updateDate.Trim();
                            }
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Lỗi tra cứu FNC002_S08 UPDATE_DATE: {ex.Message}");
        }

        return null;
    }

    public async Task<(List<ReportDataRow> Rows, string ErrorMessage, string ReportUpdateDate)> FetchReportDataRowsAsync(
        AuthSession session,
        string objId,
        string orgId,
        string orgCode,
        string orgName,
        string periodId,
        string periodTypeName,
        string reportCode,
        string reportName,
        List<ReportColumnDefinition>? cachedColumns = null,
        string? knownUpdateDate = null,
        int reportStatusCode = 1)
    {
        var list = new List<ReportDataRow>();
        if (!session.IsAuthenticated) return (list, "Chưa xác thực phiên đăng nhập", string.Empty);

        try
        {
            var tenantId = string.IsNullOrWhiteSpace(session.TenantId) ? "85" : session.TenantId;
            var targetOrgId = string.IsNullOrWhiteSpace(orgId) ? session.OrgId : orgId;
            var normPeriodId = NormalizePeriodForIoc(periodId);

            // 1. Get or use column definitions
            var columns = cachedColumns ?? await GetReportColumnDefinitionsAsync(session, objId);

            // 2. Call FNC003_P03 to get ATTR_ID, TOP_IND_ID, SUBMIT_TYPE
            var p03Payload = new RestServicePayload
            {
                Func = "ajaxCALL_SP_O",
                Params = new List<object?> { "FNC003_P03", objId, 0 },
                Fcode = "FNC003",
                Uuid = session.Uuid
            };

            var p03Rows = await ExecuteQueryAsync(session, p03Payload);
            string attrId = "";
            string topIndId = "";
            string submitType = "";
            if (p03Rows != null && p03Rows.Count > 0)
            {
                var row0 = p03Rows[0];
                attrId = GetString(row0, "ATTR_ID", GetString(row0, "attr_id"));
                topIndId = GetString(row0, "IND_ID", GetString(row0, "ind_id"));
                submitType = GetString(row0, "SUBMIT_TYPE", GetString(row0, "submit_type"));
            }

            if (string.IsNullOrWhiteSpace(attrId) || string.IsNullOrWhiteSpace(topIndId))
            {
                return (list, $"Không lấy được cấu trúc biểu mẫu (ATTR_ID / TOP_IND_ID) cho OBJ_ID={objId}", string.Empty);
            }

            if (string.IsNullOrWhiteSpace(submitType) || submitType == "0")
            {
                submitType = ResolveSubmitType(periodTypeName, normPeriodId);
            }

            var preTimeId = CalculatePreTimeId(normPeriodId, submitType);

            // 3. Call FNC003_P105
            var paramStr = $"{tenantId}${objId}${attrId}${topIndId}${targetOrgId}${normPeriodId}${submitType}${preTimeId}";
            var p105Payload = new RestServicePayload
            {
                Func = "ajaxCALL_SP_O",
                Params = new List<object?> { "FNC003_P105", paramStr, 0 },
                Fcode = "FNC003",
                Uuid = session.Uuid
            };

            var p105Rows = await ExecuteQueryAsync(session, p105Payload);
            if (p105Rows == null || p105Rows.Count == 0)
            {
                return (list, $"API FNC003_P105 không trả về dữ liệu cho đơn vị {orgName} ({orgCode}), kỳ {periodId}", string.Empty);
            }

            // Extract official update date from known parameter or from P105 response
            string updateDate = knownUpdateDate ?? "";
            if (string.IsNullOrWhiteSpace(updateDate) && p105Rows.Count > 0)
            {
                foreach (var r in p105Rows)
                {
                    var d = GetFirstNonEmptyVal(r, "UPDATE_DATE", "SND_DATE", "SUBMIT_DATE", "MODIFY_DATE", "LAST_MODIFIED", "DATE_REPORT", "REPORT_DATE");
                    if (!string.IsNullOrWhiteSpace(d))
                    {
                        updateDate = d.Trim();
                        break;
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(updateDate))
            {
                updateDate = DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss");
            }

            foreach (var r in p105Rows)
            {
                var indId = NormalizeId(GetString(r, "IND_ID", GetString(r, "FIELD_ID", GetString(r, "ID"))));
                var indCode = GetString(r, "IND_CODE", GetString(r, "FIELD_CODE"));
                var indName = GetString(r, "IND_NAME", GetString(r, "FIELD_NAME", GetString(r, "NAME", GetString(r, "TITLE"))));
                var indUnit = GetString(r, "UNIT_NAME", GetString(r, "FIELD_UNIT", GetString(r, "UNIT")));
                var stt = GetString(r, "IND_INDEX", GetString(r, "STT", GetString(r, "RN", GetString(r, "ORDER_BY"))));

                var rowData = new ReportDataRow
                {
                    Stt = stt,
                    MaChiTieu = string.IsNullOrWhiteSpace(indCode) ? $"IND_{indId}" : indCode,
                    TenChiTieu = indName,
                    DonVi = indUnit,
                    IdDonViQuanLy = targetOrgId,
                    MaDonVi = orgCode,
                    TenDonVi = orgName,
                    ChuKy = periodId,
                    NgayCapNhatBaoCao = updateDate,
                    TrangThaiBaoCao = reportStatusCode
                };

                // Extract value for each column discovered from API
                foreach (var col in columns)
                {
                    string? val = null;

                    // Try column AttrId: C{attrId}
                    if (!string.IsNullOrWhiteSpace(col.AttrId))
                    {
                        var attrColKey = $"C{col.AttrId}";
                        if (r.TryGetProperty(attrColKey, out var pVal))
                        {
                            val = pVal.ValueKind switch
                            {
                                JsonValueKind.String => pVal.GetString(),
                                JsonValueKind.Number => pVal.ToString(),
                                JsonValueKind.Null => null,
                                _ => pVal.ToString()
                            };
                        }
                    }

                    // Try FieldKey (e.g. C957512 or VAL_0)
                    if (string.IsNullOrWhiteSpace(val) && !string.IsNullOrWhiteSpace(col.FieldKey))
                    {
                        if (r.TryGetProperty(col.FieldKey, out var fVal))
                        {
                            val = fVal.ValueKind switch
                            {
                                JsonValueKind.String => fVal.GetString(),
                                JsonValueKind.Number => fVal.ToString(),
                                JsonValueKind.Null => null,
                                _ => fVal.ToString()
                            };
                        }
                    }

                    // Fallback to standard property names
                    if (string.IsNullOrWhiteSpace(val) || val == "null")
                    {
                        val = GetFirstNonEmptyVal(r, "VAL_0", "VAL", "VALUE", $"C{attrId}", "VAL_PRE");
                    }

                    if (val == "null" || val == "-") val = null;

                    rowData.DynamicValues[col.ColumnName] = val;
                }

                list.Add(rowData);
            }

            return (list, string.Empty, updateDate);
        }
        catch (Exception ex)
        {
            return (list, $"Lỗi đọc dữ liệu biểu mẫu {reportCode}: {ex.Message}", string.Empty);
        }
    }

    private static string ResolveSubmitType(string periodTypeName, string periodId)
    {
        var p = (periodTypeName ?? "").ToUpperInvariant();
        if (p.Contains("9 THÁNG") || p.Contains("9THANG")) return "9";
        if (p.Contains("6 THÁNG") || p.Contains("6THANG")) return "8";
        if (p.Contains("2 THÁNG") || p.Contains("2THANG")) return "7";
        if (p.Contains("NGÀY") || p.Contains("NGAY")) return "5";
        if (p.Contains("TUẦN") || p.Contains("TUAN")) return "6";
        if (p.Contains("THÁNG") || p.Contains("THANG")) return "2";
        if (p.Contains("QUÝ") || p.Contains("QUY")) return "3";
        if (p.Contains("NĂM") || p.Contains("NAM")) return "4";
        if (p.Contains("ĐỘT XUẤT") || p.Contains("DOT XUAT")) return "1";

        var norm = NormalizePeriodForIoc(periodId);
        if (norm.EndsWith("0009")) return "9"; // 9 Tháng (YYYY0009)
        var len = norm.Length;
        return len switch
        {
            12 => "1", // Đột xuất (YYYYMMDDHHMM)
            8 => norm.EndsWith("0009") ? "9" : "5", // YYYY0009 hoặc YYYYMMDD
            7 => "6", // Tuần (YYYY0WW)
            6 => (norm.EndsWith("06") || norm.EndsWith("12")) ? "8" : "2",
            5 => "3", // Quý (YYYYQ)
            4 => "4", // Năm (YYYY)
            _ => "2"
        };
    }

    private static string CalculatePreTimeId(string timeId, string submitType)
    {
        if (string.IsNullOrWhiteSpace(timeId)) return string.Empty;
        var t = NormalizePeriodForIoc(timeId);

        try
        {
            // 9 Tháng (submitType == "9" hoặc t.EndsWith("0009"))
            if ((submitType == "9" || t.EndsWith("0009")) && t.Length == 8 && int.TryParse(t[..4], out var y9))
            {
                return $"{y9 - 1}0009";
            }
            // 6 Tháng (submitType == "8" hoặc quy đổi "5")
            if ((submitType == "8" || submitType == "5") && t.Length == 6 && int.TryParse(t[..4], out var y6))
            {
                return t.EndsWith("12") ? $"{y6}06" : $"{y6 - 1}12";
            }
            // 2 Tháng hoặc Tháng (submitType == "2", "7", "3")
            if ((submitType == "2" || submitType == "7" || submitType == "3") && t.Length == 6 && int.TryParse(t[..4], out var y) && int.TryParse(t[4..], out var m))
            {
                return m > 1 ? $"{y}{m - 1:D2}" : $"{y - 1}12";
            }
            // Tuần (submitType == "6" hoặc t.Length == 7: YYYY0WW)
            if ((submitType == "6" || t.Length == 7) && int.TryParse(t[..4], out var yw) && int.TryParse(t[4..], out var ww))
            {
                return ww > 1 ? $"{yw}0{ww - 1:D2}" : $"{yw - 1}052";
            }
            // Quý (submitType == "3" hoặc quy đổi "4")
            if ((submitType == "3" || submitType == "4") && t.Length == 5 && int.TryParse(t[..4], out var yq) && int.TryParse(t[4..], out var q))
            {
                return q > 1 ? $"{yq}{q - 1}" : $"{yq - 1}4";
            }
            // Năm (submitType == "4" hoặc quy đổi "7" hoặc "10")
            if ((submitType == "4" || submitType == "7" || submitType == "10") && t.Length == 4 && int.TryParse(t, out var yr))
            {
                return $"{yr - 1}";
            }
            // Đột xuất (submitType == "1" hoặc t.Length == 12: YYYYMMDDHHMM)
            if ((submitType == "1" || t.Length == 12) && DateTime.TryParseExact(t, "yyyyMMddHHmm", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var dtDx))
            {
                return dtDx.AddDays(-1).ToString("yyyyMMddHHmm");
            }
            // Ngày (submitType == "5" hoặc quy đổi "1")
            if ((submitType == "5" || submitType == "1") && t.Length == 8 && DateTime.TryParseExact(t, "yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var dt))
            {
                return dt.AddDays(-1).ToString("yyyyMMdd");
            }
        }
        catch { }

        return t;
    }

    private static string? GetFirstNonEmptyVal(JsonElement elem, params string[] propNames)
    {
        foreach (var p in propNames)
        {
            if (elem.TryGetProperty(p, out var val))
            {
                var s = val.ToString();
                if (!string.IsNullOrWhiteSpace(s) && s != "null") return s;
            }
        }
        return null;
    }

    #endregion

    #region 6. TAB 5: WRITE DATA FROM DB TO IOC & WORKFLOW (SUBMIT TO LEADER, SEND REPORT)

    public async Task<(bool Success, string Message)> SaveReportDataAsync(
        AuthSession session,
        string objId,
        string targetOrgId,
        string periodId,
        string topIndId,
        List<object> objSave)
    {
        if (!session.IsAuthenticated) return (false, "Chưa xác thực phiên đăng nhập");

        try
        {
            var tenantId = string.IsNullOrWhiteSpace(session.TenantId) ? "85" : session.TenantId;
            var orgId = string.IsNullOrWhiteSpace(targetOrgId) ? session.OrgId : targetOrgId;
            var normPeriod = NormalizePeriodForIoc(periodId);
            var jsonSaveStr = JsonSerializer.Serialize(objSave);
            var paramStrSave = $"{tenantId}${orgId}${normPeriod}${objId}${jsonSaveStr}$1${topIndId}";

            var savePayload = new RestServicePayload
            {
                Func = "ajaxCALL_SP_S",
                Params = new List<object?> { "FNC003_P220", paramStrSave },
                Fcode = "FNC003",
                Uuid = session.Uuid
            };

            using var request = new HttpRequestMessage(HttpMethod.Post, session.ApiUrl);
            request.Headers.Add("Cookie", session.CookieString);
            request.Headers.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
            request.Headers.Add("X-Requested-With", "XMLHttpRequest");
            request.Headers.Add("Accept", "*/*");
            request.Headers.Add("Origin", "https://baocao.hatinh.gov.vn");

            var json = JsonSerializer.Serialize(savePayload);
            request.Content = new StringContent(json, Encoding.UTF8, "text/plain");

            var response = await HttpClient.SendAsync(request);
            if (!response.IsSuccessStatusCode)
                return (false, $"Lỗi server HTTP {response.StatusCode}");

            var respText = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(respText);

            if (doc.RootElement.TryGetProperty("result", out var resProp))
            {
                string resStr = resProp.ValueKind == JsonValueKind.String ? resProp.GetString() ?? "" : resProp.GetRawText();
                if (!string.IsNullOrWhiteSpace(resStr))
                {
                    try
                    {
                        using var resDoc = JsonDocument.Parse(resStr);
                        var msgCode = GetString(resDoc.RootElement, "MSG_CODE", "0");
                        var msgText = GetString(resDoc.RootElement, "MSG_TEXT", "Thành công");

                        if (msgCode == "1")
                        {
                            return (true, $"Lưu thành công: {msgText}");
                        }
                        return (false, $"Hệ thống từ chối lưu (Mã {msgCode}): {msgText}");
                    }
                    catch
                    {
                        if (resStr.Contains("\"MSG_CODE\":\"1\"") || resStr.Contains("\"MSG_CODE\":1") || resStr.Contains("\"error_code\":0"))
                        {
                            return (true, "Lưu dữ liệu báo cáo thành công!");
                        }
                    }
                }
            }

            if (doc.RootElement.TryGetProperty("error_code", out var errCode) && errCode.GetInt32() == 0)
            {
                return (true, "Lưu dữ liệu báo cáo thành công!");
            }

            return (false, $"Phản hồi không xác định: {respText}");
        }
        catch (Exception ex)
        {
            return (false, $"Lỗi kết nối khi lưu báo cáo: {ex.Message}");
        }
    }

    public async Task<string?> GetInputGrantIdAsync(
        AuthSession session,
        string objId,
        string targetOrgId,
        string periodId,
        string? targetOrgCode = null,
        string? targetOrgName = null,
        string? assigningOrgId = null)
    {
        if (!session.IsAuthenticated || string.IsNullOrWhiteSpace(objId)) return null;

        var cleanObjId = NormalizeId(objId);
        var normPeriod = NormalizePeriodForIoc(periodId);
        var cleanTargetOrg = NormalizeId(targetOrgId);
        var cleanOrgCode = (targetOrgCode ?? "").Trim();
        var cleanOrgName = (targetOrgName ?? "").Trim();

        var tenantId = string.IsNullOrWhiteSpace(session.TenantId) ? "85" : session.TenantId;
        var assignOrgId = !string.IsNullOrWhiteSpace(assigningOrgId) ? assigningOrgId
            : string.IsNullOrWhiteSpace(session.OrgId) ? "3105323" : session.OrgId;

        // 1. Primary & most accurate: Query FNC019_S12_V3 (returns all units assigned this report for the period)
        try
        {
            var payloadS12 = new RestServicePayload
            {
                Func = "ajaxExecuteQueryO",
                Params = new List<object?> { "", "FNC019_S12_V3", null },
                Fcode = "FNC019",
                Uuid = session.Uuid,
                Options = new List<QueryOption>
                {
                    new() { Name = "[0]", Value = tenantId },
                    new() { Name = "[1]", Value = $",{cleanObjId}," },
                    new() { Name = "[2]", Value = assignOrgId },
                    new() { Name = "[3]", Value = "-1" },
                    new() { Name = "[4]", Value = "-1" },
                    new() { Name = "[5]", Value = normPeriod },
                    new() { Name = "[6]", Value = normPeriod },
                    new() { Name = "[7]", Value = "-1" },
                    new() { Name = "[8]", Value = "-1" },
                    new() { Name = "[9]", Value = "" }
                }
            };

            var rowsS12 = await ExecuteQueryAsync(session, payloadS12);
            if (rowsS12 != null && rowsS12.Count > 0)
            {
                foreach (var r in rowsS12)
                {
                    var rOrgId = NormalizeId(GetString(r, "ORG_ID", GetString(r, "org_id", "")));
                    var rOrgName = GetString(r, "ORG_NAME", GetString(r, "org_name", ""));
                    var rTimeId = NormalizePeriodForIoc(GetString(r, "TIME_ID", GetString(r, "time_id", "")));

                    if (!string.IsNullOrWhiteSpace(normPeriod) && !string.Equals(rTimeId, normPeriod, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    bool isMatch = false;
                    if (!string.IsNullOrWhiteSpace(cleanTargetOrg) && string.Equals(rOrgId, cleanTargetOrg, StringComparison.OrdinalIgnoreCase))
                    {
                        isMatch = true;
                    }
                    else if (!string.IsNullOrWhiteSpace(cleanOrgCode) && rOrgName.Contains(cleanOrgCode, StringComparison.OrdinalIgnoreCase))
                    {
                        isMatch = true;
                    }
                    else if (!string.IsNullOrWhiteSpace(cleanOrgName) && 
                             (rOrgName.Contains(cleanOrgName, StringComparison.OrdinalIgnoreCase) || cleanOrgName.Contains(rOrgName, StringComparison.OrdinalIgnoreCase)))
                    {
                        isMatch = true;
                    }

                    if (isMatch)
                    {
                        var rawGId = GetFirstNonEmptyVal(r, "INPUT_GRANT_ID", "ID", "id", "KEY", "key");
                        if (!string.IsNullOrWhiteSpace(rawGId))
                        {
                            var gId = NormalizeId(rawGId);
                            if (!string.IsNullOrWhiteSpace(gId)) return gId;
                        }
                    }
                }
            }
        }
        catch { }

        // 2. Fallback: Query FNC001_S13 (Direct assignment check)
        try
        {
            var payloadS13 = new RestServicePayload
            {
                Func = "ajaxExecuteQueryO",
                Params = new List<object?> { "", "FNC001_S13", null },
                Fcode = "FNC001",
                Uuid = session.Uuid,
                Options = new List<QueryOption>
                {
                    new() { Name = "[0]", Value = assignOrgId },
                    new() { Name = "[1]", Value = cleanObjId },
                    new() { Name = "[2]", Value = normPeriod }
                }
            };

            var rowsS13 = await ExecuteQueryAsync(session, payloadS13);
            if (rowsS13 != null && rowsS13.Count > 0)
            {
                foreach (var r in rowsS13)
                {
                    var rOrgId = NormalizeId(GetString(r, "ORG_ID", GetString(r, "org_id", "")));
                    var rOrgName = GetString(r, "ORG_NAME", GetString(r, "org_name", ""));
                    bool isMatch = (!string.IsNullOrWhiteSpace(cleanTargetOrg) && string.Equals(rOrgId, cleanTargetOrg, StringComparison.OrdinalIgnoreCase))
                                || (!string.IsNullOrWhiteSpace(cleanOrgName) && rOrgName.Contains(cleanOrgName, StringComparison.OrdinalIgnoreCase));
                    if (isMatch)
                    {
                        var rawGId = GetFirstNonEmptyVal(r, "INPUT_GRANT_ID", "ID", "id", "KEY");
                        if (!string.IsNullOrWhiteSpace(rawGId))
                        {
                            var gId = NormalizeId(rawGId);
                            if (!string.IsNullOrWhiteSpace(gId)) return gId;
                        }
                    }
                }
            }
        }
        catch { }

        // 3. Fallback: Query FNC002_S107_1 (Personal inbox query)
        try
        {
            var orgType = string.IsNullOrWhiteSpace(session.OrgType) ? "7" : session.OrgType;
            var targetQueryOrg = !string.IsNullOrWhiteSpace(cleanTargetOrg) ? cleanTargetOrg : assignOrgId;

            var payload = new RestServicePayload
            {
                Func = "ajaxExecuteQueryO",
                Params = new List<object?> { "", "FNC002_S107_1", null },
                Fcode = "FNC002",
                Uuid = session.Uuid,
                Options = new List<QueryOption>
                {
                    new() { Name = "[0]", Value = tenantId },
                    new() { Name = "[1]", Value = "-1" },
                    new() { Name = "[2]", Value = "-1" },
                    new() { Name = "[3]", Value = -1 },
                    new() { Name = "[4]", Value = -1 },
                    new() { Name = "[5]", Value = ",1," },
                    new() { Name = "[6]", Value = tenantId },
                    new() { Name = "[7]", Value = targetQueryOrg },
                    new() { Name = "[8]", Value = orgType },
                    new() { Name = "[9]", Value = -1 },
                    new() { Name = "[10]", Value = -1 },
                    new() { Name = "[11]", Value = targetQueryOrg },
                    new() { Name = "[12]", Value = tenantId },
                    new() { Name = "[13]", Value = session.UserId },
                    new() { Name = "[14]", Value = tenantId },
                    new() { Name = "[15]", Value = targetQueryOrg },
                    new() { Name = "[16]", Value = tenantId },
                    new() { Name = "[17]", Value = targetQueryOrg },
                    new() { Name = "[18]", Value = tenantId },
                    new() { Name = "[19]", Value = targetQueryOrg },
                    new() { Name = "[20]", Value = ",null," },
                    new() { Name = "[21]", Value = $",{session.UserId}," }
                }
            };

            var rows = await ExecuteQueryAsync(session, payload);
            if (rows != null && rows.Count > 0)
            {
                foreach (var r in rows)
                {
                    var rObjId = NormalizeId(GetString(r, "OBJ_ID"));
                    var rTimeId = NormalizePeriodForIoc(GetString(r, "TIME_ID"));
                    var rOrgId = NormalizeId(GetString(r, "ORG_ID", GetString(r, "RECEIPT_ID")));

                    if (string.Equals(rObjId, cleanObjId, StringComparison.OrdinalIgnoreCase))
                    {
                        if (string.IsNullOrWhiteSpace(normPeriod) || string.Equals(rTimeId, normPeriod, StringComparison.OrdinalIgnoreCase))
                        {
                            if (string.IsNullOrWhiteSpace(cleanTargetOrg) || string.Equals(rOrgId, cleanTargetOrg, StringComparison.OrdinalIgnoreCase))
                            {
                                var rawGId = GetFirstNonEmptyVal(r, "INPUT_GRANT_ID", "ID", "KEY");
                                if (!string.IsNullOrWhiteSpace(rawGId))
                                {
                                    var gId = NormalizeId(rawGId);
                                    if (!string.IsNullOrWhiteSpace(gId)) return gId;
                                }
                            }
                        }
                    }
                }
            }
        }
        catch { }

        return null;
    }

    public async Task<(bool Success, string Message, int SuccessCount)> SubmitReportsToLeaderBatchAsync(
        AuthSession session,
        List<string> inputGrantIds,
        string opinion = "")
    {
        if (!session.IsAuthenticated) return (false, "Chưa xác thực phiên đăng nhập", 0);
        if (inputGrantIds == null || inputGrantIds.Count == 0) return (false, "Không có mã phân bổ để trình lãnh đạo", 0);

        var validIds = inputGrantIds.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct().ToList();
        if (validIds.Count == 0) return (false, "Danh sách mã phân bổ không hợp lệ", 0);

        int successCount = 0;

        // 1. Primary: Batch via FNC002_P09 (IOC standard stored procedure for Trình lãnh đạo: State = 2)
        try
        {
            var idObjs = validIds.Select(id => new { ID = id }).ToList();
            var jsonIds = JsonSerializer.Serialize(idObjs);
            var paramStr = $"{jsonIds}$2${opinion}${session.UserId}";

            var p09Payload = new RestServicePayload
            {
                Func = "ajaxCALL_SP_I",
                Params = new List<object?> { "FNC002_P09", paramStr },
                Fcode = "FNC002",
                Uuid = session.Uuid
            };

            using var request = new HttpRequestMessage(HttpMethod.Post, session.ApiUrl);
            request.Headers.Add("Cookie", session.CookieString);
            request.Headers.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
            request.Headers.Add("X-Requested-With", "XMLHttpRequest");
            request.Content = new StringContent(JsonSerializer.Serialize(p09Payload), Encoding.UTF8, "text/plain");

            var response = await HttpClient.SendAsync(request);
            if (response.IsSuccessStatusCode)
            {
                var respContent = await response.Content.ReadAsStringAsync();
                if (respContent.Contains("\"result\": \"0\"") || respContent.Contains("\"result\": 0") || respContent.Contains("\"error_code\": 0"))
                {
                    successCount = validIds.Count;
                    return (true, $"Đã trình lãnh đạo thành công {successCount} báo cáo!", successCount);
                }
            }
        }
        catch { }

        // 2. Secondary fallback: FNC010_P19 (State = 2)
        try
        {
            var idObjs = validIds.Select(id => new { ID = id }).ToList();
            var jsonIds = JsonSerializer.Serialize(idObjs);
            var paramStr = $"{jsonIds}$2${opinion}${session.UserId}";

            var p19Payload = new RestServicePayload
            {
                Func = "ajaxCALL_SP_I",
                Params = new List<object?> { "FNC010_P19", paramStr },
                Fcode = "FNC010",
                Uuid = session.Uuid
            };

            using var request = new HttpRequestMessage(HttpMethod.Post, session.ApiUrl);
            request.Headers.Add("Cookie", session.CookieString);
            request.Headers.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
            request.Headers.Add("X-Requested-With", "XMLHttpRequest");
            request.Content = new StringContent(JsonSerializer.Serialize(p19Payload), Encoding.UTF8, "text/plain");

            var response = await HttpClient.SendAsync(request);
            if (response.IsSuccessStatusCode)
            {
                var respContent = await response.Content.ReadAsStringAsync();
                if (respContent.Contains("\"result\": \"0\"") || respContent.Contains("\"result\": 0") || respContent.Contains("\"error_code\": 0"))
                {
                    successCount = validIds.Count;
                    return (true, $"Đã trình lãnh đạo thành công {successCount} báo cáo!", successCount);
                }
            }
        }
        catch { }

        // 3. Fallback per report with FNC002_P09
        foreach (var grantId in validIds)
        {
            try
            {
                var idObj = new[] { new { ID = grantId } };
                var jsonIds = JsonSerializer.Serialize(idObj);
                var paramStr = $"{jsonIds}$2${opinion}${session.UserId}";
                var p09Payload = new RestServicePayload
                {
                    Func = "ajaxCALL_SP_I",
                    Params = new List<object?> { "FNC002_P09", paramStr },
                    Fcode = "FNC002",
                    Uuid = session.Uuid
                };

                using var request = new HttpRequestMessage(HttpMethod.Post, session.ApiUrl);
                request.Headers.Add("Cookie", session.CookieString);
                request.Headers.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
                request.Headers.Add("X-Requested-With", "XMLHttpRequest");
                request.Content = new StringContent(JsonSerializer.Serialize(p09Payload), Encoding.UTF8, "text/plain");

                var response = await HttpClient.SendAsync(request);
                if (response.IsSuccessStatusCode)
                {
                    var respContent = await response.Content.ReadAsStringAsync();
                    if (respContent.Contains("\"result\": \"0\"") || respContent.Contains("\"result\": 0") || respContent.Contains("\"error_code\": 0"))
                    {
                        successCount++;
                    }
                }
            }
            catch { }
        }

        return (successCount > 0, $"Đã trình lãnh đạo {successCount}/{validIds.Count} báo cáo.", successCount);
    }

    public async Task<(bool Success, string Message, int SuccessCount)> SendReportsBatchAsync(
        AuthSession session,
        List<string> inputGrantIds)
    {
        if (!session.IsAuthenticated) return (false, "Chưa xác thực phiên đăng nhập", 0);
        if (inputGrantIds == null || inputGrantIds.Count == 0) return (false, "Không có mã phân bổ để gửi báo cáo", 0);

        var validIds = inputGrantIds.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct().ToList();
        if (validIds.Count == 0) return (false, "Danh sách mã phân bổ không hợp lệ", 0);

        int successCount = 0;

        // 1. Primary: Batch via FNC002_P09 (IOC standard stored procedure for Gửi báo cáo: State = 3)
        try
        {
            var idObjs = validIds.Select(id => new { ID = id }).ToList();
            var jsonIds = JsonSerializer.Serialize(idObjs);
            var paramStr = $"{jsonIds}$3$${session.UserId}";

            var p09Payload = new RestServicePayload
            {
                Func = "ajaxCALL_SP_I",
                Params = new List<object?> { "FNC002_P09", paramStr },
                Fcode = "FNC002",
                Uuid = session.Uuid
            };

            using var request = new HttpRequestMessage(HttpMethod.Post, session.ApiUrl);
            request.Headers.Add("Cookie", session.CookieString);
            request.Headers.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
            request.Headers.Add("X-Requested-With", "XMLHttpRequest");
            request.Content = new StringContent(JsonSerializer.Serialize(p09Payload), Encoding.UTF8, "text/plain");

            var response = await HttpClient.SendAsync(request);
            if (response.IsSuccessStatusCode)
            {
                var respContent = await response.Content.ReadAsStringAsync();
                if (respContent.Contains("\"result\": \"0\"") || respContent.Contains("\"result\": 0") || respContent.Contains("\"error_code\": 0"))
                {
                    successCount = validIds.Count;
                    return (true, $"Đã gửi thành công {successCount} báo cáo lên cấp trên!", successCount);
                }
            }
        }
        catch { }

        // 2. Secondary fallback: FNC010_P19 (State = 3)
        try
        {
            var idObjs = validIds.Select(id => new { ID = id }).ToList();
            var jsonIds = JsonSerializer.Serialize(idObjs);
            var paramStr = $"{jsonIds}$3$${session.UserId}";

            var p19Payload = new RestServicePayload
            {
                Func = "ajaxCALL_SP_I",
                Params = new List<object?> { "FNC010_P19", paramStr },
                Fcode = "FNC010",
                Uuid = session.Uuid
            };

            using var request = new HttpRequestMessage(HttpMethod.Post, session.ApiUrl);
            request.Headers.Add("Cookie", session.CookieString);
            request.Headers.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
            request.Headers.Add("X-Requested-With", "XMLHttpRequest");
            request.Content = new StringContent(JsonSerializer.Serialize(p19Payload), Encoding.UTF8, "text/plain");

            var response = await HttpClient.SendAsync(request);
            if (response.IsSuccessStatusCode)
            {
                var respContent = await response.Content.ReadAsStringAsync();
                if (respContent.Contains("\"result\": \"0\"") || respContent.Contains("\"result\": 0") || respContent.Contains("\"error_code\": 0"))
                {
                    successCount = validIds.Count;
                    return (true, $"Đã gửi thành công {successCount} báo cáo lên cấp trên!", successCount);
                }
            }
        }
        catch { }

        // 3. Fallback per report with FNC002_P09
        foreach (var grantId in validIds)
        {
            try
            {
                var idObj = new[] { new { ID = grantId } };
                var jsonIds = JsonSerializer.Serialize(idObj);
                var paramStr = $"{jsonIds}$3$${session.UserId}";
                var p09Payload = new RestServicePayload
                {
                    Func = "ajaxCALL_SP_I",
                    Params = new List<object?> { "FNC002_P09", paramStr },
                    Fcode = "FNC002",
                    Uuid = session.Uuid
                };

                using var request = new HttpRequestMessage(HttpMethod.Post, session.ApiUrl);
                request.Headers.Add("Cookie", session.CookieString);
                request.Headers.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
                request.Headers.Add("X-Requested-With", "XMLHttpRequest");
                request.Content = new StringContent(JsonSerializer.Serialize(p09Payload), Encoding.UTF8, "text/plain");

                var response = await HttpClient.SendAsync(request);
                if (response.IsSuccessStatusCode)
                {
                    var respContent = await response.Content.ReadAsStringAsync();
                    if (respContent.Contains("\"result\": \"0\"") || respContent.Contains("\"result\": 0") || respContent.Contains("\"error_code\": 0"))
                    {
                        successCount++;
                    }
                }
            }
            catch { }
        }

        return (successCount > 0, $"Đã gửi {successCount}/{validIds.Count} báo cáo lên cấp trên.", successCount);
    }

    public Task<List<JsonElement>?> ExecuteQueryDirectAsync(AuthSession session, RestServicePayload payload) => ExecuteQueryAsync(session, payload);
    public static string CalculatePreTimeIdStatic(string timeId, string submitType) => CalculatePreTimeId(timeId, submitType);
    public static string ResolveSubmitTypeStatic(string periodTypeName, string periodId) => ResolveSubmitType(periodTypeName, periodId);

    #endregion

    #region 7. TAB 6: NOTIFICATION MANAGEMENT (ADM023: S05, I10, U11)

    public async Task<List<NotificationItem>> FetchNotificationsAsync(
        AuthSession session,
        string orgId = "-1",
        string userId = "-1",
        string dateFrom = "01/01/1990",
        string dateTo = "",
        string readType = "0")
    {
        if (string.IsNullOrWhiteSpace(dateTo))
        {
            dateTo = DateTime.Now.ToString("dd/MM/yyyy");
        }
        if (string.IsNullOrWhiteSpace(readType) || readType == "-1")
        {
            readType = "0";
        }

        var org = string.IsNullOrWhiteSpace(session.OrgId) ? "3105323" : session.OrgId;
        var user = string.IsNullOrWhiteSpace(session.UserId) ? "221849" : session.UserId;
        var tenant = string.IsNullOrWhiteSpace(session.TenantId) ? "85" : session.TenantId;

        var options = new List<QueryOption>
        {
            new() { Name = "[0]", Value = org },
            new() { Name = "[1]", Value = tenant },
            new() { Name = "[2]", Value = user },
            new() { Name = "[3]", Value = userId },
            new() { Name = "[4]", Value = userId },
            new() { Name = "[5]", Value = orgId },
            new() { Name = "[6]", Value = orgId },
            new() { Name = "[7]", Value = dateFrom },
            new() { Name = "[8]", Value = dateTo },
            new() { Name = "[9]", Value = user },
            new() { Name = "[10]", Value = readType },
            new() { Name = "[11]", Value = readType },
            new() { Name = "[12]", Value = tenant },
            new() { Name = "[13]", Value = user },
            new() { Name = "[14]", Value = tenant },
            new() { Name = "[15]", Value = user }
        };

        var payload = new RestServicePayload
        {
            Func = "ajaxExecuteQueryO",
            Params = new List<object?> { "", "ADM023_S05", null },
            Options = options,
            Fcode = "ADM023",
            Uuid = session.Uuid
        };

        var jsonElements = await ExecuteQueryAsync(session, payload);
        var result = new List<NotificationItem>();
        if (jsonElements == null || jsonElements.Count == 0) return result;

        foreach (var elem in jsonElements)
        {
            try
            {
                var item = JsonSerializer.Deserialize<NotificationItem>(elem.GetRawText());
                if (item != null && !string.IsNullOrWhiteSpace(item.MsgIdString))
                {
                    result.Add(item);
                }
            }
            catch { }
        }

        return result;
    }

    public async Task<bool> SyncNotificationsAsync(AuthSession session)
    {
        var org = string.IsNullOrWhiteSpace(session.OrgId) ? "3105323" : session.OrgId;
        var user = string.IsNullOrWhiteSpace(session.UserId) ? "221849" : session.UserId;
        var tenant = string.IsNullOrWhiteSpace(session.TenantId) ? "85" : session.TenantId;

        var options = new List<QueryOption>
        {
            new() { Type = "[I]", Value = user },
            new() { Type = "[I]", Value = tenant },
            new() { Type = "[I]", Value = org },
            new() { Type = "[I]", Value = tenant },
            new() { Type = "[I]", Value = user }
        };

        var payload = new RestServicePayload
        {
            Func = "executeSQL",
            Params = new List<object?> { "", "ADM023_I10" },
            Options = options,
            Fcode = "ADM023",
            Uuid = session.Uuid
        };

        var resp = await PostRestAsync(session, payload);
        return resp.IsSuccess;
    }

    public async Task<(bool Success, int DeletedCount, string ErrorMessage)> DeleteNotificationsBatchAsync(
        AuthSession session,
        IEnumerable<string> msgIds)
    {
        var idList = msgIds.Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
        if (idList.Count == 0) return (true, 0, string.Empty);

        var user = string.IsNullOrWhiteSpace(session.UserId) ? "221849" : session.UserId;
        var tenant = string.IsNullOrWhiteSpace(session.TenantId) ? "85" : session.TenantId;
        var msgStr = "," + string.Join(",", idList) + ",";
        var options = new List<QueryOption>
        {
            new() { Type = "[I]", Value = user },
            new() { Type = "[I]", Value = tenant },
            new() { Type = "[S]", Value = msgStr }
        };

        var payload = new RestServicePayload
        {
            Func = "executeSQL",
            Params = new List<object?> { "", "ADM023_U11" },
            Options = options,
            Fcode = "ADM023",
            Uuid = session.Uuid
        };

        var resp = await PostRestAsync(session, payload);
        if (resp.IsSuccess)
        {
            return (true, idList.Count, string.Empty);
        }

        return (false, 0, resp.RawResponse);
    }

    #endregion

}
