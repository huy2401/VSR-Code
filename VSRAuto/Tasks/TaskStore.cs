using System.Text.Json;
using VSRAuto.Engine;

namespace VSRAuto.Tasks;

/// <summary>Kho cấu hình tác vụ: một file JSON, ghi nguyên tử (file tạm rồi thay thế).</summary>
public sealed class TaskStore
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };
    private readonly object _gate = new();
    public string Directory { get; }
    public string FilePath => Path.Combine(Directory, "tasks.json");

    public TaskStore(string? directory = null) =>
        Directory = directory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VSRAuto");

    /// <summary>Giữ khóa giữa các tiến trình bằng một file mở độc quyền (tự nhả khi tiến trình tắt). null: nơi khác đang giữ.</summary>
    public IDisposable? TryLock(string name)
    {
        System.IO.Directory.CreateDirectory(Directory);
        try { return new FileStream(Path.Combine(Directory, name), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
        catch (IOException) { return null; }
    }

    public List<AutoTask> Load()
    {
        lock (_gate)
        {
            if (!File.Exists(FilePath)) return new List<AutoTask>();
            return JsonSerializer.Deserialize<List<AutoTask>>(File.ReadAllText(FilePath), Json) ?? new List<AutoTask>();
        }
    }

    public void Save(IEnumerable<AutoTask> tasks)
    {
        lock (_gate)
        {
            System.IO.Directory.CreateDirectory(Directory);
            var temp = FilePath + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(tasks.ToList(), Json));
            if (File.Exists(FilePath)) File.Replace(temp, FilePath, null);
            else File.Move(temp, FilePath);
        }
    }

    /// <summary>Cập nhật kết quả chạy của một tác vụ mà không ghi đè chỉnh sửa cấu hình khác đang lưu.</summary>
    public void RecordRun(string taskId, DateTime at, bool ok, string result)
    {
        lock (_gate)
        {
            var all = Load();
            var task = all.FirstOrDefault(t => t.Id == taskId);
            if (task == null) return;
            task.LastRunAt = at; task.LastRunOk = ok; task.LastResult = result;
            Save(all);
        }
    }

    public void UpdateIocPassword(string taskId, string plain)
    {
        lock (_gate)
        {
            var all = Load();
            var task = all.FirstOrDefault(t => t.Id == taskId);
            if (task == null) return;
            task.Target.ProtectedPassword = SecretProtector.Protect(plain);
            Save(all);
        }
    }

    public const string TinhTrangTable = "0=Chưa thực hiện;1=Đang thực hiện (trong hạn);2=Đang thực hiện (quá hạn);3=Đã thực hiện (đúng hạn);4=Đã thực hiện (quá hạn);7=Quá hạn";
    public const string TrangThaiTable = "0=Chưa hoàn thành;1=Đã hoàn thành";

    /// <summary>API chỉ tiêu dịch vụ công trực tuyến (VPUB): một lần gọi lấy mọi đơn vị. Địa chỉ máy chủ phải sửa lại.</summary>
    public static AutoTask TthcPreset() => new()
    {
        Name = "Thống kê TTHC",
        Source = new ApiSourceConfig
        {
            Url = "https://may-chu/api/v1/chitieuvpubs",
            TokenUrl = "https://may-chu/api/tokens",
            Method = ApiMethod.Get, Auth = ApiAuthKind.BearerLogin,
            ArrayPath = "data.chiTieu",
            PeriodBindings =
            {
                new() { Field = "nam", Kind = PeriodValueKind.Start, Format = "yyyy" },
                new() { Field = "ky", Kind = PeriodValueKind.Start, Format = "%M" }
            },
            Parameters =
            {
                new() { Name = "loaiThoiGian", Value = "thang" },
                new() { Name = "nam", Value = "" },
                new() { Name = "ky", Value = "" },
                new() { Name = "chiTietDonVi", Value = "true" }
            },
            Pivot = new PivotConfig
            {
                Enabled = true,
                Derived = { new() { Name = "DungHan", Value = "VPUB_14.tuSo - VPUB_15.tuSo" } }
            }
        },
        Mapping = new MappingConfig
        {
            AutoMapByHeaderName = false,
            KeyField = "tenDonVi", KeyBy = RowMatchKind.ByName,
            Fields =
            {
                new() { ApiField = "VPUB_07", Column = "Trong kỳ" },
                new() { ApiField = "VPUB_15.tuSo", Column = "Trước hạn" },
                new() { ApiField = "DungHan", Column = "Đúng hạn" },
                new() { ApiField = "VPUB_16.tuSo", Column = "Quá hạn" }
            }
        }
    };

    /// <summary>Mẫu cho báo cáo "Danh sách công việc": API III (chi tiết nhiệm vụ, phân trang), mỗi nhiệm vụ là một chỉ tiêu con.</summary>
    public static AutoTask VbcddhPreset() => new()
    {
        Name = "VBCDDH — Thống kê nhiệm vụ",
        Source = new ApiSourceConfig
        {
            Url = "https://hscv.hatinh.gov.vn/qlvb/vbcddh.nsf/apigetdanhsachnhiemvu?openagent",
            Method = ApiMethod.Post, Body = ApiBodyKind.Form, Auth = ApiAuthKind.Basic, Username = "userpublicvbcddh",
            ArrayPath = "data",
            Paging = new PagingConfig { Enabled = true, PageField = "pagenumber", SizeField = "pagesize", PageSize = 100, StartPage = 1, TotalField = "total" },
            PeriodBindings =
            {
                new() { Field = "thoihan_from", Kind = PeriodValueKind.Start },
                new() { Field = "thoihan_to", Kind = PeriodValueKind.End }
            },
            Parameters =
            {
                new() { Name = "maubaocao", Value = "cuacoquan" },
                new() { Name = "q_loainhiemvu", Value = "thuongxuyen" },
                new() { Name = "thoihan_from", Value = "{month_start}" },
                new() { Name = "thoihan_to", Value = "{month_end}" },
                new() { Name = "domain", Value = "https://vanbanchidao.hatinh.gov.vn" }
            }
        },
        Mapping = new MappingConfig
        {
            AutoMapByHeaderName = false,
            RowMapEnabled = false,
            Fields =
            {
                new() { ApiField = "NoteID", Column = "Mã chỉ tiêu" + AutoFillEngine.DefaultSuffix },
                new() { ApiField = "{sokyhieu} - {trichyeu}", Column = "Tên chỉ tiêu" + AutoFillEngine.DefaultSuffix },
                new() { ApiField = "donvithuchien", Column = "Đơn vị tính" + AutoFillEngine.DefaultSuffix },
                new() { ApiField = "noidung", Column = "Nội dung công việc" },
                new() { ApiField = "ngaynhan", Column = "Ngày giao" },
                new() { ApiField = "thoihan", Column = "Thời hạn hoàn thành" },
                new() { ApiField = "nguoitheodoi", Column = "Người theo dõi" },
                new() { ApiField = "{ketquathuchien#ykien}", Column = "Kết quả thực hiện" },
                new() { ApiField = "tinhtrang", Column = "Trạng thái", Translate = TinhTrangTable }
            }
        },
        DynamicRows = new DynamicRowsConfig { Enabled = true, ParentMatch = "Danh sách công việc", MaxNewPerRun = 50 }
    };
}
