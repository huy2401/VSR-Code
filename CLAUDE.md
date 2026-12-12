# Dự án VSR — bản đồ nhanh

- `VSR/VSR/VSR` — ứng dụng desktop VSR (Avalonia 12 / .NET 10, MVVM). Tài liệu nghiệp vụ và API: `VSR/VSR/VSR/VSR.md` (đọc file này trước khi sửa nghiệp vụ).
- `VSR/VSR/Tests/VSR.RegressionTests` — test hồi quy của VSR (không dùng xUnit, tự chạy bằng `dotnet run`).
- `VSR/VSR/VSR2` — bản cũ, không sửa.
- `VSRAuto` — công cụ tự động điền báo cáo từ API ngoài. Dùng chung code `Models`, `Helpers`, `Services` của VSR (liên kết file, không sao chép): sửa ở VSR là VSRAuto đổi theo.
- `Thiết kế báo cáo số liệu/baocao.hatinh.gov.vn/ioc/` — bản lưu JS của web IOC, dùng để đối chiếu API (`FNC001.js`, `FNC003.js`…). Chỉ đọc.

## Build và test (dùng thư mục ra riêng để không đụng bản đang chạy)
- Test VSR: `cd VSR/VSR/Tests/VSR.RegressionTests; dotnet run -p:UseAppHost=false -p:BaseOutputPath=D:/VSR/buildcheck-x/`
- Kiểm tra build VSR: `cd VSR/VSR/VSR; dotnet build -p:BaseOutputPath=D:/VSR/buildcheck-vsr/`
- Test VSRAuto: `cd VSRAuto/Tests; dotnet run -p:BaseOutputPath=D:/VSR/buildcheck-autot/` rồi xóa `bin`, `obj` trong `Tests`.
- Đóng gói VSR: `dotnet publish VSR.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:PublishTrimmed=false -o D:/VSR/buildcheck-publish`, rồi chép ra `bin/Release/<phiên bản>/VSR.exe`.
- Build thẳng vào `bin\Debug` thất bại im lặng nếu app đang mở: kiểm tra tiến trình trước, không tự tắt app của người dùng.

## Quy tắc làm việc
- Không đăng nhập IOC hoặc API thật bằng cookie, token, uuid người dùng dán vào chat. Chỉ chạy lệnh của chính app (dùng tài khoản đã lưu) và nhờ người dùng chạy.
- `Account.json`, `config.json`, `tasks.json` chứa tài khoản/mật khẩu (DPAPI): không đọc nội dung, không in ra, không commit.
- Không commit, không push, không tạo release khi chưa được yêu cầu. Không đổi số phiên bản, không cập nhật `version_highlights.json` khi chưa được yêu cầu.
- Thao tác ghi lên IOC thật chỉ khi người dùng đã nói rõ; ưu tiên chạy thử (`--dry-run`) trước.
