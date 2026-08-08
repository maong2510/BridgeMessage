# TESTING — ViberZaloBridge

Cập nhật lần cuối: 2026-08-07 (cuối Phase 0)

Quy tắc trung thực: chỉ ghi PASS khi **đã thực sự chạy** và có output. Không chạy được thì ghi
`NOT EXECUTED` kèm lý do cụ thể. Xem `.claude/skills/viber-zalo-bridge/references/conventions.md` mục 2.

## Chạy toàn bộ automated test

```powershell
./scripts/test-all.ps1
```

## Automated test hiện có (Phase 0)

| Project | Test | Kiểm chứng điều gì |
|---|---|---|
| `Bridge.Domain.Tests` | `DomainDefaultsTests` (4) | Conversation mặc định `Unclaimed` và không thuộc tenant nào; `BridgeMessage` mặc định `Pending`; mapping mặc định bật 2 chiều; `default(ClaimStatus) == Unclaimed` |
| `Bridge.Application.Tests` | `ArchitectureBoundaryTests` (3) | `Bridge.Domain`, `Bridge.Application`, `Bridge.Connectors.Abstractions` không reference FlaUI / UIAutomation / connector cụ thể |
| `Bridge.Connectors.Fake.Tests` | `FakeChatConnectorTests` (5) | Fake connector: list conversation, send thành công + capture outbound, inject send failure, watch inbound đúng thứ tự, health phản ánh state |
| `Bridge.Infrastructure.Tests` | `MigrationTests` (3) | Migration tạo đủ 4 bảng trên file SQLite thật; `Tenant.Code` unique; `BridgeMessage` round-trip đủ enum column |
| `Bridge.IntegrationTests` | `HealthEndpointTests` (1) | `GET /health` trả `200 Healthy` qua `WebApplicationFactory` với DB tạm |

**Tổng: 16 test.**

Test SQLite dùng **file thật trong temp**, không dùng in-memory provider — để migration DDL được kiểm chứng thật.

## Kết quả lần chạy gần nhất

Ngày 2026-08-07, `./scripts/test-all.ps1`:

```text
Passed! - Failed: 0, Passed: 3, Skipped: 0, Total: 3 - Bridge.Application.Tests.dll
Passed! - Failed: 0, Passed: 4, Skipped: 0, Total: 4 - Bridge.Domain.Tests.dll
Passed! - Failed: 0, Passed: 5, Skipped: 0, Total: 5 - Bridge.Connectors.Fake.Tests.dll
Passed! - Failed: 0, Passed: 1, Skipped: 0, Total: 1 - Bridge.IntegrationTests.dll
Passed! - Failed: 0, Passed: 3, Skipped: 0, Total: 3 - Bridge.Infrastructure.Tests.dll
```

Build: `0 Warning(s) 0 Error(s)`.

## Manual checklist — Phase 0

| # | Bước | Expected result | Trạng thái 2026-08-07 |
|---|---|---|---|
| 1 | `./scripts/reset-local.ps1` | In `Applying migration '<timestamp>_InitialCreate'` rồi `Local environment reset` | PASS (đã chạy) |
| 2 | `./scripts/test-all.ps1` | 16/16 pass, 0 warning | PASS (đã chạy) |
| 3 | `./scripts/smoke-test.ps1` | `GET http://localhost:5080/health -> 200 Healthy` và `SMOKE TEST PASSED` | PASS (đã chạy) |
| 4 | `./scripts/run-local.ps1` rồi mở `http://localhost:5080/health` trong browser | Trang hiện chữ `Healthy` | NOT EXECUTED — cần người mở browser |
| 5 | `./scripts/run-local.ps1 -WithAgent` | Console in `Connector health Zalo Ready` và `Connector health Viber Ready` mỗi 30s | PASS (đã chạy Agent riêng, thấy đúng 2 dòng log) |
| 6 | Xóa `data/bridge.db` rồi gọi `/health` | Trả `Unhealthy` chứ không crash | NOT EXECUTED |

## Chưa có ở Phase 0

- Relay test (Phase 1)
- Claim security gate test — 10 test bắt buộc (Phase 3), xem `references/claim-security.md`
- Connector smoke test cần GUI session (Phase 5/6)
- Real E2E Zalo ↔ Viber (Phase 7)
