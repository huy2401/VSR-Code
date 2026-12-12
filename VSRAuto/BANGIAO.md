# Bàn giao VSRAuto (cập nhật 10/12/2026)

Công cụ tự điền báo cáo IOC từ API ngoài. Đọc thêm `CLAUDE.md` trong thư mục này và `D:\VSR\CLAUDE.md`.

## Đã làm

- **Ghép chỉ tiêu nhanh hơn** (`Engine/AutoFillEngine.cs`): lập bảng tra một lần. Đo trên dữ liệu giả 7.800 dòng: theo mã 9s → 0,7s; theo tên 33s → 0,5s. Thời gian IOC lưu không đổi (2–3 phút).
- **Đăng nhập SSO** như trên web (`Tasks/SsoLogin.cs`, kiểu xác thực "Bearer — đăng nhập SSO").
- **Lấy token có `securityCode`**: ô "Mã bảo vệ" ở phần Xác thực, lưu mã hóa DPAPI.
- **Xoay dữ liệu theo đơn vị và trường cộng sẵn** (`ApiSources/Pivot.cs`, `PivotConfig`). Giao diện chưa có chỗ bật/tắt Pivot.
- **Hai cột trùng tên**: viết `Tên cột#2` để chọn cột thứ hai.
- Body JSON của POST thay được `{period_start:yyyy-MM-dd}`, `{period_end:yyyy-MM-dd}`.

Test VSRAuto và build đạt sau thay đổi cuối cùng.

## Hai tác vụ thống kê TTHC

Bảng cần ra: Kỳ trước, Trong kỳ, Đã xử lý (Trước hạn, Đúng hạn, Quá hạn), Đang xử lý (Trong hạn, Quá hạn); mỗi đơn vị một dòng, theo tháng.

| Tác vụ | Cấu hình lúc tạo | Tình trạng |
|---|---|---|
| Thống kê TTHC | `motcua.hatinh.gov.vn` `/api/v1/baocaotonghops/BaoCao06a`, POST, `ArrayPath = data`, đăng nhập SSO | Chưa gửi thử bằng cấu hình mới, chưa so số |
| Thống kê TTHC 2 | `dichvucong.hatinh.gov.vn` `/api/v1/baocaotonghops/BaoCao06a`, POST, `/api/tokens` + mã bảo vệ, đã tắt Pivot, khớp dòng `tenThongKe` (10/12) | Chưa chọn báo cáo đích và kỳ, chưa chạy thử |

Người dùng có thể đã sửa tác vụ trên giao diện sau đó.

**`BaoCao06a` đủ cho cả bảng** (đã thấy phản hồi thật từ `dichvucong`): `tiepNhanKyTruoc`, `tiepNhanTrongKy`, `daXuLyTruocHan`, `daXuLyDungHanVaTraLai`, `daXuLyQuaHan`, `dangXuLyTrongHanVaBoSung`, `dangXuLyQuaHan`, tên đơn vị ở `tenThongKe`. Phải gọi **POST** (GET trả rỗng).

## Việc còn lại

1. Gửi thử với tháng 10/2026 và so với báo cáo: Tổng 34.259; Kỳ trước 20.425; Trong kỳ 13.834; Trước/Đúng/Quá 12.455/1.156/746; Đang xử lý 16.844/3.058.
2. Xác nhận `daXuLyDungHanVaTraLai` đúng là cột "Đúng hạn", và phản hồi có cần `maDinhDanhCha` không.
3. Khớp tên đơn vị giữa API và IOC (bảng ánh xạ dòng).
4. Nếu dùng TTHC 2 để ghi thật: tắt Pivot, đổi cấu hình như TTHC (đóng VSRAuto trước).
5. Chạy thử toàn bộ (không ghi) trước khi cho ghi lên IOC.

## Lưu ý

- Không đọc, in `tasks.json`, `Account.json`, `config.json`. Chỉ sửa tác vụ khi được yêu cầu, qua `TaskStore`, lúc VSRAuto đã đóng (app đang mở sẽ ghi đè).
- Không đăng nhập API thật thay người dùng bằng thông tin dán vào chat. Không vượt CAPTCHA.
- Không commit, không đổi phiên bản khi chưa được yêu cầu.
- `vpub-test.ps1` là script thử cũ, gần như không còn dùng.
