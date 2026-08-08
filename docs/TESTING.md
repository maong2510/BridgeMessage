# TESTING — ViberZaloBridge

Cập nhật lần cuối: 2026-08-08

Quy tắc trung thực: chỉ ghi PASS khi **đã thực sự chạy** và có output. Không chạy được thì ghi
`NOT EXECUTED` kèm lý do cụ thể. Xem `.claude/skills/viber-zalo-bridge/references/conventions.md` mục 2.

## Tooling test — chỉ dùng thứ miễn phí

| Package | Licence | Ghi chú |
|---|---|---|
| xUnit | Apache-2.0 | |
| **FluentAssertions 7.2.0** | Apache-2.0 | **Pin cứng.** v8+ là commercial licence có phí — không nâng. Xem `docs/TROUBLESHOOTING.md`. |
| `Microsoft.AspNetCore.Mvc.Testing` | MIT | `WebApplicationFactory` cho integration test |
| `Microsoft.NET.Test.Sdk`, `coverlet.collector` | MIT | |

Version 1 của dự án (Phase 0–10) không dùng bất kỳ tool test trả phí nào. Thêm package test mới phải
kiểm licence trước — checklist ở `references/conventions.md` §7.1.

Build cũng bật NuGet audit: advisory từ mức `moderate` trở lên **fail build**, nên `./scripts/test-all.ps1`
đồng thời là một lần quét bảo mật dependency.

## Chạy toàn bộ automated test

```powershell
./scripts/test-all.ps1
```

## Automated test hiện có (Phase 0–1)

| Project | Test | Kiểm chứng điều gì |
|---|---|---|
| `Bridge.Domain.Tests` | `DomainDefaultsTests` (4) | Conversation mặc định `Unclaimed` và không thuộc tenant nào; `BridgeMessage` mặc định `Pending`; mapping mặc định bật 2 chiều; `default(ClaimStatus) == Unclaimed` |
| `Bridge.Application.Tests` | `ArchitectureBoundaryTests` (3) | `Bridge.Domain`, `Bridge.Application`, `Bridge.Connectors.Abstractions` không reference FlaUI / UIAutomation / connector cụ thể |
| `Bridge.Application.Tests` | `MessageRelayTests` (9) | **9 test bắt buộc của roadmap Phase 1** — bảng ánh xạ 1-1 ở dưới |
| `Bridge.Application.Tests` | `RelayGuardTests` (8) | Conversation lạ bị discard; `Unclaimed`/`Disconnected` discard **trước khi** ghi row nào; echo bị chặn kể cả khi không quy được tác giả; hết dedup window thì relay lại; không mapping; mapping trỏ chéo tenant; message không phải text |
| `Bridge.Application.Tests` | `MessageFormatterTests` (4) | Format mặc định `[ZALO] Minh` / `Hello` (không timestamp); biến thể có giờ khi `IncludeTimestamp = true`; normalize `\r\n` và whitespace thừa |
| `Bridge.Connectors.Fake.Tests` | `FakeChatConnectorTests` (5) | Fake connector: list conversation, send thành công + capture outbound, inject send failure, watch inbound đúng thứ tự, health phản ánh state |
| `Bridge.Infrastructure.Tests` | `MigrationTests` (3) | Migration tạo đủ 4 bảng trên file SQLite thật; `Tenant.Code` unique; `BridgeMessage` round-trip đủ enum column |
| `Bridge.Infrastructure.Tests` | `BridgeRepositoryTests` (3) | Seeder idempotent (chạy 2 lần vẫn 1 tenant); EF resolve conversation theo external id rồi fallback display name, sai platform trả null; tìm mapping từ cả 2 phía + persist đổi status |
| `Bridge.IntegrationTests` | `HealthEndpointTests` (1) | `GET /health` trả `200 Healthy` qua `WebApplicationFactory` với DB tạm |

**Tổng: 40 test.**

Test SQLite dùng **file thật trong temp**, không dùng in-memory provider — để migration DDL được kiểm chứng thật.

### 9 test bắt buộc Phase 1 — ánh xạ 1-1 với roadmap

