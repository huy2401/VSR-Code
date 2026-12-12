using System.Collections.Generic;
using System.Linq;
using System;
using VSR.Models;

namespace VSR.Services;

/// <summary>Tạo chỉ tiêu con động (ALLOW_ADD_ROW) — dùng chung cho VSR desktop và VSRAuto để mã sinh ra luôn giống nhau.</summary>
public static class SubIndicatorFactory
{
    /// <summary>
    /// Thêm một chỉ tiêu con mới. currentItem là dòng cha (chèn cuối nhóm) hoặc một dòng con (chèn ngay dưới dòng đó).
    /// insertFirst = true: với dòng cha, chèn lên đầu nhóm con (ngay dưới cha) thay vì cuối nhóm.
    /// IndId = "-1" để IOC tự cấp IND_ID khi lưu (FNC003_P220).
    /// </summary>
    public static IndicatorItem? AddSubIndicator(IList<IndicatorItem> all, IndicatorItem currentItem, ReportItem report, AuthSession session, string name = "", bool insertFirst = false)
    {
        if (currentItem == null) return null;

        string parentId = currentItem.IsSubInd ? currentItem.ParentId : currentItem.IndId;
        var parentItem = all.FirstOrDefault(i => i.IndId == parentId && !i.IsSubInd);

        string rootId = parentItem != null && !string.IsNullOrWhiteSpace(parentItem.RootId)
            ? parentItem.RootId
            : (!string.IsNullOrWhiteSpace(currentItem.RootId) ? currentItem.RootId : parentId);

        int level = parentItem != null ? parentItem.Level + 1 : (currentItem.IsSubInd ? currentItem.Level : currentItem.Level + 1);
        string unit = !string.IsNullOrWhiteSpace(currentItem.IndUnit) ? currentItem.IndUnit : (parentItem?.IndUnit ?? string.Empty);

        int currentIndex = all.IndexOf(currentItem);
        if (currentIndex < 0) return null;
        int insertPos = currentIndex + 1;
        if (!currentItem.IsSubInd && !insertFirst)
        {
            for (int i = currentIndex + 1; i < all.Count; i++)
                if (all[i].ParentId == parentId) insertPos = i + 1;
            // Giữ nguyên cây con của chỉ tiêu cuối, nếu nhóm có phân cấp lồng nhau.
            if (insertPos > currentIndex + 1)
            {
                int lastChildLevel = all[insertPos - 1].Level;
                while (insertPos < all.Count && all[insertPos].Level > lastChildLevel) insertPos++;
            }
        }
        int nextCodeIndex = all
            .Select(i => i.IndCode.Split('_', 2)[0])
            .Select(code => int.TryParse(code, out var index) ? index : 0)
            .DefaultIfEmpty(0)
            .Max() + 1;
        var orgId = !string.IsNullOrWhiteSpace(report.TargetOrgId) ? report.TargetOrgId : session.OrgId;
        var generatedCode = $"{nextCodeIndex}_{report.ObjId}_{orgId}{DateTimeOffset.Now.ToUnixTimeMilliseconds()}";

        var newSub = new IndicatorItem
        {
            Stt = all.Count + 1,
            SttDisplay = string.Empty,
            IndId = "-1",
            IndCode = generatedCode,
            IndName = name,
            IndUnit = unit,
            IndType = "1",
            GroupId = "1",
            ParentId = parentId,
            RootId = rootId,
            OrgId = orgId,
            Level = level,
            AllowAddRow = false,
            IsSubInd = true,
            IsNewSubIndicator = true,
            IsModified = true
        };
        all.Insert(insertPos, newSub);
        return newSub;
    }

    /// <summary>
    /// Thêm nhiều chỉ tiêu con vào cuối nhóm của parent, cho cùng kết quả như gọi AddSubIndicator lần lượt
    /// nhưng chỉ dò danh sách một lần.
    /// </summary>
    public static List<IndicatorItem> AddSubIndicators(List<IndicatorItem> all, IndicatorItem parent, ReportItem report, AuthSession session, IReadOnlyList<string> names)
    {
        var added = new List<IndicatorItem>();
        if (parent == null || parent.IsSubInd || names.Count == 0) return added;
        var first = AddSubIndicator(all, parent, report, session, names[0]);
        if (first == null) return added;
        added.Add(first);
        var code = first.IndCode.Split('_', 2);
        var index = int.Parse(code[0]);
        for (var k = 1; k < names.Count; k++)
            added.Add(new IndicatorItem
            {
                Stt = first.Stt + k,
                SttDisplay = string.Empty,
                IndId = "-1",
                IndCode = $"{index + k}_{code[1]}",
                IndName = names[k],
                IndUnit = first.IndUnit,
                IndType = "1",
                GroupId = "1",
                ParentId = first.ParentId,
                RootId = first.RootId,
                OrgId = first.OrgId,
                Level = first.Level,
                AllowAddRow = false,
                IsSubInd = true,
                IsNewSubIndicator = true,
                IsModified = true
            });
        all.InsertRange(all.IndexOf(first) + 1, added.GetRange(1, added.Count - 1));
        return added;
    }
}
