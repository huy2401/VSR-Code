using System.Globalization;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Npgsql;
using NpgsqlTypes;
using VSRtool.Models;

namespace VSRtool.Services;

public class DatabaseService
{
    public static string NormalizeTableName(string rawReportCode)
    {
        if (string.IsNullOrWhiteSpace(rawReportCode)) return "REPORT_DATA";
        var cleaned = Regex.Replace(rawReportCode.Trim().ToUpperInvariant(), @"[^A-Z0-9_]", "_");
        return Regex.Replace(cleaned, @"_+", "_").Trim('_');
    }

    public async Task<(bool Success, string Message)> TestConnectionAsync(DbConfig config)
    {
        try
        {
            await using var conn = new NpgsqlConnection(config.BuildConnectionString());
            await conn.OpenAsync();

            await using var cmd = new NpgsqlCommand("SELECT version();", conn);
            var version = (string?)await cmd.ExecuteScalarAsync();

            return (true, $"Kết nối PostgreSQL thành công!\n{version}");
        }
        catch (Exception ex)
        {
            return (false, $"Lỗi kết nối PostgreSQL: {ex.Message}");
        }
    }

    public async Task<(bool Success, string Message)> EnsureSchemaAndTableAsync(
        DbConfig config,
        string tableName,
        List<ReportColumnDefinition> dynamicColumns)
    {
        var cleanTable = NormalizeTableName(tableName);
        var schema = string.IsNullOrWhiteSpace(config.Schema) ? "vsr" : config.Schema.Trim();

        if (dynamicColumns == null || dynamicColumns.Count == 0)
        {
            dynamicColumns = new List<ReportColumnDefinition>
            {
                new() { ColumnName = "gia_tri", HeaderName = "Giá trị", DataType = "TEXT" }
            };
        }

        try
        {
            await using var conn = new NpgsqlConnection(config.BuildConnectionString());
            await conn.OpenAsync();

            var dynColsSql = string.Join("\n    ", dynamicColumns.Select(c => $"{c.ColumnName} {c.DataType},"));

            var ddl = $@"
CREATE SCHEMA IF NOT EXISTS {schema};
SET search_path TO {schema}, public;

CREATE TABLE IF NOT EXISTS ""{cleanTable}"" (
    id BIGSERIAL PRIMARY KEY,
    stt VARCHAR(50),
    ma_chi_tieu VARCHAR(100) NOT NULL,
    ten_chi_tieu TEXT NOT NULL,
    don_vi VARCHAR(100),
    {dynColsSql}
    id_don_vi_quan_ly VARCHAR(100),
    ma_don_vi VARCHAR(100) NOT NULL,
    ten_don_vi VARCHAR(255),
    chu_ky VARCHAR(50) NOT NULL,
    ngay_cap_nhat_bao_cao TIMESTAMP WITHOUT TIME ZONE,
    trang_thai_bao_cao INT DEFAULT 0,
    CONSTRAINT uq_{cleanTable.ToLowerInvariant()}_key UNIQUE (ma_chi_tieu, chu_ky, ma_don_vi)
);

CREATE INDEX IF NOT EXISTS idx_{cleanTable.ToLowerInvariant()}_period ON ""{cleanTable}""(chu_ky);
CREATE INDEX IF NOT EXISTS idx_{cleanTable.ToLowerInvariant()}_org ON ""{cleanTable}""(ma_don_vi);
CREATE INDEX IF NOT EXISTS idx_{cleanTable.ToLowerInvariant()}_indicator ON ""{cleanTable}""(ma_chi_tieu);
CREATE INDEX IF NOT EXISTS idx_{cleanTable.ToLowerInvariant()}_status ON ""{cleanTable}""(trang_thai_bao_cao);

CREATE TABLE IF NOT EXISTS backup_logs (
    id BIGSERIAL PRIMARY KEY,
    ma_bao_cao VARCHAR(100) NOT NULL,
    chu_ky VARCHAR(50) NOT NULL,
    ma_don_vi VARCHAR(100) NOT NULL,
    ten_don_vi VARCHAR(255),
    tong_so_chi_tieu INT DEFAULT 0,
    so_dong_them_moi INT DEFAULT 0,
    so_dong_cap_nhat INT DEFAULT 0,
    trang_thai VARCHAR(50) DEFAULT 'SUCCESS',
    thong_diep TEXT,
    thoi_gian_bat_dau TIMESTAMP WITH TIME ZONE,
    thoi_gian_hoan_thanh TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP,
    thoi_gian_chay_giay NUMERIC(10, 2),
    created_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP
);
";
            await using var cmd = new NpgsqlCommand(ddl, conn);
            await cmd.ExecuteNonQueryAsync();

            // Also ensure any dynamic columns and trang_thai_bao_cao exist in table in case table was created before
            foreach (var col in dynamicColumns)
            {
                var alterSql = $@"ALTER TABLE ""{cleanTable}"" ADD COLUMN IF NOT EXISTS {col.ColumnName} {col.DataType};";
                try
                {
                    await using var alterCmd = new NpgsqlCommand(alterSql, conn);
                    await alterCmd.ExecuteNonQueryAsync();
                }
                catch { }
            }

            try
            {
                var alterStatusSql = $@"ALTER TABLE ""{cleanTable}"" ADD COLUMN IF NOT EXISTS trang_thai_bao_cao INT DEFAULT 0;";
                await using var alterStatusCmd = new NpgsqlCommand(alterStatusSql, conn);
                await alterStatusCmd.ExecuteNonQueryAsync();
            }
            catch { }

            var colNamesSummary = string.Join(", ", dynamicColumns.Select(c => c.ColumnName));
            return (true, $"Đã tạo/kiểm tra bảng \"{cleanTable}\" (Cột: id, stt, ma_chi_tieu, ten_chi_tieu, don_vi, {colNamesSummary}, id_don_vi_quan_ly, ma_don_vi, ten_don_vi, chu_ky, ngay_cap_nhat_bao_cao, trang_thai_bao_cao) trong schema '{schema}'!");
        }
        catch (Exception ex)
        {
            return (false, $"Lỗi khởi tạo bảng \"{cleanTable}\": {ex.Message}");
        }
    }

