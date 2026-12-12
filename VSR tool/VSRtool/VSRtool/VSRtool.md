# VSRtool - Tài liệu Kỹ thuật & Kiến trúc Phần mềm

## 1. Giới thiệu Tổng quan
**VSRtool** là bộ công cụ tự động hóa quản trị và xử lý dữ liệu cho hệ thống phần mềm Báo cáo & Chỉ tiêu Kinh tế - Xã hội (VSR / IOC Hà Tĩnh). Ứng dụng được xây dựng trên nền tảng **.NET 10.0** kết hợp cùng giao diện người dùng hiện đại **Avalonia UI** theo kiến trúc **MVVM (Model-View-ViewModel)**.

Dựa trên nguyên lý vận hành nghiệp vụ của hệ thống **VSR** (được tài liệu hóa tại `D:\VSR\VSR\VSR\VSR.md`), VSRtool chuẩn hóa quy trình đồng bộ hai chiều giữa IOC và hệ cơ sở dữ liệu PostgreSQL cục bộ, tích hợp động cơ phân loại trạng thái thông minh để tự động hóa tối đa các thao tác lặp lại của người dùng.

---

## 2. Cấu trúc Thư mục Dự án
```text
d:\VSR\VSR tool\VSRtool\VSRtool
├── App.axaml / App.axaml.cs
├── MainWindow.axaml / MainWindow.axaml.cs
├── Models/
│   ├── AccountCredential.cs           # Tài khoản đăng nhập IOC
│   ├── AuthSession.cs                 # Phiên xác thực người dùng
│   ├── BackupLogItem.cs               # Bản ghi lịch sử sao lưu
│   ├── CatalogItem.cs / CatalogNodeItem.cs
│   ├── DbConfig.cs                    # Cấu hình kết nối PostgreSQL
│   ├── NotificationItem.cs            # Mô hình thông báo hệ thống
│   ├── OrgItem.cs                     # Đơn vị hành chính
│   ├── ReportColumnDefinition.cs      # Metadata cột động biểu mẫu
│   ├── ReportDataRow.cs               # Dòng dữ liệu báo cáo (có trang_thai_bao_cao)
│   ├── ReportItem.cs                  # Biểu mẫu báo cáo IOC
│   └── UnitAccount.cs                 # Danh bạ tài khoản các đơn vị
├── Services/
│   ├── ApiService.cs                  # Tương tác REST API IOC Hà Tĩnh
│   ├── AuthService.cs                 # Đăng nhập & giải mã tài khoản
│   ├── DatabaseService.cs             # Kết nối & thao tác PostgreSQL
│   ├── OrgHelper.cs                   # Chuẩn hóa tên đơn vị & so khớp tìm kiếm
│   └── ReportAssigneeConfig.cs        # Đọc cấu hình theo mã báo cáo + đơn vị giao, so khớp đầy đủ
├── ViewModels/
│   ├── AssignReportViewModel.cs       # Tab 1: Giao báo cáo hàng loạt
│   ├── RevokeReportViewModel.cs       # Tab 2: Thu hồi / Xóa báo cáo đã giao
│   ├── CatalogManagerViewModel.cs     # Tab 3: Quản lý cây danh mục chỉ tiêu
│   ├── SaveDataToDbViewModel.cs       # Tab 4: Quét dữ liệu & Trạng thái vào DB
│   ├── WriteDataFromDbViewModel.cs    # Tab 5: Ghi dữ liệu từ DB theo Trạng thái
│   ├── ReportRecipientSelection.cs    # Tải danh sách theo đơn vị giao cho tab 4 và 5
│   └── DeleteNotificationViewModel.cs # Tab 6: Xóa thông báo hệ thống
├── config.json                        # Cấu hình gán đơn vị mặc định
└── Account.json                       # Danh bạ tài khoản các đơn vị
```

---

### Cấu hình đơn vị giao và đơn vị nhận mặc định

