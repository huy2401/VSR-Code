using System;
using System.Collections.Generic;

namespace VSRtool.Models;

public class ReportDataRow
{
    public string Stt { get; set; } = string.Empty;
    public string MaChiTieu { get; set; } = string.Empty;
    public string TenChiTieu { get; set; } = string.Empty;
    public string DonVi { get; set; } = string.Empty;

    /// <summary>
    /// Dynamic values for columns read from API (e.g. gia_tri, gia_tri_tb_ca_nuoc, nguong_canh_bao, etc.)
    /// </summary>
    public Dictionary<string, string?> DynamicValues { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public string IdDonViQuanLy { get; set; } = string.Empty;
    public string MaDonVi { get; set; } = string.Empty;
    public string TenDonVi { get; set; } = string.Empty;
    public string ChuKy { get; set; } = string.Empty;
    public string NgayCapNhatBaoCao { get; set; } = string.Empty;

    /// <summary>
    /// Trạng thái báo cáo:
    /// 0: Đã giao
    /// 1: Đang nhập liệu, tổng hợp / Báo cáo cần đính chính / Bị từ chối
    /// 2: Đã trình lãnh đạo
    /// 3: Đã gửi, Đã duyệt
    /// </summary>
    public int TrangThaiBaoCao { get; set; } = 1;
}