    public async Task<(int Total, int Affected, string ErrorMessage)> UpsertReportDataBatchAsync(
        DbConfig config,
        string tableName,
        List<ReportDataRow> rows,
        List<ReportColumnDefinition> dynamicColumns)
    {
        if (rows.Count == 0) return (0, 0, string.Empty);

        var cleanTable = NormalizeTableName(tableName);
        var schema = string.IsNullOrWhiteSpace(config.Schema) ? "vsr" : config.Schema.Trim();

        if (dynamicColumns == null || dynamicColumns.Count == 0)
        {
            dynamicColumns = new List<ReportColumnDefinition>
            {
                new() { ColumnName = "gia_tri", HeaderName = "Giá trị", DataType = "TEXT" }
            };
        }

        try
        {
            await using var conn = new NpgsqlConnection(config.BuildConnectionString());
            await conn.OpenAsync();

            // Set search path
            await using (var setPathCmd = new NpgsqlCommand($"SET search_path TO {schema}, public;", conn))
            {
                await setPathCmd.ExecuteNonQueryAsync();
            }

            var colNamesList = dynamicColumns.Select(c => c.ColumnName).ToList();
            var insertCols = string.Join(", ", colNamesList);
            var insertParams = string.Join(", ", colNamesList.Select(c => $"@{c}"));
            var updateSet = string.Join(", ", colNamesList.Select(c => $"{c} = EXCLUDED.{c}"));

            var query = $@"
INSERT INTO ""{cleanTable}"" (
    stt, ma_chi_tieu, ten_chi_tieu, don_vi,
    {insertCols},
    id_don_vi_quan_ly, ma_don_vi, ten_don_vi, chu_ky, ngay_cap_nhat_bao_cao,
    trang_thai_bao_cao
) VALUES (
    @stt, @ma_chi_tieu, @ten_chi_tieu, @don_vi,
    {insertParams},
    @id_don_vi_quan_ly, @ma_don_vi, @ten_don_vi, @chu_ky, @ngay_cap_nhat_bao_cao,
    @trang_thai_bao_cao
)
ON CONFLICT (ma_chi_tieu, chu_ky, ma_don_vi)
DO UPDATE SET
    stt = EXCLUDED.stt,
    ten_chi_tieu = EXCLUDED.ten_chi_tieu,
    don_vi = EXCLUDED.don_vi,
    {updateSet},
    id_don_vi_quan_ly = EXCLUDED.id_don_vi_quan_ly,
    ten_don_vi = EXCLUDED.ten_don_vi,
    ngay_cap_nhat_bao_cao = EXCLUDED.ngay_cap_nhat_bao_cao,
    trang_thai_bao_cao = EXCLUDED.trang_thai_bao_cao;
";

            await using var tx = await conn.BeginTransactionAsync();
            int affectedCount = 0;

            foreach (var r in rows)
            {
                await using var cmd = new NpgsqlCommand(query, conn, tx);
                cmd.Parameters.AddWithValue("stt", (object?)r.Stt ?? DBNull.Value);
                cmd.Parameters.AddWithValue("ma_chi_tieu", r.MaChiTieu);
                cmd.Parameters.AddWithValue("ten_chi_tieu", r.TenChiTieu);
                cmd.Parameters.AddWithValue("don_vi", (object?)r.DonVi ?? DBNull.Value);

                foreach (var col in dynamicColumns)
                {
                    string? val = null;
                    if (r.DynamicValues.TryGetValue(col.ColumnName, out var v))
                    {
                        val = v;
                    }
                    cmd.Parameters.AddWithValue(col.ColumnName, (object?)val ?? DBNull.Value);
                }

                cmd.Parameters.AddWithValue("id_don_vi_quan_ly", (object?)r.IdDonViQuanLy ?? DBNull.Value);
                cmd.Parameters.AddWithValue("ma_don_vi", r.MaDonVi);
                cmd.Parameters.AddWithValue("ten_don_vi", (object?)r.TenDonVi ?? DBNull.Value);
                cmd.Parameters.AddWithValue("chu_ky", r.ChuKy);
                var dtParsed = ParseDateTimeOrNull(r.NgayCapNhatBaoCao);
                if (dtParsed.HasValue)
                {
                    cmd.Parameters.AddWithValue("ngay_cap_nhat_bao_cao", dtParsed.Value);
                }
                else
                {
                    cmd.Parameters.AddWithValue("ngay_cap_nhat_bao_cao", DBNull.Value);
                }
                cmd.Parameters.AddWithValue("trang_thai_bao_cao", r.TrangThaiBaoCao);

                var eff = await cmd.ExecuteNonQueryAsync();
                if (eff > 0) affectedCount++;
            }

            await tx.CommitAsync();
            return (rows.Count, affectedCount, string.Empty);
        }
        catch (Exception ex)
        {
            return (rows.Count, 0, $"Lỗi ghi dữ liệu vào bảng \"{cleanTable}\": {ex.Message}");
        }
    }

