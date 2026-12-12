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

internal static class IndicatorFormulaEngine
{

    internal static void RecalculateParentSums(List<IndicatorItem> indicators, List<ColumnHeaderInfo> headers)
    {
        if (indicators.Count == 0 || headers.Count == 0) return;

        var codeMap = new Dictionary<string, IndicatorItem>(StringComparer.OrdinalIgnoreCase);
        foreach (var ind in indicators)
        {
            if (!string.IsNullOrWhiteSpace(ind.IndCode))
                codeMap[ind.IndCode] = ind;
            if (!string.IsNullOrWhiteSpace(ind.IndId))
                codeMap[ind.IndId] = ind;
            if (!string.IsNullOrWhiteSpace(ind.FieldId))
                codeMap[ind.FieldId] = ind;
        }

        var childrenByParent = indicators
            .Where(i => !string.IsNullOrWhiteSpace(i.ParentId))
            .GroupBy(i => i.ParentId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        var orderedIndicators = indicators
            .OrderByDescending(i => i.Level)
            .ThenByDescending(i => i.Stt)
            .ToList();

        foreach (var col in headers)
        {
            var colKey = col.FldCode;
            foreach (var ind in orderedIndicators)
            {
                if (ind.IsCellReadOnly(colKey)) continue;

                if (ind.IsHeader)
                {
                    ind.SetColumnValue(colKey, "");
                    continue;
                }

                // 1. Nếu chỉ tiêu có FORMULA
                if (ind.HasFormula)
                {
                    var (calculatedVal, hasAnyInput) = EvaluateFormula(ind.Formula, codeMap, colKey);
                    if (hasAnyInput && calculatedVal.HasValue)
                    {
                        var formatted = VietnameseNumberHelper.FormatVietnameseDouble(calculatedVal.Value);
                        ind.SetColumnValue(colKey, formatted);
                    }
                    else
                    {
                        ind.SetColumnValue(colKey, "");
                    }
                    continue;
                }

                // 2. Nếu là chỉ tiêu tính toán phân cấp cha con (3: SUM, 4: AVG, 5: MAX, 6: MIN)
                if (ind.IndType == "3" || ind.IndType == "4" || ind.IndType == "5" || ind.IndType == "6")
                {
                    if (childrenByParent.TryGetValue(ind.IndId, out var children) && children.Count > 0)
                    {
                        var childValues = new List<double>();
                        int childWithValueCount = 0;

                        foreach (var child in children)
                        {
                            var raw = child.GetColumnValue(colKey);
                            if (!string.IsNullOrWhiteSpace(raw) && raw != "-")
                            {
                                var clean = VietnameseNumberHelper.ToStandardDecimalString(raw);
                                if (double.TryParse(clean, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var d))
                                {
                                    childValues.Add(d);
                                    childWithValueCount++;
                                }
                            }
                        }

                        if (childWithValueCount == 0)
                        {
                            ind.SetColumnValue(colKey, "");
                            continue;
                        }

                        double result = ind.IndType switch
                        {
                            "4" => childValues.Average(),
                            "5" => childValues.Max(),
                            "6" => childValues.Min(),
                            _ => childValues.Sum()
                        };

                        var formatted = VietnameseNumberHelper.FormatVietnameseDouble(result);
                        ind.SetColumnValue(colKey, formatted);
                    }
                }
            }
        }
    }

    /// <summary>
    /// Áp công thức cột của biểu mẫu IOC (ví dụ <c>{TT012} + {TT013}</c>) cho từng hàng nhập liệu.
    /// Biến là mã thuộc tính (ATTR_CODE) của cột khác trên cùng hàng. Cột có công thức hợp lệ được khóa
    /// (chỉ đọc) trên mọi hàng dữ liệu và luôn được tính lại; công thức tham chiếu biến không hỗ trợ
    /// (ví dụ <c>{pre#...}</c>) hoặc mã không tồn tại thì bỏ qua, cột vẫn nhập tay.
    /// </summary>
    internal static void ApplyColumnFormulas(IReadOnlyList<IndicatorItem> indicators, IReadOnlyList<ColumnHeaderInfo> headers)
    {
        var formulaColumns = headers.Where(h => h.HasColumnFormula).ToList();
        if (formulaColumns.Count == 0) return;

        var fldByAttr = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var h in headers)
            if (!string.IsNullOrWhiteSpace(h.AttrCode) && !string.IsNullOrWhiteSpace(h.FldCode))
                fldByAttr[h.AttrCode] = h.FldCode;

        var variable = new Regex(@"\{([^{}]+)\}");
        var active = new List<(ColumnHeaderInfo Column, string Expression, List<string> Vars)>();
        foreach (var column in formulaColumns)
        {
            var vars = variable.Matches(column.Formula).Select(m => m.Groups[1].Value.Trim()).ToList();
            if (vars.Count == 0 || vars.Any(v => !fldByAttr.ContainsKey(v) || v.Equals(column.AttrCode, StringComparison.OrdinalIgnoreCase)))
                continue;
            active.Add((column, column.Formula, vars));
        }
        if (active.Count == 0) return;

        // Cột công thức có thể dùng cột công thức khác: tính lặp tối đa số cột để ổn định thứ tự phụ thuộc.
        for (var pass = 0; pass < active.Count; pass++)
        {
            foreach (var row in indicators)
            {
                if (row.IsHeader) continue;
                foreach (var (column, expression, vars) in active)
                {
                    row.MarkCellReadOnly(column.FldCode);
                    row.SetColumnValue(column.FldCode, EvaluateColumnFormula(row, expression, vars, fldByAttr));
                }
            }
        }
    }

