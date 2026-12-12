using System;
using System.Collections.Generic;
using System.Linq;
using ClosedXML.Excel;
using VSR.Models;

namespace VSR.Services;

/// <summary>Xuất danh mục báo cáo (Trạng thái báo cáo đã gửi) ra file Excel theo nhóm biểu mẫu.</summary>
public static class ReportCatalogExcelExporter
{
    public static void ExportTrackingCatalog(IReadOnlyList<ReportItem> reports, string filePath)
    {
        using var workbook = new XLWorkbook();
        var ws = workbook.Worksheets.Add("Danh mục báo cáo đã gửi");

        var headers = new[]
        {
            "STT",
            "Tên biểu mẫu báo cáo / Kỳ báo cáo",
            "Trạng thái",
            "Ngày duyệt"
        };

        for (int c = 0; c < headers.Length; c++)
        {
            var cell = ws.Cell(1, c + 1);
            cell.Value = headers[c];
            cell.Style.Font.Bold = true;
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1E3A8A");
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        }
        ws.Row(1).Height = 26;

        int rowIdx = 2;
        int groupIndex = 1;
        foreach (var group in reports.GroupBy(r => r.ObjName ?? string.Empty, StringComparer.OrdinalIgnoreCase))
        {
            ws.Cell(rowIdx, 1).Value = groupIndex++;
            ws.Cell(rowIdx, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ws.Cell(rowIdx, 1).Style.Font.Bold = true;

            ws.Cell(rowIdx, 2).Value = group.Key;
            ws.Cell(rowIdx, 2).Style.Font.Bold = true;

            ws.Cell(rowIdx, 3).Value = string.Empty;
            ws.Cell(rowIdx, 4).Value = string.Empty;

            var groupRange = ws.Range(rowIdx, 1, rowIdx, headers.Length);
            groupRange.Style.Fill.BackgroundColor = XLColor.FromHtml("#EFF6FF");
            rowIdx++;

            foreach (var r in group)
            {
                ws.Cell(rowIdx, 1).Value = string.Empty;

                var periodCell = ws.Cell(rowIdx, 2);
                periodCell.Value = string.IsNullOrWhiteSpace(r.TimeName) ? "- " : $"- {r.TimeName}";
                periodCell.Style.Alignment.Indent = 1;

                ws.Cell(rowIdx, 3).Value = r.DisplayStatusName;
                ws.Cell(rowIdx, 3).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

                ws.Cell(rowIdx, 4).Value = r.DisplayDateColumn;
                ws.Cell(rowIdx, 4).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                rowIdx++;
            }
        }

        int lastRow = Math.Max(1, rowIdx - 1);
        var usedRange = ws.Range(1, 1, lastRow, headers.Length);
        usedRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        usedRange.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        usedRange.Style.Border.OutsideBorderColor = XLColor.FromHtml("#CBD5E1");
        usedRange.Style.Border.InsideBorderColor = XLColor.FromHtml("#CBD5E1");
        usedRange.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

        ws.SheetView.FreezeRows(1);
        ws.Columns(1, headers.Length).AdjustToContents(1, 60);

        workbook.SaveAs(filePath);
    }
}
