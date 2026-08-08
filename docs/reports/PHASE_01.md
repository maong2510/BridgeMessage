# Phase 1 Report — Message Core + Fake end-to-end bridge

Ngày: 2026-08-08 · Phase status: **DONE**

---

## 1. Summary

Relay core đã chạy end-to-end trên fake connector: **40/40 automated test pass**, build **0 warning**,
và `./scripts/demo-fake-bridge.ps1 -Fresh` in ra `DEMO PASSED - 4/4 checks` với đúng format acceptance
của roadmap (`[ZALO] Minh` / `Hello`).

Điều đáng chú ý nhất: demo **chạy bên trong chính Bridge Agent host**, không phải một script tự new
các class ra rồi gọi tay. Cùng DI graph, cùng `MessageRouter`, cùng `Channel` queue, cùng `RelaySender`
mà production sẽ dùng — chỉ có connector là fake. Nếu Phase 5 cắm Zalo Desktop thật vào, thứ duy nhất
đổi là 2 dòng trong `src/Bridge.Agent/Program.cs`. Một demo tự dựng object graph riêng thì xanh cũng
không chứng minh được điều gì về wiring.

Thứ nhì: thứ tự pipeline `Identify -> Registry check -> Process/Discard` đã có test bảo vệ. Conversation
chưa claim bị discard **trước khi** có bất kỳ row nào được ghi, và log ở nhánh đó không chứa tên group
lẫn nội dung tin — vì bridge account dùng chung cho mọi tenant nên một group lạ trong sidebar là group
của người khác.

## 2. Files changed

**`src/Bridge.Application`** (trước Phase 1 là project rỗng):

| File | Việc |
|---|---|
| `RelayOptions.cs` | Số lần gửi, backoff, dedup window, `IncludeTimestamp` |
| `Abstractions/IChatConnectorRegistry.cs` | Tra connector theo platform |
| `Abstractions/IBridgeRepository.cs` | Bề mặt persistence do Application sở hữu |
| `Abstractions/IDelayProvider.cs` | Backoff đi qua đây để test không phải chờ thật |
| `Relay/RelayModels.cs` | `RelayOutcome`, `RelayDecision`, `RelayRoute`, `RelayWorkItem` |
| `Relay/MessageFormatter.cs` | Format `[PLATFORM] Sender` + normalize xuống dòng |
| `Relay/BridgeMappingResolver.cs` | Mapping + hướng + tenant của destination |
| `Relay/Deduplicator.cs` | Dedup inbound + fingerprint outbound chống loop |
| `Relay/RelayQueue.cs` | `Channel<RelayWorkItem>` bounded 1000 |
| `Relay/MessageRouter.cs` | Toàn bộ decision table |
| `Relay/RelaySender.cs` | Gửi + retry exponential backoff + cập nhật status |
| `DependencyInjection.cs` | `AddBridgeApplication()` |

**`src/Bridge.Infrastructure`**: `EfBridgeRepository.cs`, `DemoSeeder.cs`, `DependencyInjection.cs` (đăng ký 2 cái trên).

**`src/Bridge.Agent`**: `InboundWatcherService.cs`, `RelaySenderService.cs`, `DemoScenarioService.cs`, `Program.cs` (wire relay + demo gate).

**`src/Connectors/Bridge.Connectors.Fake`**: thêm `FailNextSends` (lỗi tạm thời) và `SendAttempts`.
`FailSendWithErrorCode` sẵn có chỉ mô tả lỗi vĩnh viễn — không dùng để test được nhánh retry-rồi-thành-công.

**`tests`**: `MessageRelayTests.cs` (9 test bắt buộc), `RelayGuardTests.cs` (8), `MessageFormatterTests.cs` (4),
`Support/RelayTestHarness.cs`, `Support/InMemoryBridgeRepository.cs`, `Bridge.Infrastructure.Tests/BridgeRepositoryTests.cs` (3).

**`scripts/demo-fake-bridge.ps1`**: mới.

## 3. Quyết định kiến trúc

- **Format mặc định không có timestamp.** Roadmap Phase 1 acceptance yêu cầu đúng `[ZALO] Minh` /
  `Hello`, nhưng `references/architecture.md` §6 lại ghi `[ZALO] Nguyễn Minh - 17:23`. Hai chỗ mâu
  thuẫn nhau. Chọn theo acceptance criteria (nó là cái gate), và giữ biến thể có giờ sau
  `RelayOptions.IncludeTimestamp = true` — có test riêng. Không xoá biến thể kia vì nhóm chat đông
  người thì mốc giờ hữu ích, cứ để người dùng bật.
