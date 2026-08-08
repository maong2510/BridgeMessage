# TROUBLESHOOTING — ViberZaloBridge

Cập nhật lần cuối: 2026-08-07 (cuối Phase 0)

> Từ Phase 4 file này sẽ có thêm mục về automation failure modes (window không tìm thấy, UI tree đổi,
> Zalo/Viber tự update, session bị Windows suspend...). Hiện tại chỉ có các lỗi môi trường/bootstrap.

## `/health` trả `Unhealthy`

Body sẽ ghi `Cannot connect to the bridge database`.

```powershell
./scripts/reset-local.ps1
```

Nếu vẫn lỗi: kiểm tra `data/bridge.db` có tồn tại và process khác có đang giữ file không.

## Port 5080 đã bị chiếm

```powershell
Get-NetTCPConnection -LocalPort 5080 | Select-Object OwningProcess
Get-Process -Id <OwningProcess>
```

Đổi port tạm thời:

```powershell
$env:Urls = 'http://localhost:5081'
dotnet run --project src/Bridge.AdminApi --no-launch-profile
```

## DB hoặc log xuất hiện trong `src/Bridge.AdminApi/` thay vì repo root

Bạn chạy `dotnet run` trực tiếp thay vì qua script. `dotnet run` đặt working directory là thư mục
project nên đường dẫn tương đối trong `appsettings.json` trỏ vào đó. Dùng `./scripts/run-local.ps1`,
hoặc tự set:

```powershell
$env:ConnectionStrings__Bridge = "Data Source=$PWD/data/bridge.db"
$env:Serilog__WriteTo__file__Args__path = "$PWD/logs/adminapi-.log"
```

## `dotnet ef` báo lỗi version không tương thích

Máy này có `dotnet-ef` global bản 7.0.8, không chạy được với EF Core 10. Repo dùng **local tool**:

```powershell
dotnet tool restore
```

Luôn gọi `dotnet ef ...` từ repository root để nó đọc `dotnet-tools.json`.

## `dotnet build` báo sai SDK version

`global.json` pin `10.0.302` với `rollForward: latestMinor`.

```powershell
dotnet --list-sdks
```

Nếu không có bản 10.x, cài .NET 10 SDK.

## Cảnh báo NU1903 về `SQLitePCLRaw.lib.e_sqlite3`

Đã xử lý: `Bridge.Infrastructure.csproj` pin `SQLitePCLRaw.bundle_e_sqlite3` lên `2.1.12` (bản EF Core
10.0.10 kéo về mặc định là `2.1.11`, dính advisory GHSA-2m69-gcr7-jv3q). Nếu cảnh báo quay lại sau khi
nâng EF Core, kiểm tra lại pin này còn cần thiết không.

## Test SQLite fail vì file bị khóa

Test tạo file SQLite thật trong `%TEMP%`. Nếu thấy lỗi `The process cannot access the file`, thường là
connection pool chưa đóng — fixture đã gọi `SqliteConnection.ClearAllPools()`; nếu thêm test mới có
DbContext riêng, nhớ dispose context trước khi xóa file.