Cả ba tab **Giao báo cáo**, **Lưu dữ liệu vào DB** và **Ghi dữ liệu vào báo cáo** dùng chung `config.json`. Mỗi mã báo cáo chứa các **đơn vị giao**; mỗi đơn vị giao có một mảng **đơn vị nhận/thực hiện** được tích tự động:

```json
{
  "default_assignees": {
    "CTKTXH_THANG": {
      "Tỉnh Hà Tĩnh": ["Công an tỉnh", "Sở Tài Chính"],
      "Sở Tài Chính": [
        "Phòng Ngân sách",
        "Phòng Đăng ký kinh doanh",
        "Phòng Tổng hợp",
        "Phòng Doanh nghiệp và Đầu tư"
      ]
    }
  }
}
```

- **Mã báo cáo** phải khớp đầy đủ với `ObjCode` đang chọn. Không dùng tên báo cáo hoặc một phần mã để suy đoán cấu hình.
- **Đơn vị giao** phải khớp đầy đủ tên, mã hoặc ID của lựa chọn trong phần mềm. Cho phép khác chữ hoa/thường và khoảng trắng ở đầu/cuối; bỏ tiền tố cây đơn vị của API (ví dụ `/Tỉnh Hà Tĩnh/`). Không so khớp gần đúng hay chứa một phần tên.
- Chỉ tích các **đơn vị nhận** có trong kết quả `FNC001_S19` của đúng đơn vị giao và báo cáo, theo tên/mã/ID đầy đủ như trên. Với cấu hình mới, `IS_SEND` từ API không tích thêm đơn vị ngoài cấu hình. Người dùng vẫn có thể chọn/bỏ chọn thủ công sau khi tải xong.
- Khi đổi mã báo cáo hoặc đơn vị giao, danh sách cũ được xóa và thay bằng kết quả mới; lựa chọn cũ không chuyển sang phạm vi mới. Yêu cầu cũ bị hủy và kết quả đến muộn bị bỏ qua. Khi đang tải, tải lỗi, thiếu lựa chọn hoặc không có đơn vị nhận, nút bắt đầu bị khóa.
- Danh sách hiện có được giữ trong nhóm **Tỉnh Hà Tĩnh** của từng mã báo cáo; bốn phòng trong cấu hình cũ được chuyển sang nhóm **Sở Tài Chính** của `CTKTXH_THANG`.
- Định dạng cũ `"MÃ_BÁO_CÁO": ["Đơn vị nhận"]` vẫn đọc được để tương thích. Định dạng này chưa phân biệt đơn vị giao; nên dùng cấu trúc mới để chọn theo đơn vị giao.
- Cấu hình được đọc trực tiếp từ tệp sau mỗi lần tải danh sách, không lưu bộ nhớ đệm. Sau khi sửa tệp, đổi lựa chọn hoặc bấm **Tải lại**; không cần build lại.
- Khi chạy Debug/Release/publish bên trong thư mục dự án, phần mềm tìm thư mục cha có `VSRtool.csproj` và dùng **`D:\VSR\VSR tool\VSRtool\VSRtool\config.json`**. Các bản sao trong `bin` không được ưu tiên, kể cả khi mới hơn tệp nguồn. Nếu cấu hình nguồn bị lỗi hoặc thiếu, nhật ký báo đúng đường dẫn; không âm thầm chuyển sang bản sao cũ.
- Khi sao chép phần mềm ra một thư mục độc lập, sửa `config.json` nằm cạnh `VSRtool.exe`. Mỗi lần đọc thành công, nhật ký hiển thị **Đọc cấu hình đơn vị: [đường dẫn]** để xác định chính xác tệp đang dùng.
- Tab **Xóa thông báo** vẫn đọc được cấu trúc mới và dùng hợp danh sách đơn vị của biểu mẫu, vì tab này không có bộ chọn đơn vị giao.

---

## 3. Quy Chuẩn 4 Trạng Thái Báo Cáo Hệ Thống

