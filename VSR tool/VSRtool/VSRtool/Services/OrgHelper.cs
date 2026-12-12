using System;
using System.Text.RegularExpressions;
using VSRtool.Models;

namespace VSRtool.Services;

public static class OrgHelper
{
    /// <summary>
    /// Strips leading path segments like '/Tỉnh Hà Tĩnh/' or hierarchy slashes to get the clean organization name.
    /// </summary>
    public static string CleanOrgName(string? rawName)
    {
        if (string.IsNullOrWhiteSpace(rawName)) return string.Empty;
        var name = rawName.Trim();
        var lastSlash = name.LastIndexOf('/');
        if (lastSlash >= 0 && lastSlash < name.Length - 1)
        {
            return name.Substring(lastSlash + 1).Trim();
        }
        return name;
    }

    /// <summary>
    /// Robust matching between an OrgItem and a target unit name or code.
    /// Supports exact matching, hierarchy-free matching, and common alias normalization.
    /// </summary>
    public static bool IsOrgMatch(OrgItem org, string target)
    {
        if (org == null || string.IsNullOrWhiteSpace(target)) return false;
        var t = target.Trim();

        // 1. Direct match on OrgName, OrgCode, OrgId
        if (org.OrgName.Equals(t, StringComparison.OrdinalIgnoreCase) ||
            org.OrgCode.Equals(t, StringComparison.OrdinalIgnoreCase) ||
            org.OrgId.Equals(t, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // 2. Clean names without tree prefix
        var cleanOrgName = CleanOrgName(org.OrgName);
        var cleanTarget = CleanOrgName(t);

        if (cleanOrgName.Equals(cleanTarget, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // 3. Alias / Normalized Matching
        var normOrg = NormalizeAlias(cleanOrgName);
        var normTarget = NormalizeAlias(cleanTarget);

        if (!string.IsNullOrEmpty(normOrg) && !string.IsNullOrEmpty(normTarget))
        {
            if (normOrg.Equals(normTarget, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (normOrg.Contains(normTarget, StringComparison.OrdinalIgnoreCase) ||
                normTarget.Contains(normOrg, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        // 4. Substring check
        if (cleanOrgName.IndexOf(cleanTarget, StringComparison.OrdinalIgnoreCase) >= 0 ||
            cleanTarget.IndexOf(cleanOrgName, StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// Robust matching between a UnitAccount and a target unit name or code.
    /// </summary>
    public static bool IsUnitMatch(UnitAccount acc, string target)
    {
        if (acc == null || string.IsNullOrWhiteSpace(target)) return false;
        var t = target.Trim();

        // 1. Direct match on OrgName, MaDonVi, Username
        if (acc.OrgName.Equals(t, StringComparison.OrdinalIgnoreCase) ||
            acc.MaDonVi.Equals(t, StringComparison.OrdinalIgnoreCase) ||
            acc.Username.Equals(t, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // 2. Clean names without tree prefix
        var cleanOrgName = CleanOrgName(acc.OrgName);
        var cleanTarget = CleanOrgName(t);

        if (cleanOrgName.Equals(cleanTarget, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // 3. Alias / Normalized Matching
        var normOrg = NormalizeAlias(cleanOrgName);
        var normTarget = NormalizeAlias(cleanTarget);

        if (!string.IsNullOrEmpty(normOrg) && !string.IsNullOrEmpty(normTarget))
        {
            if (normOrg.Equals(normTarget, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (normOrg.Contains(normTarget, StringComparison.OrdinalIgnoreCase) ||
                normTarget.Contains(normOrg, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        // 4. Substring check
        if (cleanOrgName.IndexOf(cleanTarget, StringComparison.OrdinalIgnoreCase) >= 0 ||
            cleanTarget.IndexOf(cleanOrgName, StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// Normalizes common organizational abbreviations and variants for fuzzy matching.
    /// </summary>
    public static string NormalizeAlias(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return string.Empty;
        var n = name.ToLowerInvariant().Trim();

        n = n.Replace("ban quản lý kkt", "ban quản lý khu kinh tế")
             .Replace("bqlkkt", "ban quản lý khu kinh tế")
             .Replace("văn phòng ubyt", "văn phòng ubnd tỉnh")
             .Replace("văn phòng ủy ban nhân dân tỉnh", "văn phòng ubnd tỉnh")
             .Replace("văn phòng ủy ban nhân dân", "văn phòng ubnd")
             .Replace("vpubt", "văn phòng ubnd tỉnh")
             .Replace("ubnd tỉnh", "văn phòng ubnd tỉnh")
             .Replace("bhxh tỉnh", "bảo hiểm xã hội tỉnh")
             .Replace("bhxh", "bảo hiểm xã hội tỉnh")
             .Replace("sở giáo dục", "sở giáo dục và đào tạo")
             .Replace("sgddt", "sở giáo dục và đào tạo")
             .Replace("sgd", "sở giáo dục và đào tạo")
             .Replace("sở văn hóa", "sở văn hóa, thể thao và du lịch")
             .Replace("svhttdl", "sở văn hóa, thể thao và du lịch")
             .Replace("svh", "sở văn hóa, thể thao và du lịch")
             .Replace("sở nông nghiệp", "sở nông nghiệp và phát triển nông thôn")
             .Replace("sở nông nghiệp và môi trường", "sở nông nghiệp và phát triển nông thôn")
             .Replace("snnmt", "sở nông nghiệp và phát triển nông thôn")
             .Replace("snn&ptnt", "sở nông nghiệp và phát triển nông thôn")
             .Replace("cục thuế tỉnh hà tĩnh", "cục thuế")
             .Replace("cục thống kê tỉnh hà tĩnh", "cục thống kê")
             .Replace("chi cục hải quan khu vực xi", "chi cục hải quan")
             .Replace("cchq", "chi cục hải quan")
             .Replace("bộ chỉ huy quân sự tỉnh", "bộ chỉ huy quân sự")
             .Replace("bchqs", "bộ chỉ huy quân sự")
             .Replace("skhcn", "sở khoa học và công nghệ")
             .Replace("sldtbxh", "sở lao động - thương binh và xã hội")
             .Replace("sgtvt", "sở giao thông vận tải");

        return n.Replace(" ", "").Replace("-", "").Replace(",", "").Replace("&", "").Replace(".", "");
    }
}