- **Dedup dùng TTL cache, không dùng time-bucket hash.** `architecture.md` §7 mô tả fingerprint gồm
  `timeBucket`. Vấn đề: message gửi lúc 10:29:59 và đọc lại lúc 10:30:01 rơi vào 2 bucket khác nhau →
  echo lọt lưới. Cache theo TTL 60s không có biên như vậy. Đây là lệch có chủ ý so với tài liệu.
- **`IgnoredDuplicate` được persist, `IgnoredUnclaimed` thì không.** Duplicate xảy ra trên conversation
  đã claim nên ghi lại là hợp lệ và cần thiết — số `IgnoredDuplicate` tăng dần chính là cách phát hiện
  connector bắt đầu đọc lặp màn hình. Unclaimed thì tuyệt đối không ghi gì.
- **`RelaySender` là class thường, không phải `BackgroundService`.** Giữ `Bridge.Application` không
  phụ thuộc `Microsoft.Extensions.Hosting`, và test drive được trọn một lần gửi mà không cần dựng host.
  Vỏ hosted service nằm ở `Bridge.Agent`.
- **Chống loop 2 lớp.** Lớp chính là `SentByBridgeAccount` trên message inbound. Lớp hai là fingerprint
  outbound — cần thiết vì UI Automation trên desktop thường không quy được tác giả của một dòng chat.
  Có test riêng cho lớp hai (`Echo_of_bridge_output_is_ignored_even_when_the_sender_cannot_be_attributed`).
- **Mapping trỏ chéo tenant bị từ chối ở resolver.** Một row hỏng trong DB không được phép trở thành rò
  rỉ cross-tenant. Resolver kiểm `mapping.TenantId == source.TenantId` và `destination.TenantId == source.TenantId`.
- **Queue bounded 1000, `FullMode = Wait`.** Nếu connector đích treo thì backpressure ngược lên reader
  tốt hơn là một queue phình âm thầm hàng giờ trên máy không có người trực.

## 4. Commands executed

```powershell
dotnet build                        # 0 Warning, 0 Error
./scripts/test-all.ps1              # 40/40 pass
./scripts/demo-fake-bridge.ps1 -Fresh   # DEMO PASSED - 4/4 checks
./scripts/demo-fake-bridge.ps1          # lần 2, không reset DB -> vẫn 4/4, không sinh tenant mới
```

## 5. Automated test results

`./scripts/test-all.ps1`, 2026-08-08:

```text
Passed! - Failed: 0, Passed:  4, Skipped: 0, Total:  4 - Bridge.Domain.Tests.dll
Passed! - Failed: 0, Passed:  5, Skipped: 0, Total:  5 - Bridge.Connectors.Fake.Tests.dll
Passed! - Failed: 0, Passed: 24, Skipped: 0, Total: 24 - Bridge.Application.Tests.dll
Passed! - Failed: 0, Passed:  1, Skipped: 0, Total:  1 - Bridge.IntegrationTests.dll
Passed! - Failed: 0, Passed:  6, Skipped: 0, Total:  6 - Bridge.Infrastructure.Tests.dll
```

Build: `0 Warning(s) 0 Error(s)`.

### 9 test bắt buộc của roadmap — ánh xạ 1-1

| # | Roadmap | Test |
|---|---|---|
| 1 | Zalo -> Viber relay OK | `Zalo_message_is_relayed_to_the_mapped_Viber_conversation` |
| 2 | Viber -> Zalo relay OK | `Viber_message_is_relayed_to_the_mapped_Zalo_conversation` |
| 3 | Disabled direction không relay | `Disabled_direction_is_not_relayed_while_the_other_direction_still_works` |
| 4 | Disabled mapping không relay | `Disabled_mapping_is_not_relayed_in_either_direction` |
| 5 | Duplicate inbound không gửi lại | `Duplicate_inbound_message_is_recorded_but_not_sent_again` |
| 6 | Message của bridge account không loop | `Message_written_by_the_bridge_account_does_not_loop_back` |
| 7 | Send fail tạm thời -> retry -> success | `Transient_send_failure_is_retried_and_then_succeeds` |
| 8 | Send fail quá số lần -> `Failed` | `Send_failing_past_the_attempt_limit_ends_as_Failed` |
| 9 | Tenant isolation | `Message_from_one_tenant_never_reaches_another_tenants_conversation` |

## 6. Demo output thật

`./scripts/demo-fake-bridge.ps1 -Fresh`, 2026-08-08 08:39:

```text
=== DEMO FAKE BRIDGE =========================================
Tenant   : DEMO (1417053b-b3b9-4274-a2f8-42b2112eff5e)
Zalo     : Demo Zalo Group (a18a2314-9e3f-4830-8785-22187ca8fb77)
Viber    : Demo Viber Group (4f00b6fe-db2c-4e46-a12d-bd25d2aa36c3)
Mapping  : two-way (1a8499f6-1449-4d2c-85d4-9f9c534ef931)
==============================================================
[08:39:50 INF] Inbound Zalo -> Queued
[08:39:50 INF] Relayed message 1f4a7a01-... to Viber on attempt 1

1. Zalo -> Viber: PASS
  expected: [ZALO] Minh\nHello
  actual  : [ZALO] Minh\nHello
[08:39:50 INF] Inbound Viber -> Queued
[08:39:50 INF] Relayed message 56781c85-... to Zalo on attempt 1

2. Viber -> Zalo: PASS
  expected: [VIBER] Lan\nChao Minh
  actual  : [VIBER] Lan\nChao Minh
[08:39:50 INF] Inbound Zalo -> IgnoredOwnMessage

3. Bridge message does not loop: PASS
  destination send count expected 1, actual 1
[08:39:51 INF] Inbound Zalo -> IgnoredDuplicate

4. Duplicate inbound is not resent: PASS
  destination send count expected 1, actual 1

DEMO PASSED - 4/4 checks
```

Script exit code 0. Nếu bất kỳ check nào fail, `Environment.ExitCode = 1` và script báo lỗi — dùng gate build được.

## 7. Manual tests required

Cả 3 đã chạy thật, không còn `NOT EXECUTED`.

| # | Bước | Expected | Kết quả |
|---|---|---|---|
| 1 | `./scripts/demo-fake-bridge.ps1 -Fresh` | `DEMO PASSED - 4/4 checks` | PASS — output ở mục 6 |
| 2 | Chạy lại lần 2 **không** `-Fresh` | Vẫn PASS. Seed idempotent, không tạo tenant thứ hai | PASS — 08:46:12, tenant vẫn là `1417053b-b3b9-4274-a2f8-42b2112eff5e`, đúng id của lần `-Fresh` |
| 3 | Mở `data/bridge.db`, xem bảng `BridgeMessages` | Có row `Status=2` (Sent) cho cả 2 chiều và row `Status=4` (IgnoredDuplicate) | PASS — query ở dưới |

```text
Status=2 Src=1 Dst=2 Sender=Minh Count=2 Text=[ZALO] Minh\nHello
Status=2 Src=2 Dst=1 Sender=Lan  Count=2 Text=[VIBER] Lan\nChao Minh
Status=4 Src=1 Dst=2 Sender=Minh Count=2 Text=[ZALO] Minh\nHello
```

`Count=2` vì demo đã chạy 2 lần trên cùng DB. Đáng chú ý: **không có row nào cho `IgnoredOwnMessage`** —
đúng thiết kế, nhánh chống loop trả về trước khi persist. Chỉ `IgnoredDuplicate` mới được ghi, vì nó xảy
ra trên conversation đã claim và số row tăng dần chính là tín hiệu connector bắt đầu đọc lặp màn hình.

Cách query: máy không có `sqlite3` CLI, và Windows PowerShell 5.1 chạy trên .NET Framework nên
`Add-Type` với `Microsoft.Data.Sqlite.dll` của .NET 10 sẽ ném `ReflectionTypeLoadException`. Dùng một
file-based app .NET 10 (`dotnet run check.cs` với `#:package Microsoft.Data.Sqlite@10.0.10`) là nhanh nhất.

## 8. Known limitations

- **Retry chỉ sống trong process.** Agent chết giữa chừng thì message kẹt ở `Sending` và không ai nhặt
  lại. Cần một lượt quét lúc khởi động ở **Phase 8**.
- **Dedup cache nằm trong RAM.** Restart là mất, nên ngay sau restart có thể relay lại một message vừa
  gửi. Phase 8.
- **Chưa có claim flow.** Conversation được seed sẵn `Claimed`. Phase 2 làm UI, Phase 3 là gate bảo mật.
- **Chỉ text.** `ChatMessageType` mới có `Text`; ảnh/file bị `IgnoredUnsupportedType`.
- **Queue capacity 1000 hard-code** trong `AddBridgeApplication`. Chưa cần cấu hình.

## 9. Phase status

Phase 1 **DONE**. Phase tiếp theo: Phase 2 — Tenant Portal + Claim Session UI.
