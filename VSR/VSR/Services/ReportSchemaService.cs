using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using VSR.Helpers;
using VSR.Models;

namespace VSR.Services;

public sealed class ReportSchemaService
{

    /// <summary>
    /// Lấy danh sách các cột động theo cấu trúc của báo cáo (FNC003_S13 + FNC003_S315 / FNC003_S312)
    /// </summary>
    /// <summary>
    /// Dựng đường dẫn nhóm header cha cho từng cột từ danh sách phẳng của IOC (sắp theo IDX, độ sâu LVL).
    /// Cha của một dòng là dòng gần nhất phía trước có LVL nhỏ hơn đúng một bậc.
    /// </summary>
    internal static Dictionary<string, IReadOnlyList<string>> BuildGroupPaths(IReadOnlyList<System.Text.Json.JsonElement> rows)
    {
        var result = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        var ordered = rows
            .Select((row, position) => (row, position, idx: int.TryParse(IocResponse.GetString(row, "IDX"), out var i) ? i : int.MaxValue))
            .OrderBy(x => x.idx).ThenBy(x => x.position)
            .Select(x => x.row)
            .ToList();
        var stack = new List<string>();
        foreach (var row in ordered)
        {
            if (!int.TryParse(IocResponse.GetString(row, "LVL"), out var level) || level < 1) level = 1;
            while (stack.Count > level - 1) stack.RemoveAt(stack.Count - 1);
            while (stack.Count < level - 1) stack.Add(string.Empty);
            var name = IocResponse.GetFirstNonEmpty(row, "SHORT_NAME", "ATTR_NAME", "NAME", "TITLE");
            var attrId = IocResponse.GetString(row, "ATTR_ID");
            if (!string.IsNullOrEmpty(attrId))
                result[attrId] = stack.Where(n => !string.IsNullOrWhiteSpace(n)).ToList();
            stack.Add(name);
        }
        return result;
    }