Dựa trên cách thức vận hành và mã trạng thái của hệ thống IOC / VSR, VSRtool chuẩn hóa mọi trạng thái nghiệp vụ thành **4 nhóm trạng thái (0, 1, 2, 3)** lưu trữ trực tiếp vào cột `trang_thai_bao_cao` trong CSDL PostgreSQL:

| Mã số | Tên trạng thái | Mã `STATE_ID` từ IOC | Ý nghĩa nghiệp vụ |
| :---: | :--- | :--- | :--- |
| **0** | **Đã giao** | `STATE_ID = 1` | Báo cáo mới được phân công cho đơn vị, chưa bắt đầu nhập liệu. |
| **1** | **Đang nhập liệu, tổng hợp / Báo cáo cần đính chính / Bị từ chối** | `STATE_ID = 7` (Đang nhập), `6` (Đính chính), `5, 8, 9` (Từ chối / Trả lại) hoặc khác/mặc định | Báo cáo đang ở bàn làm việc của chuyên viên đơn vị để chỉnh sửa số liệu hoặc làm lại do cấp trên trả về. |
| **2** | **Đã trình lãnh đạo** | `STATE_ID = 2` | Chuyên viên đã hoàn tất số liệu và trình lên lãnh đạo đơn vị phê duyệt nội bộ. |
| **3** | **Đã gửi, Đã duyệt** | `STATE_ID = 3` (Đã gửi / Lãnh đạo duyệt), `STATE_ID = 4` (Cấp trên phê duyệt) | Báo cáo đã được lãnh đạo đơn vị ký gửi lên cấp trên hoặc cấp trên đã phê duyệt hoàn tất. |

```mermaid
stateDiagram-v2
    [*] --> State0 : Giao báo cáo (State 0)
    State0 --> State1 : Bắt đầu nhập liệu / Cần sửa
    State1 --> State2 : Trình lãnh đạo duyệt nội bộ (State 2)
    State2 --> State1 : Lãnh đạo từ chối / Trả lại
    State2 --> State3 : Lãnh đạo duyệt & Gửi cấp trên (State 3)
    State3 --> State1 : Cấp trên từ chối / Yêu cầu đính chính
    State3 --> [*] : Cấp trên phê duyệt hoàn tất
```

---

## 4. Chi tiết 6 Chức năng Cốt lõi