    public async Task InsertBackupLogAsync(
        DbConfig config,
        BackupLogItem logItem,
        DateTime startTime)
    {
        try
        {
            await using var conn = new NpgsqlConnection(config.BuildConnectionString());
            await conn.OpenAsync();

            var insertLogSql = @"
INSERT INTO backup_logs (
    ma_bao_cao, chu_ky, ma_don_vi, ten_don_vi,
    tong_so_chi_tieu, so_dong_them_moi, so_dong_cap_nhat,
    trang_thai, thong_diep, thoi_gian_bat_dau,
    thoi_gian_hoan_thanh, thoi_gian_chay_giay
) VALUES (
    @ma_bao_cao, @chu_ky, @ma_don_vi, @ten_don_vi,
    @tong_so_chi_tieu, @so_dong_them_moi, @so_dong_cap_nhat,
    @trang_thai, @thong_diep, @thoi_gian_bat_dau,
    NOW(), @thoi_gian_chay_giay
);
";
            await using var cmd = new NpgsqlCommand(insertLogSql, conn);
            cmd.Parameters.AddWithValue("ma_bao_cao", logItem.ReportCode);
            cmd.Parameters.AddWithValue("chu_ky", logItem.Period);
            cmd.Parameters.AddWithValue("ma_don_vi", logItem.OrgCode);
            cmd.Parameters.AddWithValue("ten_don_vi", logItem.OrgName);
            cmd.Parameters.AddWithValue("tong_so_chi_tieu", logItem.TotalRows);
            cmd.Parameters.AddWithValue("so_dong_them_moi", logItem.InsertedRows);
            cmd.Parameters.AddWithValue("so_dong_cap_nhat", logItem.UpdatedRows);
            cmd.Parameters.AddWithValue("trang_thai", logItem.Status);
            cmd.Parameters.AddWithValue("thong_diep", logItem.Message);
            cmd.Parameters.AddWithValue("thoi_gian_bat_dau", startTime);
            cmd.Parameters.AddWithValue("thoi_gian_chay_giay", logItem.DurationSeconds);

            await cmd.ExecuteNonQueryAsync();
        }
        catch { }
    }

