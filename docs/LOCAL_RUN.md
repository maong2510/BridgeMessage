# LOCAL_RUN — chạy ViberZaloBridge trên máy local

Cập nhật lần cuối: 2026-08-07 (cuối Phase 0)

## Prerequisites

- Windows 10/11
- .NET 10 SDK (repo pin `10.0.302` trong `global.json`, cho phép roll-forward `latestMinor`)
- Git
- PowerShell 5.1 trở lên
- Zalo Desktop — **từ Phase 5**, chưa cần bây giờ
- Viber Desktop — **từ Phase 6**, chưa cần bây giờ

Kiểm tra nhanh:

```powershell
dotnet --version
git --version
```

## First run

```powershell
git clone <repo-url> ViberZaloBridge
cd ViberZaloBridge
./scripts/reset-local.ps1
./scripts/test-all.ps1
./scripts/run-local.ps1
```

Sau đó mở `http://localhost:5080/health` — phải trả về `Healthy`.

## Scripts

| Script | Việc | Ghi chú |
|---|---|---|
| `./scripts/reset-local.ps1` | Xóa DB + log, chạy lại migration | Thêm `-KeepLogs` nếu muốn giữ log |
| `./scripts/test-all.ps1` | restore + build + test toàn bộ solution | |
| `./scripts/run-local.ps1` | Chạy Admin API | Thêm `-WithAgent` để chạy kèm Bridge Agent |
| `./scripts/smoke-test.ps1` | Kiểm tra `/health` = `Healthy` | Tự start Admin API nếu chưa chạy, rồi tự tắt |

Tất cả script tự resolve đường dẫn theo repository root — không cần sửa absolute path.

## URLs

- Admin UI: `http://localhost:5080`
- Health: `http://localhost:5080/health`

## Data

- SQLite: `./data/bridge.db`
- Logs: `./logs/adminapi-<ngày>.log`, `./logs/agent-<ngày>.log` (rolling theo ngày, giữ 14 file)

`data/` và `logs/` **không** commit vào git.

> **Vì sao script phải set biến môi trường:** `dotnet run` đặt working directory là thư mục project,
> nên đường dẫn tương đối trong `appsettings.json` sẽ ghi vào `src/Bridge.AdminApi/` thay vì repo root.
> Script ghi đè `ConnectionStrings__Bridge` và `Serilog__WriteTo__file__Args__path` bằng đường dẫn tuyệt đối.
> Nếu bạn chạy `dotnet run` tay mà không qua script, DB và log sẽ nằm trong thư mục project.

## Stop

- `Ctrl+C` trong cửa sổ đang chạy `run-local.ps1`
- Từ Phase 8 sẽ có `./scripts/stop-bridge.ps1`

## Reset

```powershell
./scripts/reset-local.ps1
```

## Migration

Tool `dotnet-ef` là **local tool** (pin 10.0.10 trong `dotnet-tools.json`), không dùng bản global:

```powershell
dotnet tool restore
dotnet ef migrations add <Tên> --project src/Bridge.Infrastructure --output-dir Migrations
dotnet ef database update --project src/Bridge.Infrastructure --connection "Data Source=$PWD/data/bridge.db"
```

## Trạng thái Phase 0

Đang chạy được: Admin API (`/health`, `/`), Bridge Agent (log connector health mỗi 30s bằng Fake Connector).
Chưa có: relay message, claim flow, UI portal, Zalo/Viber thật.