### Tab 1: Giao Báo Cáo Hàng Loạt (AssignReportViewModel)
* **Mục đích**: Giao biểu mẫu báo cáo hàng loạt cho các Sở, Ban, Ngành theo chu kỳ được chỉ định trong một lần bấm.
* **Quy trình hoạt động**:
  1. Tự động quét và nạp danh sách biểu mẫu (`FNC001_S01H`, `ASSIGN025`) và đơn vị (`FNC001_S17`, `FNC002_S01`).
  2. Tự động tích chọn đơn vị phụ trách mặc định từ `config.json`.
  3. Hỗ trợ 9 loại chu kỳ: Ngày, Tuần, Tháng, Quý, 6 Tháng, Năm, Đột xuất, 2 Tháng, 9 Tháng.
  4. Tùy chọn Bật/Tắt thông báo SMS/Email (`IsSendNotification` - Mặc định: TẮT để tránh spam).
  5. Khi chọn **Đơn vị giao** hoặc đổi biểu mẫu, tải lại toàn bộ danh sách đơn vị nhận qua `FNC001_S19`, với tham số `[0]` là `OrgId` của **đơn vị giao đang chọn**; phiên đăng nhập vẫn dùng tài khoản hiện tại. Danh sách đơn vị nhận được thay thế theo kết quả API, không gộp với danh sách đơn vị dùng chung của tài khoản.
  6. Tích chọn mặc định theo đúng mã báo cáo và đơn vị giao trong `config.json`, chỉ áp dụng cho danh sách đơn vị nhận mới. Cấu hình cũ dạng mảng vẫn giữ tương thích với `IS_SEND`; cấu hình mới theo đơn vị giao quyết định chính xác danh sách được tích. Khi đang tải hoặc tải lỗi, không cho bắt đầu giao; hiển thị đơn vị giao và số đơn vị nhận/trạng thái tải. Các yêu cầu cũ bị hủy và không được ghi đè danh sách nếu người dùng đổi lựa chọn liên tục.
  7. Ô tìm kiếm chỉ lọc phần hiển thị; thao tác giao sử dụng tất cả đơn vị đã tích chọn trong danh sách hiện tại, kể cả đơn vị đang bị ẩn bởi tìm kiếm.
  8. Không dùng ô **Kiểu báo cáo** chung. Mỗi dòng đơn vị nhận hiển thị ComboBox khi được tích chọn, với hai lựa chọn **Nhập liệu** và **Tổng hợp cha con**. Khi mới tích (kể cả bỏ tích rồi tích lại), kiểu báo cáo mặc định là **Nhập liệu**; các đơn vị được tích tự động cũng có mặc định này.
  9. Khi bắt đầu giao, chụp danh sách đơn vị và các tham số, gom thành nhóm **Nhập liệu** (mã `1`) và **Tổng hợp cha con** (mã `3`). Với mỗi kỳ, mỗi nhóm có đơn vị gửi đúng một API `FNC001_P15H`; nhóm rỗng không gửi. Không thay đổi lựa chọn đơn vị/kiểu báo cáo trong lúc đang giao. Nhật ký ghi số đơn vị và kết quả của từng nhóm.

### Tab 2: Thu Hồi / Xóa Báo Cáo Đã Giao (RevokeReportViewModel)
* **Mục đích**: Tìm kiếm và thu hồi các báo cáo đã giao, chống nghẽn mạng và chống để lại dữ liệu mồ côi trên CSDL Oracle IOC.
* **Cơ chế**:
  - Khi đổi **Đơn vị giao** hoặc biểu mẫu, tải lại danh sách **Lọc đơn vị thu hồi** bằng `FNC001_S19` với OrgId của đơn vị giao đang chọn, dùng phiên đăng nhập hiện tại như tab Giao báo cáo hàng loạt. Thay thế danh sách cũ, không gộp đơn vị dùng chung; hủy yêu cầu trước và bỏ kết quả đến muộn. Giữ các đơn vị chưa tích mặc định như trước; khi đổi phạm vi không mang lựa chọn cũ sang.
  - Hiển thị trạng thái tải và số đơn vị của phạm vi hiện tại; không cho thu hồi khi đang tải, tải lỗi, thiếu lựa chọn hoặc danh sách rỗng. Tìm kiếm chỉ lọc hiển thị, không bỏ các đơn vị đã tích đang bị ẩn. Không tích đơn vị nào vẫn có nghĩa thu hồi tất cả phân công của đơn vị giao và biểu mẫu trong kỳ đã chọn.
  - Gửi theo lô nhỏ (10 đơn vị/lô).
  - Tự động hạ cấp 1-by-1 fallback khi gặp sự cố mạng.
  - Vòng quét vét tự động (**Auto-Sweep**) qua `FNC001_S13` / `FNC019_S12_V3` xác nhận chính xác 100% không còn bản ghi phân công nào bị sót cho từng kỳ (`TIME_ID`) và đơn vị đã chọn.
  - Hậu kiểm tổng quan bằng `INT007_S05`: Đếm tổng số bản ghi trong bảng `REPORT_DATA` của biểu mẫu trên toàn hệ thống.
  - **Tùy chọn "Dọn dẹp hậu kiểm" (Mặc định: TẮT)**:
    + Khi **TẮT**: Sau khi thu hồi kỳ đã chọn, hệ thống chỉ kiểm tra và ghi nhận thông báo thông tin nếu còn số liệu của các kỳ/năm khác trên hệ thống (không tự ý can thiệp kỳ khác).
    + Khi **BẬT**: Kích hoạt cơ chế quét sâu toàn bộ lịch sử (`QueryAllHistoricalAssignmentsAsync`) quét song song đa chu kỳ qua tất cả các loại kỳ (Năm, Quý, Tháng, 6 Tháng, Tuần) từ 2020..2030 và tất cả các đơn vị giao, tự động thu hồi sạch 100% các phân công tồn đọng.