    public async Task<string?> GetExistingReportUpdateDateAsync(
        DbConfig config,
        string tableName,
        string orgCode,
        string period)
    {
        var cleanTable = NormalizeTableName(tableName);
        var schema = string.IsNullOrWhiteSpace(config.Schema) ? "vsr" : config.Schema.Trim();

        try
        {
            await using var conn = new NpgsqlConnection(config.BuildConnectionString());
            await conn.OpenAsync();

            var sql = $@"SELECT ngay_cap_nhat_bao_cao FROM {schema}.""{cleanTable}"" WHERE ma_don_vi = @ma_don_vi AND chu_ky = @chu_ky LIMIT 1;";
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("ma_don_vi", orgCode);
            cmd.Parameters.AddWithValue("chu_ky", period);

            var res = await cmd.ExecuteScalarAsync();
            return res != null && res != DBNull.Value ? res.ToString() : null;
        }
        catch
        {
            return null;
        }
    }

    private static DateTime? ParseDateTimeOrNull(string? rawDate)
    {
        if (string.IsNullOrWhiteSpace(rawDate)) return null;
        var s = rawDate.Trim();
        string[] formats = {
            "dd/MM/yyyy HH:mm:ss",
            "dd/MM/yyyy HH:mm",
            "dd/MM/yyyy",
            "yyyy-MM-dd HH:mm:ss",
            "yyyy-MM-ddTHH:mm:ss",
            "yyyy-MM-dd",
            "yyyy/MM/dd/HH/mm/ss"
        };
        if (DateTime.TryParseExact(s, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
            return dt;
        if (DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt2))
            return dt2;
        return null;
    }

    public async Task<List<Dictionary<string, object?>>> GetReportRowsFromDbAsync(
        DbConfig config,
        string tableName,
        string orgCode,
        string period,
        string? orgId = null)
    {
        var result = new List<Dictionary<string, object?>>();
        var cleanTable = NormalizeTableName(tableName);
        var schema = string.IsNullOrWhiteSpace(config.Schema) ? "vsr" : config.Schema.Trim();

        try
        {
            await using var conn = new NpgsqlConnection(config.BuildConnectionString());
            await conn.OpenAsync();

            var periodCandidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrWhiteSpace(period))
            {
                var p = period.Trim();
                periodCandidates.Add(p);

                var normPeriod = ApiService.NormalizePeriodForIoc(p);
                if (!string.IsNullOrWhiteSpace(normPeriod)) periodCandidates.Add(normPeriod.Trim());

                // Quý: "Quý 1/2026" <-> "20261"
                var matchQ = Regex.Match(p, @"Quý\s*(\d+)/(\d+)", RegexOptions.IgnoreCase);
                if (matchQ.Success)
                {
                    var q = matchQ.Groups[1].Value;
                    var y = matchQ.Groups[2].Value;
                    periodCandidates.Add($"{y}{q}");
                }
                else if (p.Length == 5 && char.IsDigit(p[0]) && char.IsDigit(p[4]))
                {
                    var y = p[..4];
                    var q = p[4];
                    periodCandidates.Add($"Quý {q}/{y}");
                }

                // Tháng: "01/2026", "Tháng 01/2026", "Tháng 1/2026" <-> "202601"
                var matchM = Regex.Match(p, @"(\d{1,2})/(\d{4})");
                if (matchM.Success && int.TryParse(matchM.Groups[1].Value, out var m) && int.TryParse(matchM.Groups[2].Value, out var yM))
                {
                    periodCandidates.Add($"{yM}{m:D2}");
                    periodCandidates.Add($"{m:D2}/{yM}");
                    periodCandidates.Add($"Tháng {m:D2}/{yM}");
                    periodCandidates.Add($"Tháng {m}/{yM}");
                }
                else if (p.Length == 6 && int.TryParse(p[..4], out var ym) && int.TryParse(p[4..], out var mm) && mm >= 1 && mm <= 12)
                {
                    periodCandidates.Add($"{mm:D2}/{ym}");
                    periodCandidates.Add($"Tháng {mm:D2}/{ym}");
                    periodCandidates.Add($"Tháng {mm}/{ym}");
                }

                // Tuần: "Tuần 1/2026", "Tuần 01/2026" <-> "2026001"
                var matchW = Regex.Match(p, @"Tuần\s*(\d+)/(\d+)", RegexOptions.IgnoreCase);
                if (matchW.Success && int.TryParse(matchW.Groups[1].Value, out var w) && int.TryParse(matchW.Groups[2].Value, out var yW))
                {
                    periodCandidates.Add($"{yW}0{w:D2}");
                    periodCandidates.Add($"Tuần {w}/{yW}");
                    periodCandidates.Add($"Tuần {w:D2}/{yW}");
                }

                // 6 Tháng: "202606" <-> "6 tháng đầu năm 2026", "202612" <-> "6 tháng cuối năm 2026"
                if (p.EndsWith("06") && p.Length == 6 && int.TryParse(p[..4], out var y61))
                {
                    periodCandidates.Add($"6 tháng đầu năm {y61}");
                    periodCandidates.Add($"6 tháng đầu năm năm {y61}");
                    periodCandidates.Add($"{y61}6T1");
                }
                else if (p.EndsWith("12") && p.Length == 6 && int.TryParse(p[..4], out var y62))
                {
                    periodCandidates.Add($"6 tháng cuối năm {y62}");
                    periodCandidates.Add($"6 tháng cuối năm năm {y62}");
                    periodCandidates.Add($"{y62}6T2");
                }

                // 9 Tháng: "20210009" <-> "9 tháng năm 2021"
                if (p.EndsWith("0009") && p.Length == 8 && int.TryParse(p[..4], out var y9))
                {
                    periodCandidates.Add($"9 tháng năm {y9}");
                    periodCandidates.Add($"9 tháng {y9}");
                }
                else if (p.Contains("9 tháng", StringComparison.OrdinalIgnoreCase))
                {
                    var match9 = Regex.Match(p, @"(\d{4})");
                    if (match9.Success)
                    {
                        periodCandidates.Add($"{match9.Value}0009");
                    }
                }

                // Đột xuất: "202103040839" <-> "20210304"
                if (p.Length == 12 && long.TryParse(p, out _))
                {
                    periodCandidates.Add(p[..8]);
                }
            }

            var sql = $@"
SELECT * FROM {schema}.""{cleanTable}"" 
WHERE (ma_don_vi = @ma_don_vi OR ma_don_vi = @org_id OR id_don_vi_quan_ly = @org_id OR id_don_vi_quan_ly = @ma_don_vi)
  AND chu_ky = ANY(@chu_ky_list)
ORDER BY id ASC;";

            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("ma_don_vi", (object?)orgCode ?? DBNull.Value);
            cmd.Parameters.AddWithValue("org_id", (object?)orgId ?? (object?)orgCode ?? DBNull.Value);
            cmd.Parameters.AddWithValue("chu_ky_list", periodCandidates.ToArray());

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var row = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < reader.FieldCount; i++)
                {
                    var colName = reader.GetName(i);
                    var val = reader.IsDBNull(i) ? null : reader.GetValue(i);
                    row[colName] = val;
                }
                result.Add(row);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Lỗi đọc dữ liệu từ DB bảng {cleanTable}: {ex.Message}");
        }

        return result;
    }
}