    public async Task<(List<ColumnHeaderInfo> Headers, bool IsUnitVisible, bool IsSttVisible, bool IsCodeVisible, double NameWidth, double SttWidth, double CodeWidth, double UnitWidth)> GetReportHeadersAsync(AuthSession session, string objId, string attrId, int? defaultDecimalDigits = null, bool strict = false)
    {
        var headers = new List<ColumnHeaderInfo>();
        bool isUnitVisible = true;
        bool isSttVisible = true;
        bool isCodeVisible = false;
        double nameWidth = 400;
        double sttWidth = 65;
        double codeWidth = 180;
        double unitWidth = 110;
        int? s101DecPlaces = null;
        if (!session.IsAuthenticated) return (headers, isUnitVisible, isSttVisible, isCodeVisible, nameWidth, sttWidth, codeWidth, unitWidth);

        try
        {
            var tenantId = session.TenantId;

            // FNC003_S13 (sqlGetAttrHidden) lấy ID thuộc tính ẩn: gửi cùng lúc với S101 vì hai truy vấn độc lập.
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

            var s13Task = IocResponse.ExecuteRestServiceQueryAsync(session, s13Payload);

            // 0. Gọi FNC003_S101 để trích xuất cấu hình hiển thị cột gốc của biểu mẫu (INDEX_SHOW, IND_CODE_SHOW, IND_UNIT_SHOW, Cấu hình số thập phân)
            try
            {
                var s101Payload = new RestServicePayload
                {
                    Func = "ajaxExecuteQueryO",
                    Params = new List<object?> { "", "FNC003_S101", null },
                    Fcode = "FNC003",
                    Uuid = session.Uuid,
                    Options = new List<QueryOption>
                    {
                        new() { Name = "[0]", Value = objId },
                        new() { Name = "[1]", Value = tenantId }
                    }
                };
                var s101Rows = await IocResponse.ExecuteRestServiceQueryAsync(session, s101Payload);
                if (s101Rows.Count > 0)
                {
                    var s101 = s101Rows[0];
                    if (double.TryParse(IocResponse.GetString(s101, "INDEX_WIDTH"), out var iw) && iw >= 30) sttWidth = iw;
                    if (double.TryParse(IocResponse.GetString(s101, "IND_CODE_WIDTH"), out var cw) && cw >= 30) codeWidth = cw;
                    if (double.TryParse(IocResponse.GetString(s101, "IND_UNIT_WIDTH"), out var uw) && uw >= 30) unitWidth = uw;
                    if (double.TryParse(IocResponse.GetString(s101, "IND_NAME_WIDTH"), out var nw) && nw >= 50) nameWidth = nw;

                    var s101Dec = IocResponse.GetFirstNonEmpty(s101, "DECIMAL_PLACES", "DECIMAL_DIGITS", "DECIMAL_DIGIT", "DEC_NUM", "DEC_PLACE", "SCALE", "ROUND", "DECIMAL_CONFIG", "NUM_DECIMAL", "DECIMAL_NUM", "DECIMAL", "NUM_DIGIT", "DEC_DIGIT", "CONFIG_DECIMAL", "DECIMAL_SETTING", "DATA_SCALE", "PRECISION");
                    if (int.TryParse(s101Dec, out var sDec) && sDec >= 0)
                    {
                        s101DecPlaces = Math.Clamp(sDec, 0, 10);
                    }
                }
            }
            // Display preferences are optional, even during aggregation. Actual
            // writable columns below must still load successfully in strict mode.
            catch { }

            // 1. Kết quả FNC003_S13 (sqlGetAttrHidden) đã được gửi song song với S101 ở trên.
            var s13Rows = await s13Task;
            var hiddenAttrIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var hiddenList = new List<string>();

            foreach (var r in s13Rows)
            {
                var hId = IocResponse.GetString(r, "ATTR_ID");
                var hCode = IocResponse.GetFirstNonEmpty(r, "ATTR_CODE", "CODE", "FIELD", "FLD_CODE");
                var hName = IocResponse.GetFirstNonEmpty(r, "ATTR_NAME", "NAME", "SHORT_NAME", "TITLE").ToLower();
                if (!string.IsNullOrWhiteSpace(hId) && hId != "null")
                {
                    hiddenAttrIds.Add(hId);
                    hiddenList.Add(hId);
                }
                // Như IOC web: cột mặc định xác định theo ATTR_CODE; chỉ dò theo tên (khớp đúng) khi không có mã.
                if (IsDefaultColumn(hCode, hName, DefaultColumnKind.Unit))
                {
                    isUnitVisible = false;
                }
                if (IsDefaultColumn(hCode, hName, DefaultColumnKind.Stt))
                {
                    isSttVisible = false;
                }
                if (IsDefaultColumn(hCode, hName, DefaultColumnKind.Code))
                {
                    isCodeVisible = false;
                }
            }

            string hiddenStr = hiddenList.Count > 0 ? $",{string.Join(",", hiddenList)}," : "";

            // 2. Call FNC003_S315 (if hidden attributes exist) or FNC003_S312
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

            var headerRows = await IocResponse.ExecuteRestServiceQueryAsync(session, headerPayload);
            if (headerRows.Count == 0 && !string.IsNullOrWhiteSpace(hiddenStr))
            {
                // Fallback to FNC003_S312 if FNC003_S315 returned 0 rows
                try
                {
                    var fallbackPayload = new RestServicePayload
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
                    var s312Rows = await IocResponse.ExecuteRestServiceQueryAsync(session, fallbackPayload);
                    if (s312Rows.Count > 0)
                        headerRows = s312Rows;
                }
                catch when (!strict) { }
            }

            bool isSttFound = false;
            bool isUnitFound = false;
            bool isCodeFound = false;

            var groupPaths = BuildGroupPaths(headerRows);

            // Filter leaf headers that are visible and not hidden
            foreach (var h in headerRows)
            {
                var isLeaf = IocResponse.GetFirstNonEmpty(h, "IS_LEAF", "CNT_LEAF");
                if (isLeaf != "1" && isLeaf != "1.0") continue;

                var isHidden = IocResponse.GetString(h, "IS_HIDDEN", "0");
                var visible = IocResponse.GetString(h, "VISIBLE", "1");
                var isHideField = IocResponse.GetString(h, "IS_HIDE", "0");
                var isShowField = IocResponse.GetString(h, "IS_SHOW", "1");
                var showField = IocResponse.GetString(h, "SHOW", "1");
                var statusField = IocResponse.GetString(h, "STATUS", "1");
                var colAttrId = IocResponse.GetString(h, "ATTR_ID");
                var colWidthStr = IocResponse.GetString(h, "COL_WIDTH", "0");
                _ = double.TryParse(colWidthStr, out var w);

                var isHide = isHidden == "1" || isHidden.Equals("true", StringComparison.OrdinalIgnoreCase) ||
                             visible == "0" || visible.Equals("false", StringComparison.OrdinalIgnoreCase) ||
                             isHideField == "1" || isHideField.Equals("true", StringComparison.OrdinalIgnoreCase) ||
                             isShowField == "0" || isShowField.Equals("false", StringComparison.OrdinalIgnoreCase) ||
                             showField == "0" || showField.Equals("false", StringComparison.OrdinalIgnoreCase) ||
                             statusField == "0" ||
                             hiddenAttrIds.Contains(colAttrId);

                var attrCode = IocResponse.GetFirstNonEmpty(h, "ATTR_CODE", "CODE", "FIELD", "FLD_CODE");
                var attrName = IocResponse.GetFirstNonEmpty(h, "SHORT_NAME", "ATTR_NAME", "NAME", "TITLE");
                var attrNameLower = attrName.ToLower();

                bool isSttCol = IsDefaultColumn(attrCode, attrNameLower, DefaultColumnKind.Stt);
                bool isUnitCol = IsDefaultColumn(attrCode, attrNameLower, DefaultColumnKind.Unit);
                bool isCodeCol = IsDefaultColumn(attrCode, attrNameLower, DefaultColumnKind.Code);
                bool isNameCol = IsDefaultColumn(attrCode, attrNameLower, DefaultColumnKind.Name);

                if (isSttCol)
                {
                    isSttFound = true;
                    isSttVisible = !isHide;
                    if (w >= 40) sttWidth = w;
                    continue;
                }
                if (isUnitCol)
                {
                    isUnitFound = true;
                    isUnitVisible = !isHide;
                    if (w >= 50) unitWidth = w;
                    continue;
                }
                if (isCodeCol)
                {
                    isCodeFound = true;
                    isCodeVisible = !isHide;
                    if (w >= 50) codeWidth = w;
                    continue;
                }
                if (isNameCol)
                {
                    if (w >= 80) nameWidth = w;
                    continue;
                }

                if (isHide) continue;

                var fldCode = IocResponse.GetString(h, "FLD_CODE");
                var field = IocResponse.GetString(h, "FIELD");

                var rawDataType = IocResponse.GetFirstNonEmpty(h, "DATA_TYPE", "DATA_TYPE_ID", "ATTR_TYPE", "FIELD_TYPE", "TYPE", "");
                var rawAlign = IocResponse.GetFirstNonEmpty(h, "ALIGN", "TEXT_ALIGN", "ALIGNMENT", "");
                var rawFontSize = IocResponse.GetFirstNonEmpty(h, "FONT_SIZE", "SIZE", "12");
                _ = double.TryParse(rawFontSize, out var fontSize);
                if (fontSize <= 0) fontSize = 12;

                var rawDec = IocResponse.GetFirstNonEmpty(h, "DECIMAL_PLACES", "DECIMAL_DIGITS", "DECIMAL_DIGIT", "DEC_NUM", "DEC_PLACE", "SCALE", "ROUND", "DECIMAL_CONFIG", "NUM_DECIMAL", "DECIMAL_NUM", "DECIMAL", "NUM_DIGIT", "DEC_DIGIT", "CONFIG_DECIMAL", "DECIMAL_SETTING", "DATA_SCALE", "PRECISION");
                int decPlaces = 4;
                if (int.TryParse(rawDec, out var parsedDec) && parsedDec >= 0)
                {
                    decPlaces = Math.Clamp(parsedDec, 0, 10);
                }
                else if (s101DecPlaces.HasValue)
                {
                    decPlaces = s101DecPlaces.Value;
                }
                else if (defaultDecimalDigits.HasValue)
                {
                    decPlaces = defaultDecimalDigits.Value;
                }

                // Tên trường khác nhau giữa các cấu hình IOC. Giá trị 0/thiếu nghĩa là
                // không giới hạn từ API, nên áp dụng mức an toàn 1.000 ký tự theo yêu cầu UI.
                var rawMaxLength = IocResponse.GetFirstNonEmpty(h,
                    "MAX_LENGTH", "MAX_LEN", "MAXLENGTH", "DATA_LENGTH", "DATA_LEN",
                    "FIELD_LENGTH", "COLUMN_LENGTH", "ATTR_LENGTH", "CHAR_LENGTH",
                    "CHARACTER_MAXIMUM_LENGTH", "MAX_CHAR", "MAX_CHARS", "LENGTH");
                var maxLength = int.TryParse(rawMaxLength, out var parsedMaxLength) && parsedMaxLength > 0
                    ? parsedMaxLength
                    : 1000;

                string resolvedDataType = "Real";
                var dtLower = rawDataType.ToLower();
                if (dtLower == "1" || dtLower.Contains("nguyên") || dtLower.Contains("integer") || dtLower.Contains("int"))
                {
                    resolvedDataType = "Integer";
                }
                else if (dtLower == "3" || dtLower.Contains("chuỗi") || dtLower.Contains("string") || dtLower.Contains("text") || dtLower.Contains("varchar") || dtLower.Contains("char") || dtLower.Contains("date"))
                {
                    resolvedDataType = "String";
                }
                else if (dtLower == "2" || dtLower.Contains("thực") || dtLower.Contains("real") || dtLower.Contains("float") || dtLower.Contains("double") || dtLower.Contains("decimal") || dtLower.Contains("number"))
                {
                    resolvedDataType = "Real";
                }

                string resolvedAlign = "Right";
                var alLower = rawAlign.ToLower();
                if (alLower == "1" || alLower.Contains("left") || alLower.Contains("trái"))
                {
                    resolvedAlign = "Left";
                }
                else if (alLower == "2" || alLower.Contains("center") || alLower.Contains("giữa"))
                {
                    resolvedAlign = "Center";
                }
                else if (alLower == "3" || alLower.Contains("right") || alLower.Contains("phải"))
                {
                    resolvedAlign = "Right";
                }
                else
                {
                    resolvedAlign = resolvedDataType == "String" ? "Left" : "Right";
                }

                headers.Add(new ColumnHeaderInfo
                {
                    AttrId = colAttrId,
                    AttrCode = !string.IsNullOrWhiteSpace(attrCode) ? attrCode : "CTKTXH",
                    FldCode = fldCode,
                    HeaderName = !string.IsNullOrWhiteSpace(attrName) ? attrName : "Giá trị",
                    Field = !string.IsNullOrWhiteSpace(field) ? field : fldCode,
                    ColWidth = w > 50 ? w : (resolvedDataType == "String" ? 220 : 150),
                    DataType = resolvedDataType,
                    DecimalDigits = decPlaces,
                    MaxLength = maxLength,
                    Align = resolvedAlign,
                    FontSize = fontSize,
                    GroupPath = groupPaths.TryGetValue(colAttrId, out var path) ? path : Array.Empty<string>(),
                    Formula = IocResponse.GetString(h, "FORMULA").Trim()
                });
            }

            if (headerRows.Count > 0)
            {
                if (!isSttFound) isSttVisible = false;
                if (!isUnitFound) isUnitVisible = false;
                if (!isCodeFound) isCodeVisible = false;
            }
        }
        catch (Exception ex) when (!strict)
        {
            System.Diagnostics.Debug.WriteLine($"Lỗi lấy header động: {ex.Message}");
        }

        if (strict && headers.Count == 0)
            throw new InvalidOperationException("Không tải được cấu trúc cột từ IOC; đã dừng tổng hợp, chưa lưu dữ liệu.");

        // If no dynamic columns returned from API, fallback to default 1 "Giá trị" column
        if (headers.Count == 0)
        {
            headers.Add(new ColumnHeaderInfo
            {
                AttrId = attrId,
                AttrCode = "CTKTXH",
                FldCode = "FN01",
                HeaderName = "Giá trị",
                Field = "FN01",
                ColWidth = 160,
                DataType = "Real",
                DecimalDigits = s101DecPlaces ?? defaultDecimalDigits ?? 4,
                Align = "Right",
                FontSize = 12
            });
        }

        return (headers, isUnitVisible, isSttVisible, isCodeVisible, nameWidth, sttWidth, codeWidth, unitWidth);
    }