    internal static string EvaluateColumnFormula(IndicatorItem row, string formula, IReadOnlyList<string> vars, IReadOnlyDictionary<string, string> fldByAttr)
    {
        var expression = formula;
        var hasInput = false;
        foreach (var name in vars.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            double value = 0;
            var raw = row.GetColumnValue(fldByAttr[name]);
            if (!string.IsNullOrWhiteSpace(raw) && raw != "-")
            {
                hasInput = true;
                var clean = VietnameseNumberHelper.ToStandardDecimalString(raw);
                double.TryParse(clean, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out value);
            }
            // "*1.0" ép phép chia thành số thực, tránh chia nguyên của DataTable.Compute.
            expression = Regex.Replace(expression, @"\{\s*" + Regex.Escape(name) + @"\s*\}",
                "(" + value.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "*1.0)", RegexOptions.IgnoreCase);
        }
        if (!hasInput) return string.Empty;

        try
        {
            var computed = new System.Data.DataTable().Compute(expression, "");
            var result = Convert.ToDouble(computed, System.Globalization.CultureInfo.InvariantCulture);
            if (double.IsNaN(result) || double.IsInfinity(result)) return string.Empty;
            return VietnameseNumberHelper.FormatVietnameseDouble(result);
        }
        catch
        {
            return string.Empty;
        }
    }

    internal static (double? Value, bool HasAnyInput) EvaluateFormula(string formula, Dictionary<string, IndicatorItem> codeMap, string colKey)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(formula)) return (null, false);

            var pattern = @"[\{\[]([^{}\[\]]+)[\}\]]";
            var matches = System.Text.RegularExpressions.Regex.Matches(formula, pattern);
            if (matches.Count == 0) return (null, false);

            bool hasAnyInput = false;
            string expr = formula;

            foreach (System.Text.RegularExpressions.Match match in matches)
            {
                var varCode = match.Groups[1].Value.Trim();
                double val = 0;

                if (codeMap.TryGetValue(varCode, out var targetInd))
                {
                    var raw = targetInd.GetColumnValue(colKey);
                    if (!string.IsNullOrWhiteSpace(raw) && raw != "-")
                    {
                        hasAnyInput = true;
                        var clean = VietnameseNumberHelper.ToStandardDecimalString(raw);
                        double.TryParse(clean, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out val);
                    }
                }

                expr = expr.Replace(match.Value, val.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }

            if (!hasAnyInput) return (null, false);

            var dt = new System.Data.DataTable();
            var computed = dt.Compute(expr, "");
            if (computed != null)
            {
                double result;
                try
                {
                    result = System.Convert.ToDouble(computed, System.Globalization.CultureInfo.InvariantCulture);
                }
                catch
                {
                    if (!double.TryParse(computed.ToString(), System.Globalization.NumberStyles.Any,
                            System.Globalization.CultureInfo.InvariantCulture, out result))
                        return (null, false);
                }

                if (double.IsNaN(result) || double.IsInfinity(result))
                    return (null, false);

                return (result, true);
            }
        }
        catch { }

        return (null, false);
    }
}
