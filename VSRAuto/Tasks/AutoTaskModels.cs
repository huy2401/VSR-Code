namespace VSRAuto.Tasks;

public enum AutoAction { SaveOnly, SaveAndSubmit, SaveSubmitAndSend }
public enum ApiMethod { Post, Get }
public enum ApiBodyKind { Form, Json, Query }
/// <summary>BearerLogin: POST tên đăng nhập/mật khẩu tới TokenUrl để lấy token rồi gửi Bearer (token tự dùng lại, hết hạn/401 thì lấy mới).</summary>
public enum ApiAuthKind { None, Basic, Bearer, Header, BearerLogin, SsoLogin }
public enum AggFunc { Count, CountDistinct, Sum, Min, Max }
public enum PeriodValueKind { Start, End, Code }
public enum ScheduleKind { Manual, Daily, Weekly, Monthly }
public enum RowMatchKind { ByName, ByCode }

public sealed class KeyValue
{
    public string Name { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public bool Enabled { get; set; } = true;
}

/// <summary>Một API nguồn. Giá trị tham số hỗ trợ biến ngày như {month_start} hoặc {today:yyyy-MM-dd}.</summary>
/// <summary>Một chỉ số tổng hợp theo nhóm. Filter: các điều kiện cách nhau bằng ; hoặc xuống dòng, dạng "trường = giá trị", != , ~ (chứa), &gt; &lt; &gt;= &lt;= (số/ngày), "trường empty", "trường !empty". Hỗ trợ biến ngày như {today}.</summary>
public sealed class MeasureConfig
{
    public string Name { get; set; } = string.Empty;
    public AggFunc Func { get; set; } = AggFunc.Count;
    public string Field { get; set; } = string.Empty;
    public string Filter { get; set; } = string.Empty;
}

/// <summary>Khi API trả danh sách bản ghi chi tiết (mỗi nhiệm vụ một dòng), gom nhóm và đếm/cộng thành số liệu theo đơn vị.</summary>
public sealed class AggregationConfig
{
    public bool Enabled { get; set; }
    public string GroupField { get; set; } = string.Empty;
    public List<MeasureConfig> Measures { get; set; } = new();
}

/// <summary>Khi API trả mỗi chỉ tiêu một bản ghi, kèm danh sách đơn vị bên trong: xoay thành mỗi đơn vị một dòng.</summary>
public sealed class PivotConfig
{
    public bool Enabled { get; set; }
    public string CodeField { get; set; } = "maChiTieu";
    public string DetailField { get; set; } = "chiTietDonVi";
    public string KeyField { get; set; } = "maDinhDanh";
    public string LabelField { get; set; } = "tenDonVi";
    /// <summary>Tên dòng số toàn tỉnh. Rỗng = không tạo dòng này.</summary>
    public string TotalLabel { get; set; } = "Tổng";
    /// <summary>Trường tính thêm, vd Name = "DungHan", Value = "VPUB_14.tuSo - VPUB_15.tuSo".</summary>
    public List<KeyValue> Derived { get; set; } = new();
}

/// <summary>Phân trang: lặp tăng tham số trang cho đến khi đủ tổng số bản ghi.</summary>
public sealed class PagingConfig
{
    public bool Enabled { get; set; }
    public string PageField { get; set; } = "pagenumber";
    public string SizeField { get; set; } = "pagesize";
    public int PageSize { get; set; } = 100;
    public int StartPage { get; set; } = 1;
    /// <summary>Trường chứa tổng số bản ghi ở gốc JSON (ví dụ total). Rỗng = dừng khi trang trả ít hơn PageSize.</summary>
    public string TotalField { get; set; } = "total";
    public int MaxPages { get; set; } = 200;
    /// <summary>Chỉ lấy tối đa N bản ghi (để thử với ít dữ liệu). 0 = lấy tất cả. Khi bị cắt, tác vụ không trình/gửi.</summary>
    public int MaxRecords { get; set; }
}

public sealed class ApiSourceConfig
{
    public string Url { get; set; } = string.Empty;
    public ApiMethod Method { get; set; } = ApiMethod.Post;
    public ApiBodyKind Body { get; set; } = ApiBodyKind.Form;
    public ApiAuthKind Auth { get; set; } = ApiAuthKind.None;
    public string Username { get; set; } = string.Empty;
    /// <summary>Mật khẩu/token đã mã hóa bằng Windows DPAPI (CurrentUser). Không bao giờ lưu dạng rõ.</summary>
    public string ProtectedSecret { get; set; } = string.Empty;
    /// <summary>Mã bảo vệ (securityCode) gửi kèm khi lấy token, mã hóa DPAPI. Rỗng thì không gửi.</summary>
    public string ProtectedSecurityCode { get; set; } = string.Empty;
    /// <summary>Tên header khi Auth = Header (ví dụ X-Api-Key).</summary>
    public string AuthHeaderName { get; set; } = string.Empty;
    /// <summary>Địa chỉ lấy token khi Auth = BearerLogin (vd https://máy-chủ/api/tokens). Khi Auth = SsoLogin: địa chỉ vào SSO của ứng dụng (vd https://máy-chủ/sso/wso2is).</summary>
    public string TokenUrl { get; set; } = string.Empty;
    /// <summary>Tham số query luôn gắn vào URL (như tab Params của Postman).</summary>
    public List<KeyValue> QueryParams { get; set; } = new();
    /// <summary>Trường form (Body = Form) hoặc query (GET / Body = Query, tương thích cấu hình cũ).</summary>
    public List<KeyValue> Parameters { get; set; } = new();
    /// <summary>Nội dung JSON thô khi Body = Json. Hỗ trợ biến ngày. Rỗng thì dùng Parameters.</summary>
    public string RawBody { get; set; } = string.Empty;
    public List<KeyValue> Headers { get; set; } = new();
    /// <summary>Đường dẫn tới mảng kết quả, cách nhau bằng dấu chấm (data.items). Rỗng = tự dò.</summary>
    public string ArrayPath { get; set; } = string.Empty;
    /// <summary>Điều kiện lọc bản ghi API (ví dụ "tinhtrang = 1; ngaynhan !empty"); các điều kiện cách nhau bằng dấu ; và phải thỏa tất cả.</summary>
    public string RowFilter { get; set; } = string.Empty;
    /// <summary>Trường JSON dùng để khớp dòng báo cáo. Rỗng = tự dò các tên đơn vị phổ biến.</summary>
    public string RowKeyField { get; set; } = string.Empty;
    public int TimeoutSeconds { get; set; } = 60;
    public List<PeriodBinding> PeriodBindings { get; set; } = new();
    public PagingConfig Paging { get; set; } = new();
    public AggregationConfig Aggregation { get; set; } = new();
    public PivotConfig Pivot { get; set; } = new();
}

/// <summary>Gắn kỳ báo cáo đích vào một trường của API (query/form/header): Từ ngày kỳ, Đến ngày kỳ hoặc Mã kỳ.</summary>
public sealed class PeriodBinding
{
    public string Field { get; set; } = string.Empty;
    public PeriodValueKind Kind { get; set; } = PeriodValueKind.Start;
    public string Format { get; set; } = "dd/MM/yyyy";
}

public sealed class TargetConfig
{
    /// <summary>Tài khoản IOC (mật khẩu lấy từ kho tài khoản đã lưu của VSR).</summary>
    public string IocUsername { get; set; } = string.Empty;
    /// <summary>Mật khẩu IOC mã hóa DPAPI. Rỗng thì dùng mật khẩu trong kho tài khoản đã lưu của VSR.</summary>
    public string ProtectedPassword { get; set; } = string.Empty;
    /// <summary>Mã báo cáo (OBJ_CODE) cần điền.</summary>
    public string ReportCode { get; set; } = string.Empty;
    /// <summary>true: điền mọi kỳ đang cần nhập của báo cáo; false: chỉ kỳ mới nhất.</summary>
    public bool AllPeriods { get; set; }
    public string ReportNameContains { get; set; } = string.Empty;
    public RowMatchKind RowMatch { get; set; } = RowMatchKind.ByName;
}

public sealed class FieldMap
{
    public string ApiField { get; set; } = string.Empty;
    /// <summary>Tên cột, mã cột hoặc mã thuộc tính của báo cáo đích.</summary>
    public string Column { get; set; } = string.Empty;
    /// <summary>Quy đổi mã thành chữ, dạng "0=Chưa thực hiện;1=Đang thực hiện". Giá trị không có trong bảng giữ nguyên.</summary>
    public string Translate { get; set; } = string.Empty;
}

/// <summary>Ánh xạ thủ công một giá trị dòng của API tới một chỉ tiêu (dòng) của báo cáo. Indicator dạng "mã | tên" hoặc chỉ mã/tên.</summary>
public sealed class RowMap
{
    public string ApiValue { get; set; } = string.Empty;
    public string Indicator { get; set; } = string.Empty;
}

public sealed class MappingConfig
{
    /// <summary>Trường API không có trong bảng ánh xạ sẽ được khớp theo tên cột.</summary>
    /// <summary>Phương án 1: điền vào chỉ tiêu có sẵn theo khóa. Loại trừ với DynamicRows.Enabled.</summary>
    public bool RowMapEnabled { get; set; } = true;
    public bool AutoMapByHeaderName { get; set; } = true;
    public List<FieldMap> Fields { get; set; } = new();
    /// <summary>Ánh xạ dòng (chỉ tiêu) thủ công, ưu tiên hơn tự khớp theo tên.</summary>
    public List<RowMap> RowMaps { get; set; } = new();
    /// <summary>Trường khóa của API dùng để xác định dòng (chỉ tiêu) cần điền; khớp chính xác theo mã hoặc tên chỉ tiêu.</summary>
    public string KeyField { get; set; } = string.Empty;
    public RowMatchKind KeyBy { get; set; } = RowMatchKind.ByCode;
}

/// <summary>Tự thêm chỉ tiêu con (ALLOW_ADD_ROW) khi dòng API chưa có trong báo cáo — dùng chung cơ chế với VSR.</summary>
public sealed class DynamicRowsConfig
{
    public bool Enabled { get; set; }
    /// <summary>Tên hoặc mã chỉ tiêu cha. Rỗng = tự chọn nếu báo cáo chỉ có đúng một dòng cha cho phép thêm.</summary>
    public string ParentMatch { get; set; } = string.Empty;
    /// <summary>Trường API làm tên chỉ tiêu mới. Rỗng = dùng trường khớp dòng.</summary>
    public string NameField { get; set; } = string.Empty;
    /// <summary>Giới hạn số chỉ tiêu được thêm mỗi lần chạy; vượt thì dừng, không ghi gì.</summary>
    /// <summary>Không còn dùng (đã bỏ chia lô: luôn gom đủ rồi lưu một lần). Giữ lại để đọc được tasks.json cũ.</summary>
    public int BatchSize { get; set; }
    /// <summary>Tối đa số chỉ tiêu thêm mỗi lần chạy; 0 = không giới hạn.</summary>
    public int MaxNewPerRun { get; set; } = 50;
}

/// <summary>Một cột của bảng mô phỏng. Field: tên trường API hoặc mẫu ghép "{a} - {b}"; Title rỗng = dùng tên trường.</summary>
public sealed class TableColumn
{
    public string Field { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public bool Show { get; set; } = true;
    /// <summary>Đổi tên giá trị trong cột: Name = giá trị gốc của API, Value = tên hiển thị.</summary>
    public List<KeyValue> Renames { get; set; } = new();
}

/// <summary>Cấu hình "Bảng mô phỏng" (chỉ để xem thử API, không dùng khi ghi báo cáo). Rỗng = hiện mọi trường với tên gốc.</summary>
public sealed class TableConfig
{
    public List<TableColumn> Columns { get; set; } = new();
}

public sealed class ScheduleConfig
{
    [System.Text.Json.Serialization.JsonConverter(typeof(ScheduleKindConverter))]
    public ScheduleKind Kind { get; set; } = ScheduleKind.Manual;
    /// <summary>
    /// Ngày chạy. Weekly: "Thứ hai"… "Chủ nhật"; Monthly: 1–31 (tháng ngắn hơn thì ngày cuối tháng).
    /// Cả hai nhận {period_start}/{period_end} cộng trừ ngày, tính theo tuần (thứ hai–chủ nhật) hoặc tháng dương lịch.
    /// </summary>
    public string Day { get; set; } = string.Empty;
    /// <summary>Lúc đặt/đổi lịch: không chạy bù các lịch trước thời điểm này.</summary>
    public DateTime? Since { get; set; }
    /// <summary>Giờ chạy dạng HH:mm (hằng ngày, hằng tuần, hằng tháng).</summary>
    public string DailyTime { get; set; } = "07:00";
}

/// <summary>Đọc được tasks.json cũ: kiểu "Interval" (mỗi N phút, đã bỏ) hoặc giá trị lạ thành Thủ công thay vì làm hỏng cả danh sách tác vụ.</summary>
public sealed class ScheduleKindConverter : System.Text.Json.Serialization.JsonConverter<ScheduleKind>
{
    public override ScheduleKind Read(ref System.Text.Json.Utf8JsonReader reader, Type type, System.Text.Json.JsonSerializerOptions options)
    {
        if (reader.TokenType == System.Text.Json.JsonTokenType.String && Enum.TryParse<ScheduleKind>(reader.GetString(), out var kind) && Enum.IsDefined(kind)) return kind;
        return ScheduleKind.Manual;
    }
    public override void Write(System.Text.Json.Utf8JsonWriter writer, ScheduleKind value, System.Text.Json.JsonSerializerOptions options) => writer.WriteStringValue(value.ToString());
}

public sealed class AutoTask
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "Tác vụ mới";
    public bool Enabled { get; set; }
    public AutoAction Action { get; set; } = AutoAction.SaveOnly;
    /// <summary>Cho phép trình/gửi dù còn dòng API không khớp. Mặc định: có dòng không khớp thì chỉ lưu, không trình/gửi.</summary>
    public bool AllowPartialMatch { get; set; }
    /// <summary>Tự cắt chuỗi dài hơn độ dài tối đa của cột (thêm "…") thay vì dừng không lưu.</summary>
    public bool TruncateLongText { get; set; }
    public ApiSourceConfig Source { get; set; } = new();
    public TargetConfig Target { get; set; } = new();
    public MappingConfig Mapping { get; set; } = new();
    public TableConfig Table { get; set; } = new();
    public DynamicRowsConfig DynamicRows { get; set; } = new();
    public ScheduleConfig Schedule { get; set; } = new();
    /// <summary>Ngày bắt đầu trình/gửi theo kỳ báo cáo, vd {period_end}-5. Trước ngày này chỉ lưu. Rỗng = trình/gửi ngay sau khi lưu.</summary>
    public string SendDate { get; set; } = string.Empty;
    public DateTime? LastRunAt { get; set; }
    public bool? LastRunOk { get; set; }
    public string LastResult { get; set; } = string.Empty;

    public AutoTask Clone()
    {
        var copy = System.Text.Json.JsonSerializer.Deserialize<AutoTask>(System.Text.Json.JsonSerializer.Serialize(this))!;
        copy.Id = Guid.NewGuid().ToString("N");
        copy.Name += " (bản sao)";
        copy.Enabled = false;
        copy.LastRunAt = null; copy.LastRunOk = null; copy.LastResult = string.Empty;
        return copy;
    }
}
