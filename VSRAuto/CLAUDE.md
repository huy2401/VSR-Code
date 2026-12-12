# VSRAuto

Tự động điền báo cáo IOC từ API ngoài: lấy dữ liệu API → so với báo cáo trên IOC → ghi các ô thay đổi. Dùng chung `Models`, `Helpers`, `Services` của VSR (xem `../CLAUDE.md`).

## Dòng lệnh (dùng để chạy thử không cần mở giao diện)
- `VSRAuto.exe --list`
- `--run-task "<tên>" [--dry-run [--max-records N]]`, `--run-due`
- `--api-values "<tên>" "<trường,...>" [--no-date]` đếm giá trị trường API (chỉ đọc); `--api-find "<tên>" "<chuỗi>"` in nguyên bản ghi API.
- `--order-test "<tên>"` phép thử thứ tự dòng, chỉ chạy khi nhóm chỉ tiêu cha đang trống.

## Hai file exe
- `VSRAuto.exe`: mở giao diện để cấu hình, chạy tay. `VSRAuto-ChayNgam.exe` là **bản chép đổi tên** của cùng file đó: không mở cửa sổ, chỉ chạy tác vụ đang bật đã đến giờ hẹn mà chưa chạy (`TaskRunner.IsDue`, ghi thật theo `Action`; người dùng yêu cầu 12/12/2026) rồi hiện thông báo (không có gì chạy thì im lặng) ở góc dưới bên phải (`ToastWindow`, tự tắt sau 6 giây, có lỗi thì 15 giây) và tự thoát. Nhật ký: `%LOCALAPPDATA%\VSRAuto\logs\chay-ngam-yyyy-MM.log`.
- Đóng gói: chạy `build.cmd` (VSRAuto phải đóng). Lệnh bên trong: `dotnet publish VSRAuto.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:PublishTrimmed=false -p:IncludeNativeLibrariesForSelfExtract=true -p:BaseOutputPath=D:/VSR/buildcheck-autopub-bin/ -o D:/VSR/buildcheck-auto-publish`, chép `VSRAuto.exe` (thêm bản đổi tên), `Account.json`, `ioc_fields_config.json` vào `bin/Release/VSRAuto/`.

## Lịch chạy
Thủ công, hằng ngày, hằng tuần (thứ), hằng tháng (ngày 1–31, tháng ngắn thì ngày cuối tháng); ô ngày nhận cả `{period_end}-5`, `{period_start}+2` tính theo tuần/tháng dương lịch, không theo kỳ báo cáo đích; đã bỏ "mỗi N phút" (người dùng yêu cầu 11/12/2026), `tasks.json` cũ kiểu `Interval` đọc thành Thủ công. Lỡ lịch tuần/tháng thì chạy bù, nhưng không bù lịch trước lúc đặt (`Schedule.Since`). `VSRAuto-ChayNgam.exe` cũng theo lịch này.

## Ngày trình/gửi
`AutoTask.SendDate` (tab Lịch chạy), dạng `{period_end}-5` / `{period_start}+2`, tính theo kỳ báo cáo đích. Trước ngày đó chỉ lưu; từ ngày đó trở đi trình/gửi theo `Action`. Rỗng = trình/gửi ngay. Viết sai thì dừng, không ghi.

Biến ngày trong Params/Body cũng cộng trừ được: `{period_end-6:yyyy-MM-dd}`; dạng `{period_end} - 6` chỉ nhận khi cả ô là một biến.

## Chọn kỳ
`Target.AllPeriods`: false = chỉ kỳ mới nhất (mặc định), true = mọi kỳ đang cần nhập, cũ → mới. Không còn mã kỳ nhập tay. Nhiều kỳ mà nguồn API không dùng `{period_…}`/tab Kỳ báo cáo thì không chạy.

## Cập nhật ngày báo cáo
IOC chỉ đổi `updatedate` khi lưu có gửi kèm trạng thái. Mọi lần chạy thật đều gửi trạng thái 7 "Đang nhập liệu, tổng hợp" (`ReportWorkflowService.MarkEnteringAsync`, `FNC003_P12`) rồi đọc lại kiểm tra, kể cả khi số liệu không đổi. Không còn lựa chọn đổi trạng thái khác (người dùng yêu cầu 11/12/2026).

## Quy tắc đã chốt (đừng đổi khi chưa hỏi)
- Giá trị gõ cứng ở Params/Body luôn thắng "Kỳ báo cáo". Gắn kỳ chỉ áp cho ô trống hoặc ô dùng biến `{…}`.
- Thân form gửi giống Postman: giữ nguyên `/` và `:` (API Domino không giải mã `%2F`).
- IOC luôn NỐI dòng mới vào CUỐI nhóm theo thứ tự trong gói lưu; không đổi được chỗ dòng đã có (đã thử: không theo STT, mã hay IND_ID). Vì vậy dòng mới thêm theo thứ tự cũ → mới (đảo ngược thứ tự API): báo cáo luôn "cũ ở trên, mới ở dưới".
- Tác vụ chỉ gửi dòng thay đổi kèm chỉ tiêu cha bằng `FNC003_P221`, tối đa 1.000 dòng mỗi lần gửi (`batch` trong `TaskRunner`), rồi đọc lại đối chiếu; lệch thì không trình/gửi. Đã thử trên IOC 11/12/2026 (200 và 1.000 dòng đạt). Không còn dùng lưu cả bảng (P220) trong tác vụ.
- Chỉ lưu khi có thay đổi; đọc dữ liệu IOC mới nhất trước khi lưu. Xung đột ô: giữ số liệu từ API (ghi đè). Không có chế độ "luôn ghi" hay "xóa trắng".
- Khóa trùng trong API: giữ dòng đầu, loại dòng sau. Chốt an toàn: số dòng con trên báo cáo nhiều hơn hẳn số dòng API (quá 120% + 20) thì dừng, không ghi gì.
- Không bao giờ xóa chỉ tiêu trên IOC từ VSRAuto.
- Xác thực "Bearer đăng nhập lấy token": token dùng lại đến gần hết hạn (cache DPAPI trong `%LOCALAPPDATA%\VSRAuto\token-cache.json`), 401 thì lấy mới và thử lại một lần; sai mật khẩu thì không thử lại.