### Tab 3: Quản Lý & Xóa Cây Danh Mục Chỉ Tiêu (CatalogManagerViewModel)
* **Mục đích**: Quản lý và dọn dẹp cây danh mục chỉ tiêu đa cấp.
* **Cơ chế xóa Bottom-Up**: Sắp xếp thứ tự xóa từ **Chỉ tiêu lá (sâu nhất) $\rightarrow$ Cấp trung gian $\rightarrow$ Nhóm gốc**, loại bỏ hoàn toàn lỗi ràng buộc khóa ngoại (Foreign Key Constraint) trên IOC.

---

### Tab 4: Lưu Dữ Liệu & Quét Trạng Thái vào Database (SaveDataToDbViewModel)
* **Mục đích**: Tự động tải số liệu đã nộp từ các đơn vị trên IOC, đồng thời quét trạng thái hiện thời của báo cáo và lưu trữ (Upsert) vào cơ sở dữ liệu PostgreSQL.
* **Đơn vị giao và danh sách thực hiện**: Có bộ chọn **Đơn vị giao** như tab Giao báo cáo. `ReportRecipientSelection` tải `FNC001_S19` với OrgId đơn vị giao được chọn, dùng phiên đăng nhập hiện tại; thay thế danh sách, tự tích theo cấu hình chung và cập nhật bộ đếm kể cả đơn vị bị ẩn bởi tìm kiếm. Tra cứu trạng thái (`FNC006_S200`) và ngày cập nhật (`FNC002_S08`) cũng dùng OrgId đơn vị giao này. Khóa thay đổi biểu mẫu/đơn vị trong lúc chạy.
* **Cấu trúc Bảng CSDL PostgreSQL (`{schema}."{cleanTable}"`)**:
  ```sql
  CREATE TABLE IF NOT EXISTS "{cleanTable}" (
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

  CREATE INDEX IF NOT EXISTS idx_{cleanTable.ToLowerInvariant()}_period ON "{cleanTable}"(chu_ky);
  CREATE INDEX IF NOT EXISTS idx_{cleanTable.ToLowerInvariant()}_org ON "{cleanTable}"(ma_don_vi);
  CREATE INDEX IF NOT EXISTS idx_{cleanTable.ToLowerInvariant()}_indicator ON "{cleanTable}"(ma_chi_tieu);
  CREATE INDEX IF NOT EXISTS idx_{cleanTable.ToLowerInvariant()}_status ON "{cleanTable}"(trang_thai_bao_cao);
  ```
* **Cơ chế Quét Đồng thời Trạng thái Báo cáo**:
  1. Khi quét dữ liệu cho từng kỳ (`period`), hệ thống gọi API `FNC006_S200` qua `GetUnitsReportStatusInfoMapAsync` để lấy thông tin trạng thái nộp báo cáo (`STATUS`, `STATUS_STR`, `STATUS_NAME`) của tất cả đơn vị.
  2. Hàm `ResolveReportStatusCode` phân tích và quy đổi trạng thái IOC sang 4 nhóm chuẩn: `0`, `1`, `2`, `3`.
  3. Khi gọi `FetchReportDataRowsAsync`, mã `reportStatusCode` được gán vào từng bản ghi `ReportDataRow`.
  4. Tiến trình `UpsertReportDataBatchAsync` lưu cả số liệu chỉ tiêu, ngày cập nhật báo cáo và cột `trang_thai_bao_cao` vào PostgreSQL. Đối với các bảng đã tạo từ trước, hệ thống tự động chạy lệnh di trú:
     ```sql
     ALTER TABLE "{cleanTable}" ADD COLUMN IF NOT EXISTS trang_thai_bao_cao INT DEFAULT 0;
     ```