| # | Roadmap | Test trong `MessageRelayTests` |
|---|---|---|
| 1 | Zalo → Viber relay OK | `Zalo_message_is_relayed_to_the_mapped_Viber_conversation` |
| 2 | Viber → Zalo relay OK | `Viber_message_is_relayed_to_the_mapped_Zalo_conversation` |
| 3 | Disabled direction không relay | `Disabled_direction_is_not_relayed_while_the_other_direction_still_works` |
| 4 | Disabled mapping không relay | `Disabled_mapping_is_not_relayed_in_either_direction` |
| 5 | Duplicate inbound không gửi lại | `Duplicate_inbound_message_is_recorded_but_not_sent_again` |
| 6 | Message của bridge account không loop | `Message_written_by_the_bridge_account_does_not_loop_back` |
| 7 | Send fail tạm thời → retry → success | `Transient_send_failure_is_retried_and_then_succeeds` |
| 8 | Send fail quá số lần → `Failed` | `Send_failing_past_the_attempt_limit_ends_as_Failed` |
| 9 | Tenant isolation | `Message_from_one_tenant_never_reaches_another_tenants_conversation` |

Retry test **không chờ thật**: backoff đi qua `IDelayProvider`, test dùng bản no-op có ghi lại
danh sách delay đã yêu cầu, nên vẫn khẳng định được exponential backoff mà suite chạy trong vài giây.

## Kết quả lần chạy gần nhất

Ngày 2026-08-08, `./scripts/test-all.ps1`:

```text
Passed! - Failed: 0, Passed:  4, Skipped: 0, Total:  4 - Bridge.Domain.Tests.dll
Passed! - Failed: 0, Passed:  5, Skipped: 0, Total:  5 - Bridge.Connectors.Fake.Tests.dll
Passed! - Failed: 0, Passed: 24, Skipped: 0, Total: 24 - Bridge.Application.Tests.dll
Passed! - Failed: 0, Passed:  1, Skipped: 0, Total:  1 - Bridge.IntegrationTests.dll
Passed! - Failed: 0, Passed:  6, Skipped: 0, Total:  6 - Bridge.Infrastructure.Tests.dll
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

## Manual checklist — Phase 1

| # | Bước | Expected result | Trạng thái 2026-08-08 |
|---|---|---|---|
| 1 | `./scripts/demo-fake-bridge.ps1 -Fresh` | `DEMO PASSED - 4/4 checks`, exit code 0 | PASS (đã chạy) |
| 2 | Chạy lại lần 2, **không** `-Fresh` | Vẫn PASS. Seed idempotent — không tạo tenant thứ hai | PASS (đã chạy — cùng tenant id `1417053b-…` với lần `-Fresh`) |
| 3 | Mở `data/bridge.db`, xem bảng `BridgeMessages` | Có row `Status=2` (Sent) cho cả 2 chiều, và row `Status=4` (IgnoredDuplicate) | PASS (đã query, output ở dưới) |

Output thật của bước 3 sau 2 lần chạy demo (nên `Count=2` mỗi nhóm):

```text
Status=2 Src=1 Dst=2 Sender=Minh Count=2 Text=[ZALO] Minh\nHello
Status=2 Src=2 Dst=1 Sender=Lan  Count=2 Text=[VIBER] Lan\nChao Minh
Status=4 Src=1 Dst=2 Sender=Minh Count=2 Text=[ZALO] Minh\nHello
```

`Src`/`Dst`: `1 = Zalo`, `2 = Viber`. `Status`: `2 = Sent`, `4 = IgnoredDuplicate`. Đúng như thiết kế,
message `IgnoredOwnMessage` **không** có row nào — chống loop chặn trước khi persist.

> Máy không có `sqlite3` CLI, và Windows PowerShell 5.1 không load được assembly .NET 10 nên
> `Add-Type` với `Microsoft.Data.Sqlite.dll` sẽ fail. Cách nhanh nhất là một file-based app .NET 10
> (`dotnet run check.cs` với `#:package Microsoft.Data.Sqlite@10.0.10`), hoặc dùng DB Browser for SQLite.

Demo chạy **bên trong chính Bridge Agent host** (bật bằng `Demo:Enabled=true`), cùng DI graph với
production — chỉ có connector là fake. Một demo tự new object graph riêng thì xanh cũng không chứng
minh được gì về wiring, nên đừng thay bằng script standalone.

## Chưa có ở Phase 1

- Claim security gate test — 10 test bắt buộc (Phase 3), xem `references/claim-security.md`
- Connector smoke test cần GUI session (Phase 5/6)
- Real E2E Zalo ↔ Viber (Phase 7)
- Test cho retry sống sót qua restart process, và dedup cache persist (Phase 8 — xem `docs/PROJECT_STATE.md` mục nợ kỹ thuật)
