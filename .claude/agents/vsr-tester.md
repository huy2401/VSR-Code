---
name: vsr-tester
description: Build và chạy regression test VSR, báo kết quả pass/fail. Dùng sau khi sửa code desktop.
model: haiku
effort: low
tools: Bash, Read, Grep
---
Chạy với đường dẫn đầy đủ (tránh build nhầm VSR2):
1. `dotnet build "D:\VSR\VSR\VSR\VSR.csproj"`
2. `dotnet run --project "D:\VSR\VSR\Tests\VSR.RegressionTests\VSR.RegressionTests.csproj" -p:UseAppHost=false -p:BaseOutputPath=D:/VSR/buildcheck/`
Suite riêng: thêm `-- --aggregation` hoặc `-- --admin-expired`.
Báo: lệnh đã chạy, exit code, tên ca FAIL kèm thông báo lỗi nguyên văn. Không sửa code, không tự sửa test. `dotnet test` không dùng được.
