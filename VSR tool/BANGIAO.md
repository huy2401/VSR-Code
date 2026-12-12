# Bàn giao VSR Tool (cập nhật 12/12/2026)

Bộ công cụ quản trị IOC Hà Tĩnh chạy riêng (Avalonia 12 / .NET 10, MVVM), 6 tab: Giao báo cáo, Thu hồi / xóa báo cáo đã giao, Quản lý cây chỉ tiêu, Lưu dữ liệu vào DB (PostgreSQL), Ghi dữ liệu từ DB vào báo cáo, Xóa thông báo.
Đọc trước: `VSRtool\VSRtool\VSRtool.md` (kiến trúc, cấu hình `config.json`), `D:\VSR\CLAUDE.md`, và `D:\VSR\VSR\VSR\VSR.md` khi đụng nghiệp vụ IOC.

## Vị trí

- Mã nguồn: `D:\VSR\VSR tool\VSRtool\VSRtool` (`Services\ApiService.cs` ~3.300 dòng là nơi gọi IOC; `ViewModels\` mỗi tab một file).
- Test: `D:\VSR\VSR tool\VSRtool\VSRtool.RegressionTests` (tự chạy bằng `dotnet run`, không xUnit). Lệnh chạy chưa ghi trong CLAUDE.md; theo mẫu của VSR: `dotnet run -p:UseAppHost=false -p:BaseOutputPath=D:/VSR/buildcheck-vsrtool-test/`.
- Kiểm tra build: `cd "D:\VSR\VSR tool\VSRtool\VSRtool"; dotnet build -p:BaseOutputPath=D:/VSR/buildcheck-vsrtool/`. Kiểm tra tiến trình `VSRtool` trước, không tự tắt app của người dùng.
- Tài liệu API/JS tham chiếu (chỉ đọc): `D:\VSR\VSR tool\baocao.hatinh.gov.vn\ioc\` và `Thiết kế báo cáo số liệu\baocao.hatinh.gov.vn\ioc\`.

## Đã làm gần đây

- **Ô chọn năm hạ giới hạn xuống 1900**: `MainWindow.axaml`, mọi `NumericUpDown` năm đổi `Minimum="2020"` thành `Minimum="1900"` (24 chỗ). Build đạt (0 lỗi) nhưng **chưa chạy thử trên giao diện**. Bản build riêng `buildcheck-vsrtool` đã bị xóa trong đợt dọn 11/12; cần build lại để dùng.
- **Dọn dung lượng `D:\VSR` (11/12)**: xóa các thư mục `buildcheck-*`, `.task-checks\*\bin|obj`, `bin`/`obj` của test và `VSR2`. `bin` của VSR Tool giữ nguyên.
- **Giao/Thu hồi hàng loạt đã được chuyển sang ứng dụng VSR** (mục "Giao báo cáo", `ReportAssignmentService`), bám theo logic của tool này. VSR còn có thêm: kỳ đã giao thì chỉ sửa thời gian (FNC019_P02) thay vì giao lại. **VSR Tool chưa có tính năng này.** Nếu cần, xem `VSR\VSR\Services\ReportAssignmentService.cs` và `ReportScheduleService.BuildUpdatePayload`.

## Việc còn dở

1. Xóa chỉ tiêu ẩn của báo cáo DAĐTTĐ (obj_id 10634609, tenant 85) trên IOC: cách làm ở `Thiết kế báo cáo số liệu\Hướng dẫn\Xóa chỉ tiêu ẩn IOC.md`. Người dùng đã tự dọn gần hết; số liệu các **quý** ghi "dự kiến 0, chưa xác nhận", người dùng chưa báo kết quả cuối.
2. Chạy thử giao diện thay đổi năm 1900 (mục trên).

## Lưu ý quan trọng

- **FNC003_P105 có thể tạo dòng dữ liệu rỗng** khi gọi. Không dùng làm lệnh "chỉ đọc" và không lặp qua nhiều kỳ/đơn vị (từng tạo ~1.250 dòng rỗng trên IOC thật, phải dọn bằng giao/thu hồi). Xem `C:\Users\ADMIN\.claude\projects\D--VSR\memory\ioc-p105-creates-data-rows.md`.
- Thu hồi một đơn vị **xóa luôn số liệu đã nhập** của kỳ đó. Xóa chỉ tiêu dùng FNC011_P31, kiểm tra số dữ liệu bằng INT007_S05.
- Không đọc, in, commit `Account.json`, `config.json`, `saved_account.json` (tài khoản/mật khẩu, DPAPI). Có nhiều bản sao trong `bin\` và `VSRtool\saved_account.json`.
- Không đăng nhập IOC bằng cookie/token/uuid người dùng dán vào chat; không có CAPTCHA bypass. Thao tác ghi lên IOC thật chỉ khi người dùng nói rõ, nhờ người dùng tự chạy lệnh.
- Thư mục cha có `payload.json`, `restservice_payloads_2026-09-25.json` (bản ghi API cũ) và `magic.txt` (đoạn JS dán vào console web để mở khóa nút thùng rác): có thể chứa dữ liệu phiên, không dán nội dung ra ngoài.
- Không đổi số phiên bản, không commit/push/phát hành khi chưa được yêu cầu. Nhớ ngôn ngữ: người dùng muốn trả lời tiếng Việt đơn giản, đúng việc.