---

### Tab 5: Ghi Dữ Liệu từ Database vào Báo Cáo (WriteDataFromDbViewModel)
* **Mục đích**: Đọc dữ liệu từ CSDL PostgreSQL, nạp số liệu vào báo cáo IOC và **tự động điều phối toàn bộ vòng đời báo cáo** dựa trên trạng thái đã lưu trong CSDL.
* **Đơn vị giao và danh sách thực hiện**: Dùng cùng `ReportRecipientSelection` với tab Lưu dữ liệu vào DB. Đổi đơn vị giao/biểu mẫu sẽ tải lại danh sách đúng phạm vi và áp dụng lại cấu hình; không gộp đơn vị của các phạm vi khác. Việc đọc DB/ghi IOC chỉ xử lý các đơn vị đã tích trong danh sách hiện tại, gồm cả đơn vị bị ẩn bởi tìm kiếm. Các truy vấn mã phân công (`FNC019_S12_V3`, dự phòng `FNC001_S13`) dùng OrgId đơn vị giao đã chọn khi bắt đầu chạy.
* **Tùy chọn điều khiển tiến trình (Checkboxes giao diện)**:
  1. **Ghi dữ liệu** (`IsWriteData` - Mặc định: **BẬT**): Đọc số liệu từ bảng DB tương ứng và ghi lên máy chủ IOC.
  2. **Dựa vào Trạng thái báo cáo** (`IsBasedOnReportStatus` - Mặc định: **BẬT**): Tự động phân tích giá trị `trang_thai_bao_cao` trong CSDL để quyết định luồng xử lý.
  3. **Xóa thông báo** (`IsDeleteNotification` - Mặc định: **BẬT**): Tự động xóa các thông báo liên quan tương ứng với hành động đã thực hiện.
  4. **Bật thông báo khi Trình/Gửi** (`IsSendNotification` - Mặc định: **TẮT**): Bật/Tắt gửi thông báo đẩy đến lãnh đạo/cấp trên khi trình hoặc gửi báo cáo.
  5. **Ý kiến trình lãnh đạo** (`LeaderOpinion`): Ô nhập ý kiến trình dùng cho các kỳ thuộc trạng thái 2 và 3.
  > **Lưu ý**: Đã loại bỏ hoàn toàn 2 nút thao tác thủ công "Trình lãnh đạo" và "Gửi báo cáo" để nhường chỗ cho động cơ quyết định tự động.

* **Quy Tắc Điều Phối Nghiệp Vụ Theo 4 Trạng Thái (`trang_thai_bao_cao`)**:

```mermaid
flowchart TD
    START(["Bắt đầu chu kỳ"]) --> READ_DB["Đọc CSDL PostgreSQL"]
    READ_DB --> CHECK_EXISTS{"Có dữ liệu DB?"}
    CHECK_EXISTS -- "Không" --> SKIP_NO_DATA["BỎ QUA KỲ (Không có số liệu)"]
    CHECK_EXISTS -- "Có" --> CHECK_STATUS{"Kiểm tra trang_thai_bao_cao"}
    
    CHECK_STATUS -- "Loại 0 (Đã giao)" --> ST0["BỎ QUA LUÔN<br/>(Không làm gì cả)"]
    
    CHECK_STATUS -- "Loại 1 (Đang nhập / Sửa / Từ chối)" --> ST1["1. Ghi dữ liệu vào IOC<br/>2. Xóa thông báo Đã giao"]
    
    CHECK_STATUS -- "Loại 2 (Đã trình lãnh đạo)" --> ST2["1. Ghi dữ liệu vào IOC<br/>2. Trình lãnh đạo (State 2)<br/>3. Xóa thông báo Đã giao"]
    
    CHECK_STATUS -- "Loại 3 (Đã gửi / Đã duyệt)" --> ST3["1. Ghi dữ liệu vào IOC<br/>2. Trình lãnh đạo (State 2)<br/>3. Gửi báo cáo cấp trên (State 3)<br/>4. Xóa thông báo Đã giao & Đã trình"]
    
    ST0 --> NEXT(["Chuyển chu kỳ tiếp theo"])
    ST1 --> NEXT
    ST2 --> NEXT
    ST3 --> NEXT
```