    internal enum DefaultColumnKind { Stt, Code, Name, Unit }

    /// <summary>
    /// Cột mặc định (STT, Mã, Tên chỉ tiêu, Đơn vị tính) được nhận diện theo ATTR_CODE như IOC web (RN, IND_CODE, IND_NAME, IND_UNIT).
    /// Chỉ khi cột không có mã mới dò theo tên, và phải KHỚP ĐÚNG tên — tránh nuốt cột thường như "Tên nhóm nhiệm vụ", "Mã số thuế", "Thứ tự ưu tiên".
    /// </summary>
    internal static bool IsDefaultColumn(string? attrCode, string? attrName, DefaultColumnKind kind)
    {
        var code = (attrCode ?? "").Trim();
        if (code.Length > 0)
            return kind switch
            {
                DefaultColumnKind.Stt => code.Equals("RN", StringComparison.OrdinalIgnoreCase) || code.Equals("STT", StringComparison.OrdinalIgnoreCase)
                    || code.Equals("IND_INDEX", StringComparison.OrdinalIgnoreCase) || code.Equals("ORDER_BY", StringComparison.OrdinalIgnoreCase)
                    || code.Equals("STT_DISPLAY", StringComparison.OrdinalIgnoreCase) || code.Equals("INDEX", StringComparison.OrdinalIgnoreCase),
                DefaultColumnKind.Code => code.Equals("IND_CODE", StringComparison.OrdinalIgnoreCase) || code.Equals("CODE", StringComparison.OrdinalIgnoreCase),
                DefaultColumnKind.Name => code.Equals("IND_NAME", StringComparison.OrdinalIgnoreCase) || code.Equals("NAME", StringComparison.OrdinalIgnoreCase),
                DefaultColumnKind.Unit => code.Equals("IND_UNIT", StringComparison.OrdinalIgnoreCase) || code.Equals("UNIT", StringComparison.OrdinalIgnoreCase),
                _ => false
            };
        var name = System.Text.RegularExpressions.Regex.Replace((attrName ?? "").Trim().ToLowerInvariant(), @"\s+", " ");
        return kind switch
        {
            DefaultColumnKind.Stt => name is "stt" or "số thứ tự" or "so thu tu" or "thứ tự" or "thu tu",
            DefaultColumnKind.Code => name is "mã chỉ tiêu" or "ma chi tieu" or "mã số" or "ma so" or "mã",
            DefaultColumnKind.Name => name is "tên chỉ tiêu" or "ten chi tieu" or "tên nhiệm vụ" or "ten nhiem vu" or "nhiệm vụ" or "nhiem vu" or "tên chỉ tiêu / nhiệm vụ" or "chỉ tiêu",
            DefaultColumnKind.Unit => name is "đơn vị tính" or "don vi tinh" or "đvt" or "dvt",
            _ => false
        };
    }
}
