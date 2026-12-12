# VSR (ứng dụng desktop)

Đọc `VSR.md` trong thư mục này trước khi sửa nghiệp vụ hoặc API; không chép lại nội dung vào đây.

## Cấu trúc
- `Services/` gọi IOC (đọc/ghi chỉ tiêu, giao/thu hồi, gia hạn); `ViewModels/` (MVVM, `ViewModelBase` với `SetProperty`/`OnPropertyChanged`); `Views/` và `MainWindow` (Avalonia, binding biên dịch bằng `x:DataType`).
- `Models`, `Helpers`, `Services` được VSRAuto liên kết dùng chung: đổi chữ ký hàm công khai ở đây có thể làm hỏng VSRAuto, build cả hai.

## Quy tắc
- Mục "Giao báo cáo" nằm trong cửa sổ chính (`ReportAssignmentView`), không phải tab báo cáo thứ bảy: `SelectedNavIndex` và quy tắc sáu tab giữ nguyên. Chỉ Admin/Tổng hợp thấy (`AuthSession.IsAssignmentAllowed`), `ReportAssignmentService` kiểm tra lại trước mỗi thao tác.
- Lưu báo cáo luôn tải lại dữ liệu máy chủ rồi gộp từng ô (`IndicatorSaveMerge`); ô khác nhau thì báo xung đột để người dùng chọn.
- Dòng con mới: `IND_ID = -1`, IOC tự cấp mã khi lưu và nối vào cuối nhóm.
- Lưới sửa báo cáo: thanh cuộn dọc ngoài (`GridVerticalScrollSync`) luôn nằm trong vùng nhìn thấy ở mọi mức phóng to; không dùng thanh cuộn nằm trong DataGrid.
- Không đổi số phiên bản (`VSR.csproj`) và `version_highlights.json` khi chưa được yêu cầu.
- `Account.json`, `config.json` chứa thông tin đăng nhập: không đọc, không in, không commit.

## Test
Test hồi quy ở `../Tests/VSR.RegressionTests`; lệnh chạy ghi trong `../../../CLAUDE.md`. Thêm test cho mọi thay đổi hành vi, kể cả giao diện (chạy headless, chụp ảnh qua biến môi trường `VSR_UI_SNAPSHOT`).