| Loại trạng thái DB | Hành vi thực thi trên IOC | Xử lý thông báo (nếu tích Xóa thông báo) |
| :---: | :--- | :--- |
| **Loại 0**<br/>*(Đã giao)* | **Bỏ qua luôn (Skip completely)**: Không ghi số liệu, không trình lãnh đạo, không gửi báo cáo. | Giữ nguyên thông báo, không can thiệp. |
| **Loại 1**<br/>*(Đang nhập / Đính chính / Từ chối)* | **Ghi dữ liệu vào báo cáo IOC** mà không thực hiện thao tác trình/gửi nào khác. | Xóa 1 thông báo dạng **"Đã giao"** gần nhất của báo cáo. |
| **Loại 2**<br/>*(Đã trình lãnh đạo)* | **Ghi dữ liệu vào báo cáo IOC** $\longrightarrow$ **Trình lãnh đạo** (State 2 kèm ý kiến trình). | Xóa 1 thông báo dạng **"Đã giao"** gần nhất (giữ lại thông báo Đã trình cho lãnh đạo). |
| **Loại 3**<br/>*(Đã gửi, Đã duyệt)* | **Ghi dữ liệu vào báo cáo IOC** $\longrightarrow$ **Trình lãnh đạo** (State 2) $\longrightarrow$ **Gửi báo cáo lên cấp trên** (State 3). | Xóa cả thông báo **"Đã giao"** VÀ thông báo **"Đã trình"** gần nhất của báo cáo. |

* **Quy trình Thực thi theo Lô (Batch Optimization)**:
  - Khi một đơn vị có nhiều chu kỳ được chọn: Hệ thống ghi dữ liệu lần lượt cho từng chu kỳ và thu thập mã phân bổ `INPUT_GRANT_ID` tương ứng với các chu kỳ thành công.
  - Các chu kỳ thuộc **Loại 2** và **Loại 3** được gom nhóm để gọi lệnh **Trình lãnh đạo theo lô** (`SubmitReportsToLeaderBatchAsync` qua `FNC002_P09` / `FNC010_P19`).
  - Các chu kỳ thuộc **Loại 3** tiếp tục được chuyển sang bước **Gửi báo cáo theo lô** (`SendReportsBatchAsync`).
  - Toàn bộ thao tác xóa thông báo được tổng hợp và thực hiện một lần qua `DeleteRelevantNotificationsAsync` với số lượng bản ghi tương ứng chính xác.

---

### Tab 6: Xóa Thông Báo Hệ Thống (DeleteNotificationViewModel)
* **Mục đích**: Tra cứu và xóa thông báo hệ thống (nhắc việc, giao báo cáo, nộp báo cáo, duyệt, hủy giao...) của từng đơn vị hoặc hàng loạt.
* **Bộ lọc linh hoạt**:
  - **Tùy chọn "Tất cả" (Mặc định)**: Quét và xóa toàn bộ thông báo trong khoảng thời gian đã chọn cho tất cả đơn vị.
  - **Tùy chọn Biểu mẫu cụ thể**: Tự động tra cứu `config.json` (`default_assignees`) để tích chọn các đơn vị phụ trách biểu mẫu, sau đó lọc và chỉ xóa những thông báo khớp với biểu mẫu (`OBJ_ID`, `OBJ_NAME`, hoặc nội dung).