## Lưu ý khi sửa
- Test tự động nằm ở `Tests/Program.cs` (một file, hàm `Check(...)`). Đặt tên biến mới tránh trùng biến cấp cao nhất trong file.
- Dữ liệu cấu hình người dùng: `%LOCALAPPDATA%\VSRAuto\tasks.json` (không đọc nội dung, chỉ sửa khi được yêu cầu).

## Dữ liệu API VBCDDH đã xác nhận (nhiệm vụ thường xuyên)
- Bỏ hẳn `thoihan_from/to` thì API trả đủ 7.860 nhiệm vụ (khớp web). Lọc `thoihan` 01/07–31/12/2026 chỉ ra ~7.788 (loại nhiệm vụ có hạn sau 2026 hoặc không có hạn). Bộ lọc ngày của API hoạt động bình thường.
- `tinhtrang`: 0 Chưa thực hiện, 1 Đang thực hiện (trong hạn), 2 Đang thực hiện (quá hạn), 3 Đã thực hiện (đúng hạn), 4 Đã thực hiện (quá hạn), 7 Quá hạn (316 bản ghi, khớp mục "Quá hạn chưa hoàn thành" trên web). Bảng dịch mặc định `TinhTrangTable` trong `TaskStore.cs` đã có `7=Quá hạn`; task đã lưu có bảng dịch riêng, phải thêm `;7=Quá hạn` bằng tay.
- `ketquathuchien` là chuỗi dạng `{'id': '..','trangthai': '1','ykien': '..',...}` (nháy đơn); trích khóa con bằng `{ketquathuchien#ykien}`.

## Việc còn dở (cần làm ở phiên sau)
1. Lưu một phần bảng (xong 11/12/2026); còn theo dõi lần chạy thật đầu tiên của tác vụ.
2. **Task VPUB (dịch vụ công trực tuyến, toàn tỉnh).** Tài liệu: `D:\VSR\Tài liệu đặc tả API cung cấp số liệu chỉ tiêu dịch vụ công trực tuyến cho Văn ph (1).docx`. Kiểu xác thực "Bearer đăng nhập lấy token" đã có. Còn thiếu: địa chỉ máy chủ, báo cáo IOC đích và kỳ (tháng/quý/năm), mã `VPUB_07…VPUB_24` ứng với chỉ tiêu nào. Cấu hình dự kiến: GET `/api/v1/chitieuvpubs`, đường dẫn mảng `data.chiTieu`, khớp dòng theo `maChiTieu`, lấy `giaTri`, gắn `nam`/`ky` với kỳ báo cáo; không dùng `chiTietDonVi` (danh sách lồng chưa tách được).
3. **Mục "Đơn vị trả lại" (31 nhiệm vụ trên web)** chưa tìm ra trường tương ứng trong dữ liệu API (đã đếm `tinhtrang`, `trangthai`, `xacnhanhoanthanh`, `moigiao`, `sapdenhan`, `ketquathuchien#trangthai` và tổ hợp, không nhóm nào ra 31). Cần số ký hiệu của MỘT nhiệm vụ trong mục đó, rồi `--api-find` để xem nguyên bản ghi.
4. Task VBCDDH đang lưu `thoihan 01/07–31/12/2026`; cấu hình đúng là bỏ tick `thoihan_*` (hoặc `ngaynhan_01/01–31/12/2026`) rồi lưu, nếu cần đủ nhiệm vụ.

## Bảng mô phỏng (thử API)
Tab "Nguồn API" → nút "Bảng mô phỏng" (`TableWindow.cs`, `ApiSources/ApiTable.cs`): gọi API của tác vụ bất kỳ, đưa vào bảng; đổi tên cột, tên giá trị, thứ tự, ẩn/hiện. Lưu ở `AutoTask.Table` trong `tasks.json`. Người dùng yêu cầu **không viết cứng** tên trường hay chỉ tiêu trong code: muốn thêm API thì thêm tác vụ/JSON. Chỉ đọc, không dùng khi ghi báo cáo.
API VPUB `https://dichvucong.hatinh.gov.vn/api/v1/chitieuvpubs` (hai tác vụ "TEST - VPUB …"), đã gọi thật 11/12/2026: có `VPUB_01…VPUB_24` ứng TT 1–24 của file Excel; TT 24 rỗng, TT 22 > 100%, TT 25–27 không có.

## Xuất cURL
Tab "Nguồn API" → "Xuất cURL" (`Tasks/CurlExporter.cs`): dựng từ `ConfigurableApiSource.BuildMessage`, đúng yêu cầu app gửi. Không bao giờ xuất tài khoản, mật khẩu, token (thay bằng `TEN_DANG_NHAP`, `MAT_KHAU`, `TOKEN`, `DIEN_VAO_DAY`).
