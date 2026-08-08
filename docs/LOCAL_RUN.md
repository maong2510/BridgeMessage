# LOCAL_RUN — chạy ViberZaloBridge trên máy local

Cập nhật lần cuối: 2026-08-08

## Prerequisites

- Windows 10/11
- .NET 10 SDK (repo pin `10.0.302` trong `global.json`, cho phép roll-forward `latestMinor`)
- Git
- PowerShell 5.1 trở lên
- Zalo Desktop — **từ Phase 5**, chưa cần bây giờ
- Viber Desktop — **từ Phase 6**, chưa cần bây giờ

**Chi phí: 0đ.** Toàn bộ dependency của version 1 (Phase 0–10) là free và cho phép dùng thương mại —
không cần mua licence, không cần đăng ký tài khoản trả phí, không cần cloud. Thứ tính phí (Zalo OA /
Viber commercial partner) chỉ xuất hiện từ Phase 11 nếu Go/No-Go quyết định đầu tư. Xem `CLAUDE.md`.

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
| `./scripts/demo-fake-bridge.ps1` | Chạy kịch bản acceptance Phase 1 trên fake connector | Thêm `-Fresh` để reset DB trước. Exit code khác 0 nếu có check fail → gate build được |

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

## Xem relay chạy thật (Phase 1)

```powershell
./scripts/demo-fake-bridge.ps1 -Fresh
```

Script bật `Demo:Enabled=true` rồi chạy **chính Bridge Agent host** — cùng DI graph, cùng
`MessageRouter`, cùng queue, cùng `RelaySender` mà production dùng, chỉ có connector là fake. Host seed
một tenant với mapping Zalo ↔ Viber hai chiều, bơm message vào fake connector và in ra thứ bridge thực
sự gửi đi:

```text
1. Zalo -> Viber: PASS
  expected: [ZALO] Minh\nHello
  actual  : [ZALO] Minh\nHello
...
DEMO PASSED - 4/4 checks
```

Bốn check: relay Zalo→Viber, relay Viber→Zalo, message do bridge account gửi không loop ngược,
duplicate inbound không gửi lại. Chạy lại **không** `-Fresh` vẫn PASS vì seed idempotent.

Muốn relay có kèm giờ (`[ZALO] Minh - 17:23`) thì set `Relay:IncludeTimestamp=true`; mặc định tắt để
khớp acceptance criteria của roadmap.

## Trạng thái Phase 1

Đang chạy được: Admin API (`/health`, `/`); Bridge Agent với relay core đầy đủ — inbound watcher,
dedup, chống loop 2 lớp, mapping resolver, queue, retry exponential backoff, persist `BridgeMessage`
theo status; demo end-to-end trên fake connector.

Chưa có: claim flow (`/bridge <token>`), UI portal cho tenant, connector Zalo/Viber thật. Retry và dedup
cache mới chỉ sống trong process — chết giữa chừng là mất, xử lý ở Phase 8.