* **Cơ chế thực thi**: Tự động đăng nhập qua danh bạ `Account.json` của đơn vị để đồng bộ (`ADM023_I10`) và xóa triệt để theo lô (`ADM023_U11`).

---

## 5. Bảng Tra Cứu Stored Procedures & API REST Payload

| Thủ tục / Mã SP | Vai trò | Mô tả tham số |
| :--- | :--- | :--- |
| `login.ValidateUser` | Đăng nhập hệ thống | `txtName`, `txtPass`, CSRF salt |
| `ASSIGN025` | Quét cây biểu mẫu | Option [0]..[8] |
| `FNC001_S01H` | Danh sách báo cáo | Không tham số |
| `FNC001_S17` | Danh sách đơn vị | `TenantId`, `UserId` |
| `FNC001_S19` | Danh sách đơn vị nhận theo đơn vị giao và biểu mẫu | `[0]`: đơn vị giao; `[1]`, `[2]`: loại đơn vị (quét các loại và `-1`); `[3]`: biểu mẫu; `[4]`: kỳ (`0` khi tải danh sách); `[5]`: `TenantId` |
| `FNC001_P15H` | Giao báo cáo hàng loạt | Tham số phân bổ `ORG`, `OBJ_ID`, `PERIOD_ID`, `TIME_ID` |
| `FNC019_S12_V3` | Tra cứu phân công báo cáo | Lấy danh sách `INPUT_GRANT_ID` theo đơn vị và kỳ |
| `FNC019_P01` | Thu hồi / Xóa báo cáo đã giao | Lô 10 đơn vị, kèm fallback 1-by-1 |
| `INT007_S05` | Hậu kiểm dữ liệu tồn đọng toàn biểu mẫu | Đếm tổng số bản ghi trong `REPORT_DATA` của `OBJ_ID` |
| `FNC003_P03` | Lấy cấu trúc biểu mẫu | Trả về `ATTR_ID`, `IND_ID` (TOP_IND_ID), `SUBMIT_TYPE` |
| `FNC003_P105` | Lấy danh sách chỉ tiêu IOC | Trả về cây chỉ tiêu `IND_CODE`, `IND_ID`, `IND_TYPE`, `FIELD_ID` |
| `FNC003_P02` / `FNC003_P04` / `FNC003_P220` | Ghi / Lưu dữ liệu báo cáo | Lưu dữ liệu chỉ tiêu vào IOC |
| `FNC006_S200` | Tra cứu trạng thái báo cáo đơn vị | Lấy `STATUS`, `STATUS_STR`, `UPDATE_DATE` của đơn vị theo kỳ |
| `FNC002_P09` / `FNC010_P19` | Trình lãnh đạo / Gửi báo cáo | Trình duyệt (`State = 2`) hoặc Gửi cấp trên (`State = 3`) |
| `ADM023_S05` | Tra cứu / Quét thông báo | Quét danh sách `MSG_ID` trong hộp thư |
| `ADM023_I10` | Đồng bộ thông báo | Đồng bộ hộp thư đơn vị |
| `ADM023_U11` | Xóa danh sách thông báo | Xóa danh sách `MSG_ID` |

---

## 6. Hướng dẫn Biên dịch & Chạy Ứng dụng

```powershell
# Chuyển vào thư mục mã nguồn VSRtool
cd "d:\VSR\VSR tool\VSRtool\VSRtool"

# Build kiểm tra cú pháp và tính toàn vẹn
dotnet build

# Chạy ứng dụng trực tiếp
dotnet run

# Build bản Release (có thể dùng khi bản Debug đang mở)
dotnet build -c Release

# Kiểm tra hồi quy giao/thu hồi báo cáo và lựa chọn đơn vị ở cả ba tab
# API giả lập trên localhost; kiểm tra kết nối DB của tab lưu được trỏ về localhost.
dotnet run --project "..\VSRtool.RegressionTests\VSRtool.RegressionTests.csproj" -c Release
```
