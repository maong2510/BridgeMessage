# Viber - Zalo Group Bridge
## Tài liệu kiến trúc, roadmap MVP miễn phí và prompt triển khai theo phase cho AI Coding Agent

**Phiên bản:** 2.0 - Multi-tenant Claim Architecture  
**Ngày:** 07/08/2026  
**Mục tiêu:** Xây dựng POC/MVP chạy local trên một PC Windows 24/7, dùng một tài khoản trung gian Zalo và một tài khoản trung gian Viber để relay tin nhắn hai chiều giữa các cặp group đã cấu hình. Giai đoạn đầu ưu tiên chi phí gần 0, kiểm chứng độ ổn định với 1-10 khách trước khi đầu tư API chính thức.

> **Lưu ý quan trọng:** Zalo personal account và Viber normal group không cung cấp public API chính thức phù hợp hoàn toàn với bài toán này. MVP free vì vậy dùng Desktop Connector/UI Automation và phải được coi là POC/beta, không cam kết SLA. Tài liệu Zalo Developers hiện công khai OA/OpenAPI và mục “Nhóm chat - GMF”; Viber REST Bot API công khai gửi tới subscriber user và Viber Group thường không phải bot-group API. Khi mô hình chứng minh nhu cầu, ưu tiên migrate Zalo sang OA/OpenAPI/GMF và làm việc với Viber để có giải pháp commercial/partner phù hợp.

---

# 1. Bài toán nghiệp vụ

Một nhân viên ở môi trường công ty không truy cập được Zalo nhưng vẫn dùng được Viber. Khách hàng của nhân viên lại chủ yếu sử dụng Zalo, dẫn tới nguy cơ bỏ lỡ tin nhắn. Hệ thống cần tạo một “bridge” giữa hai group độc lập:

```text
Zalo Group A                        Viber Group B
- Khách hàng                        - Nhân viên
- Nhân viên (có thể có)             - Team nội bộ
- BridgeZalo                        - BridgeViber
        |                                   |
        +----------- Bridge Agent ----------+
```

Khi `Nguyễn Minh` nhắn trong Zalo Group A:

```text
Anh kiểm tra giúp em hợp đồng.
```

Viber Group B nhận:

```text
[ZALO] Nguyễn Minh
Anh kiểm tra giúp em hợp đồng.
```

Chiều ngược lại tương tự:

```text
[VIBER] Lan
Chị đã nhận được rồi nhé.
```

## 1.1 Nguyên tắc onboarding và tenant isolation

Khách **không đăng nhập tài khoản Zalo/Viber cá nhân vào phần mềm bridge** và **không bao giờ được xem danh sách toàn bộ group mà shared bridge account đang tham gia**. Với mô hình dùng chung `BridgeZalo` và `BridgeViber`, việc expose `GetConversations()` trực tiếp cho customer sẽ làm lộ tên group/cấu trúc khách hàng khác.

MVP dùng cơ chế **One-Time Group Claim**:

1. Chủ hệ thống tạo và quản lý `BridgeZalo` và `BridgeViber`.
2. Customer đăng nhập portal bằng tenant của mình và bấm `Create Bridge`.
3. Backend sinh một `SetupSession` cùng mã claim dùng một lần, ví dụ `BR-Q7K4-M2PX`, TTL mặc định 10 phút.
4. Customer thêm `BridgeZalo` vào Zalo group cần đồng bộ và `BridgeViber` vào Viber group tương ứng.
5. Customer gửi `/bridge BR-Q7K4-M2PX` trong **chính hai group** đó.
6. Agent chỉ nhận diện claim token trong conversation chưa đăng ký; nội dung khác của unclaimed conversation phải bị discard, không lưu DB và không log message body.
7. Backend bind Zalo conversation và Viber conversation vừa claim vào đúng `TenantId`/`SetupSession`.
8. Khi đủ hai đầu, hệ thống tạo `BridgeMapping`; customer chỉ thấy conversation/mapping thuộc tenant của mình.
9. Token hết hạn hoặc dùng xong phải vô hiệu; database chỉ lưu hash của token, không lưu raw token.

Luồng chuẩn:

```text
Customer A -> Create Bridge -> BR-Q7K4-M2PX

Zalo Group A                   Viber Group A
/bridge BR-Q7K4-M2PX           /bridge BR-Q7K4-M2PX
       |                               |
       +---------- Bridge Agent -------+
                       |
                 Validate Claim
                       |
          Tenant A / SetupSession
                       |
             Zalo A <-> Viber A
```

**Nguyên tắc bắt buộc:** customer-facing API không được có endpoint kiểu `GET /all-groups`. Chỉ Agent/Admin nội bộ có thể discover conversation kỹ thuật; portal của customer chỉ query dữ liệu đã được claim và scoped theo `TenantId`.

# 2. Mục tiêu MVP và giới hạn

## 2.1 Mục tiêu

- Chạy trên **một PC Windows 24/7**.
- Chi phí nền tảng ban đầu gần **0 đồng** ngoài điện/Internet sẵn có.
- Dùng **1 Zalo bridge account + 1 Viber bridge account** phục vụ nhiều mapping.
- Hỗ trợ 1 khách đầu tiên, sau đó mở rộng beta lên khoảng 10 khách.
- Tin nhắn text hai chiều với sender name, source platform và timestamp.
- Mapping group bằng **one-time claim code**, không expose global group list, có chống loop.
- Có log, retry, health-check và cảnh báo lỗi.
- Mỗi phase đều có cách chạy local và self-test.
- Kiến trúc connector tách biệt để sau này thay Desktop Connector bằng Official API mà không viết lại core.

## 2.2 Không làm trong MVP đầu tiên

- Không hỗ trợ image/video/voice/sticker/file ở phase đầu.
- Không tự bypass OTP, CAPTCHA, anti-bot hoặc security control.
- Không reverse-engineer protocol/private API làm kiến trúc mặc định.
- Không lưu mật khẩu hoặc OTP của tài khoản khách.
- Không cam kết exactly-once delivery; mục tiêu là at-least-once + deduplication.
- Không triển khai multi-PC/high availability trước khi POC chứng minh nhu cầu.
- Không cho customer browse/discover group của shared bridge account.
- Không lưu nội dung từ unclaimed conversations ngoài phần tối thiểu cần để detect claim token.

---

# 3. Kiến trúc tổng thể MVP free

```text
+-------------------------------------------------------------+
|                    WINDOWS BRIDGE PC                        |
|                                                             |
|  +-------------+        +------------------------------+    |
|  | Zalo Desktop|<------>| ZaloDesktopConnector         |    |
|  | BridgeZalo  |        +------------------------------+    |
|  +-------------+                     |                       |
|                                      v                       |
|                        +---------------------------+          |
|                        |      Message Router       |          |
|                        | Mapping / Dedup / Retry   |          |
|                        +---------------------------+          |
|                                      ^                       |
|  +-------------+        +------------------------------+    |
|  |Viber Desktop|<------>| ViberDesktopConnector        |    |
|  |BridgeViber  |        +------------------------------+    |
|  +-------------+                                             |
|                                                             |
|  +-------------------------------------------------------+  |
|  | Tenant Portal / Claim Service / SQLite / Serilog    |  |
|  +-------------------------------------------------------+  |
+-------------------------------------------------------------+
```

## 3.1 Stack đề xuất

- .NET 10 / C#.
- ASP.NET Core Minimal API hoặc MVC cho local admin.
- WPF cho desktop management UI nếu cần tương tác trực tiếp với agent.
- FlaUI + Windows UI Automation làm abstraction cho Desktop Connector.
- SQLite + EF Core.
- `System.Threading.Channels` cho in-process message queue.
- Serilog cho structured logging.
- xUnit + FluentAssertions cho unit/integration tests.
- Optional: Playwright cho admin web UI tests.
- Optional: Telegram/Email webhook alert ở beta, không phải core phase đầu.

## 3.2 Solution structure

```text
ViberZaloBridge.sln
src/
  Bridge.Domain/
  Bridge.Application/
  Bridge.Infrastructure/
  Bridge.Agent/
  Bridge.AdminApi/
  Bridge.AdminUi/                 # optional WPF/Web
  Connectors/
    Bridge.Connectors.Abstractions/
    Bridge.Connectors.Fake/
    Bridge.Connectors.ZaloDesktop/
    Bridge.Connectors.ViberDesktop/
tests/
  Bridge.Domain.Tests/
  Bridge.Application.Tests/
  Bridge.Infrastructure.Tests/
  Bridge.Connectors.Fake.Tests/
  Bridge.IntegrationTests/
scripts/
  run-local.ps1
  reset-local.ps1
  test-all.ps1
  smoke-test.ps1
docs/
  LOCAL_RUN.md
  TESTING.md
  TROUBLESHOOTING.md
```

---

# 4. Domain model tối thiểu

## 4.1 Tenant/Customer

```text
Tenant
- Id
- Code
- Name
- Status
- CreatedAt
```

Tất cả dữ liệu customer-facing bắt buộc có `TenantId`. Tenant scoping phải được enforce ở service/repository layer; không chỉ filter ở UI.

## 4.2 Conversation

```text
Conversation
- Id
- TenantId
- Platform                 # Zalo / Viber
- ExternalConversationId   # stable ID nếu connector lấy được
- DisplayName
- Fingerprint              # fallback nếu chưa có stable ID
- ClaimStatus              # Unclaimed / Claimed / Disconnected
- ClaimedAt
- ClaimedBySetupSessionId
- IsActive
- LastSeenAt
```

Không được chỉ dùng `DisplayName` làm khóa. Conversation chưa claim không được xuất hiện trên customer portal.

## 4.3 BridgeSetupSession và ConversationClaim

```text
BridgeSetupSession
- Id
- TenantId
- Code
- Status                   # Waiting / Ready / Activated / Expired / Cancelled
- ExpiresAt
- ZaloConversationId
- ViberConversationId
- CreatedAt
- ActivatedAt
```

```text
ConversationClaim
- Id
- TenantId
- SetupSessionId
- Platform
- CodeHash                 # SHA-256/HMAC của token, không lưu raw token
- ExpiresAt
- UsedAt
- ConversationId
- Status                   # Pending / Used / Expired / Revoked
```

MVP có thể dùng cùng một bridge code cho Zalo và Viber trong một `SetupSession`; backend vẫn phải kiểm tra mỗi platform chỉ claim tối đa một conversation.

## 4.4 BridgeMapping

```text
BridgeMapping
- Id
- TenantId
- ZaloConversationId
- ViberConversationId
- SyncZaloToViber
- SyncViberToZalo
- Enabled
- CreatedAt
```

Cả hai conversation phải `Claimed`, cùng `TenantId` và thuộc setup session hợp lệ trước khi tạo mapping.

## 4.5 BridgeMessage

```text
BridgeMessage
- Id
- TenantId
- MappingId
- SourcePlatform
- SourceConversationId
- SourceMessageId
- SenderId
- SenderName
- MessageType
- Text
- Timestamp
- DestinationPlatform
- DestinationConversationId
- DestinationMessageId
- Status
- RetryCount
- Error
- CreatedAt
- UpdatedAt
```

**Privacy rule:** `BridgeMessage` chỉ được tạo sau khi source conversation đã được claim/registered. Với unclaimed conversation, Agent chỉ được kiểm tra pattern claim; mọi nội dung khác phải discard.

## 4.6 Connector abstraction

```csharp
public interface IChatConnector
{
    ChatPlatform Platform { get; }

    Task<IReadOnlyList<ChatConversation>> GetConversationsAsync(
        CancellationToken cancellationToken);

    Task<SendResult> SendTextAsync(
        SendTextRequest request,
        CancellationToken cancellationToken);

    IAsyncEnumerable<IncomingChatMessage> WatchMessagesAsync(
        CancellationToken cancellationToken);

    Task<ConnectorHealth> GetHealthAsync(
        CancellationToken cancellationToken);
}
```

Core không được reference FlaUI, Zalo hoặc Viber trực tiếp.

---

# 5. Quy tắc relay và chống loop

## 5.1 Message format

Zalo -> Viber:

```text
[ZALO] Nguyễn Minh - 17:23
Anh kiểm tra giúp em hợp đồng.
```

Viber -> Zalo:

```text
[VIBER] Lan - 17:25
Chị đã nhận được rồi nhé.
```

## 5.2 Deduplication

Mỗi outbound message tạo fingerprint:

```text
SHA256(
  destinationPlatform +
  destinationConversationId +
  normalizedText +
  timeBucket
)
```

Ngoài ra ưu tiên bỏ qua message có sender là bridge account của chính nền tảng đó. Cache fingerprint outbound 30-120 giây trong SQLite/in-memory cache.

## 5.3 Delivery semantics

- Core dùng **at-least-once delivery**.
- Nếu send fail: retry exponential backoff.
- Nếu không chắc message đã gửi thành công hay chưa, dedup phải ngăn duplicate trong khoảng thời gian hợp lý.
- Mỗi failure cần có structured log và trạng thái message.

---

# 6. Quy tắc phát triển bắt buộc cho AI Coding Agent

Mỗi phase **chỉ được coi là DONE khi đủ tất cả điều kiện sau**:

1. Code compile thành công bằng `dotnet build`.
2. Unit/integration tests của phase pass bằng `dotnet test`.
3. Có hướng dẫn chạy local cập nhật trong `docs/LOCAL_RUN.md`.
4. Có script PowerShell chạy local từ clean checkout.
5. Có script self-test/smoke-test nếu phase cho phép automation.
6. Agent tự chạy các test có thể chạy trong môi trường hiện tại.
7. Agent ghi kết quả test thực tế, không chỉ nói “nên chạy”.
8. Nếu test nào cần Zalo/Viber Desktop hoặc login thật và agent không thể tự thao tác, agent phải:
   - tạo test harness/fake connector;
   - cung cấp checklist manual test từng bước;
   - ghi rõ expected result;
   - không giả vờ test đã pass.
9. Không commit secret/token/password/OTP.
10. Mọi dependency mới phải nêu lý do.
11. Không triển khai phase kế tiếp nếu acceptance criteria phase hiện tại chưa đạt, trừ khi người dùng yêu cầu bỏ qua.

---

# 7. Roadmap chi tiết

# PHASE 0 - Repository bootstrap + Architecture skeleton

## Mục tiêu

Tạo solution sạch, build/test/run được ngay, chưa phụ thuộc Zalo/Viber thực tế.

## Phạm vi

- Tạo solution/projects theo cấu trúc đề xuất.
- Domain primitives, enums, result types.
- `IChatConnector`.
- Fake connector.
- Configuration bằng `appsettings.json` + environment variables.
- Serilog console/file.
- SQLite EF Core + migration đầu tiên.
- Health endpoint `/health`.
- PowerShell scripts `run-local.ps1`, `test-all.ps1`, `reset-local.ps1`.

## Acceptance criteria

```powershell
./scripts/reset-local.ps1
./scripts/test-all.ps1
./scripts/run-local.ps1
```

sau đó `GET http://localhost:5080/health` trả `Healthy`.

## Local self-test

- Clean clone simulation.
- Restore/build/test.
- Create SQLite database.
- Start AdminApi.
- Curl health endpoint.

## Prompt cho AI Agent - Phase 0

```text
Bạn là Senior .NET Architect/C# Engineer. Hãy triển khai PHASE 0 cho dự án ViberZaloBridge theo tài liệu kiến trúc hiện tại.

Mục tiêu: bootstrap repository có thể build, test và chạy local ngay, chưa tích hợp Zalo/Viber thật.

Yêu cầu bắt buộc:
1. Dùng .NET 10, C# và solution/module boundaries rõ ràng.
2. Tạo projects: Domain, Application, Infrastructure, Agent, AdminApi, Connectors.Abstractions, Connectors.Fake và các test project cần thiết.
3. Tạo IChatConnector với GetConversationsAsync, SendTextAsync, WatchMessagesAsync, GetHealthAsync.
4. SQLite + EF Core, migration đầu tiên cho Customer, Conversation, BridgeMapping, BridgeMessage.
5. Serilog console + rolling file log.
6. AdminApi có GET /health.
7. Tạo scripts PowerShell: reset-local.ps1, test-all.ps1, run-local.ps1, smoke-test.ps1.
8. Tạo docs/LOCAL_RUN.md, docs/TESTING.md, docs/TROUBLESHOOTING.md.
9. Không dùng secret thật.
10. Chạy dotnet restore/build/test và smoke test trong môi trường của bạn nếu có thể.

Definition of Done:
- dotnet build pass.
- dotnet test pass.
- run-local chạy được.
- smoke-test xác nhận /health = Healthy.
- Báo cáo cuối phase phải liệt kê file đã tạo, command đã chạy, test pass/fail và limitation thực tế.

Nếu môi trường không cho chạy một test nào đó, tuyệt đối không nói test pass; hãy ghi rõ lý do và cung cấp command để tôi chạy local.
```

---

# PHASE 1 - Message Core + Fake end-to-end bridge

## Mục tiêu

Hoàn thành toàn bộ logic bridge bằng Fake Connector trước khi đụng UI Automation.

## Phạm vi

- Message router.
- Mapping resolver.
- Normalization.
- Prefix source/sender/timestamp.
- In-process queue bằng `System.Threading.Channels`.
- Dedup cache.
- Retry policy.
- Persist BridgeMessage.
- Fake Zalo + Fake Viber connector.
- Scenario test Zalo -> Viber và Viber -> Zalo.

## Acceptance criteria

Một command/script tạo hai fake conversations, mapping chúng, inject message:

```text
Zalo / Minh / Hello
```

và Fake Viber nhận đúng:

```text
[ZALO] Minh
Hello
```

Sau đó test chiều ngược và chứng minh message của bridge không loop.

## Prompt cho AI Agent - Phase 1

```text
Triển khai PHASE 1 - Message Core + Fake End-to-End Bridge.

Không tích hợp Zalo/Viber Desktop thật ở phase này. Mục tiêu là chứng minh core relay hoàn toàn bằng automated tests.

Hãy triển khai:
- MessageRouter.
- BridgeMappingResolver.
- MessageFormatter.
- System.Threading.Channels queue.
- Deduplication service.
- Retry service với exponential backoff có giới hạn.
- Persist BridgeMessage status: Pending, Sending, Sent, Failed, IgnoredDuplicate.
- FakeChatConnector có khả năng inject inbound message và capture outbound message.
- Seed/demo data cho một customer, một Zalo conversation, một Viber conversation và mapping hai chiều.

Viết automated tests tối thiểu:
1. Zalo -> Viber relay thành công.
2. Viber -> Zalo relay thành công.
3. Disabled direction không relay.
4. Disabled mapping không relay.
5. Duplicate inbound không gửi lại.
6. Message do bridge account gửi không loop.
7. Send fail tạm thời -> retry -> success.
8. Send fail quá số lần -> Failed.
9. Tenant isolation.

Tạo scripts/demo-fake-bridge.ps1 để tôi chạy local và thấy output thực tế.

Sau khi code:
- dotnet build
- dotnet test
- chạy demo script
- cập nhật LOCAL_RUN.md và TESTING.md.

Báo cáo command và kết quả thật. Không chuyển phase nếu test core chưa pass.
```

---

# PHASE 2 - Tenant Portal + Claim Session UI

## Mục tiêu

Có giao diện local để quản lý tenant và onboarding bridge mà **không expose global conversation list**.

## Phạm vi

- Admin CRUD Tenant.
- Customer/Tenant context giả lập local cho MVP.
- `Create Bridge SetupSession`.
- Sinh one-time claim code TTL 10 phút.
- Trang trạng thái realtime: Zalo `Waiting/Claimed`, Viber `Waiting/Claimed`.
- Activate/Cancel/Regenerate setup session.
- Customer chỉ xem claimed conversations và mappings của chính tenant.
- Fake Connector hỗ trợ inject `/bridge <code>` để self-test không cần app thật.

## UI tối thiểu

```text
Customer ABC
  [Create Bridge]

Setup BR-001
  Claim code: BR-Q7K4-M2PX
  Expires: 09:42

  Zalo   [Waiting...]
  Viber  [Waiting...]

  Send in both groups:
  /bridge BR-Q7K4-M2PX

  [Activate] disabled until both claimed
```

Không có dropdown chứa toàn bộ Zalo/Viber conversations.

## Acceptance criteria

- Customer A không thể list group/customer B.
- Không tồn tại customer-facing `GET /all-groups`.
- Claim token one-time, expire đúng TTL, không reuse được.
- Database không lưu raw claim token.
- Fake E2E có thể claim Zalo + Viber rồi activate mapping.
- Refresh browser không làm mất setup status.

## Prompt cho AI Agent - Phase 2

```text
Triển khai PHASE 2 - Tenant Portal + Claim Session UI.

Thay hoàn toàn flow browse/select group bằng one-time group claim.

Yêu cầu:
- CRUD Tenant cơ bản.
- Tạo BridgeSetupSession cho tenant hiện tại.
- Sinh claim code entropy đủ tốt, TTL mặc định 10 phút; chỉ lưu CodeHash.
- Fake Connector hỗ trợ inject message `/bridge <code>` từ fake Zalo/Viber conversation.
- Khi claim hợp lệ, bind conversation vào TenantId + SetupSessionId.
- UI hiển thị Waiting/Claimed cho từng platform và chỉ enable Activate khi đủ hai đầu.
- Customer API chỉ trả conversations/mappings đã claim thuộc tenant hiện tại.
- Không implement endpoint global group list cho customer.
- Có cancel/regenerate code và expire handling.

Security tests bắt buộc:
- token sai/expired/reused bị reject.
- tenant A không claim setup session của tenant B.
- tenant A không đọc conversation/mapping của B.
- raw token không xuất hiện trong DB/log.

Local run:
- seed Tenant A/B.
- script hoặc API helper inject fake claim từ cả hai platform.
- LOCAL_RUN.md mô tả end-to-end: Create Session -> inject Zalo claim -> inject Viber claim -> Activate -> send fake relay.

Kết thúc bằng dotnet build, dotnet test và smoke-test thực tế. Không ghi PASS nếu command chưa chạy.
```

# PHASE 3 - Multi-tenant Claim Security + Conversation Registry

## Mục tiêu

Xây lớp bảo vệ bắt buộc trước khi kết nối Zalo/Viber thật: Agent có thể nhìn thấy nhiều group bằng shared account nhưng chỉ process dữ liệu của conversation đã claim.

## Luồng xử lý bắt buộc

```text
Incoming UI event
    |
    v
Resolve Conversation Identity
    |
    +-- Registered/Claimed? -- YES --> Normal Message Pipeline
    |
    NO
    |
    v
Claim Detector only
    |
    +-- valid `/bridge <token>` --> Claim Service -> bind Tenant
    |
    +-- anything else -----------> DISCARD
```

Không được `Read -> Persist -> Check Tenant`. Phải `Identify -> Registry Check -> Process/Discard`.

## Phạm vi

- `IConversationRegistry` cache/service.
- `IClaimDetector` và `IClaimService`.
- Tenant-scoped repositories.
- Authorization guard cho API.
- Audit event không chứa message body của unclaimed group.
- Claim race handling: cùng token bị gửi ở hai Zalo group hoặc hai Viber group thì first valid claim wins; các lần sau reject và audit warning.
- Disconnect/replace group flow bằng claim token mới, không browse group list.
- Tests về cross-tenant access và privacy.

## Acceptance criteria

- Unclaimed normal message không tạo `BridgeMessage`, không ghi message text vào log/database.
- Chỉ claim command hợp lệ mới được chuyển sang Claim Service.
- Conversation đã claim không thể tự chuyển TenantId bằng message mới.
- Replace/disconnect có explicit workflow.
- Repository/API tests chứng minh tenant A không truy cập dữ liệu tenant B.

## Prompt cho AI Agent - Phase 3

```text
Triển khai PHASE 3 - Multi-tenant Claim Security + Conversation Registry.

Đây là security gate; không bắt đầu connector Zalo/Viber thật nếu phase này chưa pass.

Implement:
- IConversationRegistry với lookup theo platform + stable external id/fingerprint.
- IClaimDetector chỉ nhận command chính xác `/bridge <token>`; không log raw token.
- IClaimService validate hash, TTL, tenant, platform, status, first-claim-wins.
- Pipeline cho unclaimed conversation: chỉ claim detection, mọi nội dung khác discard trước persistence/logging.
- Tenant-scoped repository/service methods; reject cross-tenant IDs ngay cả khi caller đoán được GUID.
- Disconnect và ReplaceGroup tạo claim session mới.
- Structured audit event: tenant, platform, conversation technical key, outcome; không chứa message body unclaimed.

Tests bắt buộc:
1. 100 normal messages từ unclaimed group -> 0 BridgeMessage records.
2. Valid claim -> exactly one Conversation bound đúng tenant/platform.
3. Reuse token -> rejected.
4. Same token race -> only first claim wins.
5. Tenant A guessed ConversationId của B -> forbidden/not found.
6. Disconnect -> message không relay nữa.
7. Replace -> old conversation disabled, new claimed conversation hoạt động.

Chạy build/test và cập nhật SECURITY_CLAIM_FLOW.md + LOCAL_RUN.md.
```

# PHASE 4 - Desktop Automation Foundation + Diagnostic Inspector

> **Security prerequisite:** Phase này chỉ cung cấp cơ chế quan sát UI. Mọi event conversation phải đi qua `ConversationRegistry` của Phase 3; inspector có thể hiển thị kỹ thuật cho system admin local nhưng customer portal tuyệt đối không được expose global group list/message content.

## Mục tiêu

Trước khi viết Zalo/Viber connector, xây lớp UI Automation có thể inspect và debug Windows desktop application.

## Phạm vi

- FlaUI abstraction.
- Process finder/start/attach.
- Window finder.
- Retry/wait utilities.
- UI tree snapshot/diagnostic dump.
- Screenshot on failure (chỉ để local diagnostic).
- Connector state machine: NotRunning, Starting, LoggedOut, Ready, Degraded, Failed.
- Không hardcode logic Zalo/Viber vào common layer.

## Acceptance criteria

Có diagnostic command:

```powershell
./scripts/inspect-app.ps1 -ProcessName notepad
```

hoặc một app Windows đơn giản và dump được UI tree để chứng minh framework hoạt động.

## Prompt cho AI Agent - Phase 4

```text
Triển khai PHASE 4 - Desktop Automation Foundation.

Mục tiêu: tạo automation framework reusable bằng FlaUI/Windows UI Automation, chưa viết selector Zalo/Viber cụ thể.

Yêu cầu:
- Process attach/start abstraction.
- Main window discovery.
- WaitUntil/Retry helpers có timeout rõ ràng.
- UI element query abstraction.
- Diagnostic UI tree dump ra text/json.
- Screenshot khi automation error nếu môi trường cho phép.
- Connector lifecycle/health state machine.
- Không OCR trừ khi UI Automation không expose text; OCR không được dùng làm mặc định.
- Tất cả timeout và polling interval cấu hình được.

Test:
- Unit test các helper không cần GUI.
- Integration/smoke test với Notepad hoặc app test fixture có UI ổn định.
- Agent phải tự chạy smoke test nếu đang ở Windows desktop interactive session. Nếu environment không có Windows GUI, ghi rõ NOT TESTED ON REAL UI và cung cấp scripts/inspect-app.ps1 + checklist để tôi test.

Cập nhật TROUBLESHOOTING.md với cách xử lý process không tìm thấy, window không ready, selector fail và session bị lock.
```

---

# PHASE 5 - Zalo Desktop Connector - text only

## Mục tiêu

Bridge account Zalo có thể:

- liệt kê conversation/group mà account nhìn thấy;
- mở conversation được chọn;
- phát hiện message text mới với sender name;
- gửi text message;
- report health/login-required.

## Nguyên tắc

- Chỉ dùng chức năng UI mà người dùng bridge account có quyền thấy và thao tác.
- Không bypass login/security.
- Selector phải tập trung trong một adapter/selectors module để dễ sửa khi UI đổi.
- Có diagnostic dump khi selector fail.

## Manual real-app test bắt buộc

1. Login `BridgeZalo` thủ công.
2. Add account vào group test `TEST-ZALO-BRIDGE`.
3. Run connector diagnostic.
4. Verify group xuất hiện.
5. Từ account khác gửi `ZALO-IN-001`.
6. Verify agent nhận đúng sender/text.
7. Agent gửi `ZALO-OUT-001`.
8. Verify group nhận đúng message.
9. Restart Zalo Desktop và verify connector recover.
10. Logout và verify health = LoggedOut/NeedsAttention, không tự bypass login.

## Prompt cho AI Agent - Phase 5

```text
Triển khai PHASE 5 - ZaloDesktopConnector, TEXT ONLY.

Bắt buộc giữ IChatConnector contract; core không được phụ thuộc FlaUI hoặc Zalo-specific classes.

Yêu cầu connector:
- Attach/start Zalo Desktop process.
- Detect ready/logged-out/degraded state.
- GetConversationsAsync trả conversation list mà BridgeZalo nhìn thấy; ưu tiên stable UI identifiers nếu có, không chỉ group name.
- WatchMessagesAsync phát hiện message text mới và sender name.
- SendTextAsync gửi text tới conversation được chọn.
- Không relay outbound message của chính BridgeZalo thành inbound message mới.
- Selector/config nằm riêng, dễ cập nhật.
- Diagnostic command dump UI tree liên quan khi selector fail.
- Không tự động nhập OTP/CAPTCHA/password.

Testing:
1. Mọi test core/fake cũ phải vẫn pass.
2. Tạo mock/fixture test cho Zalo selector/parsing logic nếu có thể.
3. Tạo scripts/test-zalo-connector.ps1.
4. Nếu agent đang chạy trên máy Windows có Zalo Desktop và account đã login, agent được phép chạy test thật nhưng không được thay đổi security/login settings.
5. Nếu không có app/session thật, ghi rõ REAL ZALO TEST NOT EXECUTED và cung cấp checklist manual 10 bước trong docs/TESTING.md.

Khi hoàn thành, cập nhật LOCAL_RUN.md: prerequisites, cách login bridge account thủ công, cách discover groups, cách test inbound/outbound, log location, recovery steps.
```

---

# PHASE 6 - Viber Desktop Connector - text only

## Mục tiêu

Tương tự Zalo connector nhưng cho Viber normal group bằng bridge account riêng.

## Manual real-app test bắt buộc

1. Login `BridgeViber` thủ công.
2. Add vào `TEST-VIBER-BRIDGE`.
3. Discover group.
4. Account khác gửi `VIBER-IN-001`.
5. Verify sender/text.
6. Send `VIBER-OUT-001`.
7. Verify received.
8. Restart Viber -> recover.
9. Disconnect/login-required -> health state đúng.

## Prompt cho AI Agent - Phase 6

```text
Triển khai PHASE 6 - ViberDesktopConnector, TEXT ONLY.

Yêu cầu tương tự ZaloDesktopConnector nhưng tuyệt đối không giả định Viber Bot API có quyền đọc normal group; phase này là Desktop UI connector.

Implement:
- Process/window lifecycle.
- Conversation/group discovery.
- Stable conversation identification tốt nhất có thể.
- Watch new text message + sender.
- Send text.
- Ignore own bridge messages.
- Health/login state.
- Centralized selectors + diagnostics.

Tạo scripts/test-viber-connector.ps1 và manual checklist.
Agent chỉ báo REAL TEST PASS nếu thực sự có Windows interactive session + Viber Desktop + account đã login và đã chạy test. Nếu không, báo NOT EXECUTED.

Tất cả fake/core/integration test cũ phải tiếp tục pass.
```

---

# PHASE 7 - Real Zalo <-> Viber E2E Bridge on one PC

## Mục tiêu

Ghép hai real connector qua core và chạy đúng use case thật.

## Scenario chuẩn

```text
TEST-ZALO-BRIDGE <-> TEST-VIBER-BRIDGE
```

### Test Zalo -> Viber

Zalo user gửi:

```text
E2E-ZV-001
```

Viber phải nhận format:

```text
[ZALO] <Sender>
E2E-ZV-001
```

### Test Viber -> Zalo

Viber user gửi:

```text
E2E-VZ-001
```

Zalo phải nhận tương ứng.

## Các test bắt buộc

- 100 messages sequential mỗi chiều.
- Burst 20 messages.
- Duplicate simulation.
- Disable direction.
- Disable mapping.
- Restart one desktop app.
- Restart bridge agent.
- Network interruption ngắn.
- Confirm không infinite loop.

## Prompt cho AI Agent - Phase 7

```text
Triển khai PHASE 7 - Real End-to-End Zalo <-> Viber bridge trên một Windows PC.

Không thêm feature media. Chỉ tập trung độ tin cậy text relay.

Yêu cầu:
- Wiring ZaloDesktopConnector + ViberDesktopConnector vào MessageRouter.
- Admin UI chọn group thực và tạo mapping.
- Persist conversation identity/mapping.
- Retry + dedup hoạt động với real connector.
- Không loop.
- Graceful shutdown.
- Restart agent không làm mất mapping.
- Diagnostics dashboard: health 2 connector, queue depth, messages sent/failed, last activity.

Tạo scripts/e2e-local.ps1 để chạy preflight, start system và hướng dẫn test.

Agent test policy:
- Nếu đủ Zalo/Viber Desktop sessions thật: thực hiện E2E test và lưu test report docs/test-reports/phase-6.md.
- Nếu không đủ session/app thật: chạy toàn bộ automated fake/integration tests, sau đó tạo exact manual steps và expected result; không đánh dấu phase production-ready cho đến khi manual E2E pass.

Acceptance target ban đầu:
- 100 sequential messages mỗi chiều không loop.
- Không duplicate do chính bridge tạo.
- Delay được đo và log.
- Failure phải visible, không silent drop.
```

---

# PHASE 8 - 24/7 Reliability / Beta hardening

## Mục tiêu

Cho phép PC bridge chạy liên tục nhiều ngày, phục vụ 1-10 khách beta.

## Phạm vi

- Supervisor/watchdog.
- Auto-start Bridge Agent khi Windows boot/login phù hợp.
- Restart process/connector khi crash ở mức an toàn.
- Health check định kỳ.
- Disk log retention.
- SQLite backup.
- Message retention configurable.
- Alert `NeedsAttention` khi login hết hạn/thao tác manual cần thiết.
- Metrics local.
- Customer/tenant isolation.
- Backup/restore config.

## Không được làm

- Không tự bypass OTP/CAPTCHA/login verification.
- Không spam restart liên tục; circuit breaker.

## Soak test

Tối thiểu 7 ngày với group test trước khi gọi beta ổn định.

Theo dõi:

- tổng inbound;
- sent success;
- failed;
- duplicate blocked;
- average relay latency;
- p95 latency;
- connector restarts;
- manual interventions.

## Prompt cho AI Agent - Phase 8

```text
Triển khai PHASE 8 - Reliability/24x7 Beta Hardening.

Mục tiêu: chạy trên PC cá nhân 24/7 cho tối đa khoảng 10 customer beta, text only.

Implement:
- BridgeSupervisor.
- Connector health polling.
- Circuit breaker/restart policy có backoff.
- NeedsAttention state khi cần login thủ công.
- Persistent queue/recovery strategy phù hợp SQLite; đảm bảo restart agent không silent-drop các message Pending/Retryable.
- Log rotation + retention.
- SQLite backup script.
- Admin diagnostics dashboard.
- Export diagnostics zip không chứa secret.
- Configurable message/log retention.
- Basic alert abstraction; có thể implement webhook/Telegram adapter optional nhưng core không phụ thuộc Telegram.

Testing:
- Simulate connector failure.
- Simulate process exit.
- Simulate transient send error.
- Restart agent với Pending message.
- Database locked/error handling.
- Disk/log rotation.
- Tenant isolation regression.

Tạo docs/SOAK_TEST.md với kế hoạch 7 ngày và template ghi kết quả mỗi ngày.
Tạo scripts/start-bridge.ps1, stop-bridge.ps1, backup.ps1, diagnostics.ps1.

Chỉ ghi “Beta Ready” khi automated tests pass và soak-test thực tế được người dùng/agent xác nhận. Nếu chưa soak 7 ngày, trạng thái phải là “Ready for Soak Test”.
```

---

# PHASE 9 - Beta onboarding 1 -> 10 customers bằng Group Claim

## Mục tiêu

Dùng cùng bridge accounts và một PC để onboarding có kiểm soát tối đa khoảng 10 khách mà không để customer thấy group của nhau.

## Quy trình onboarding

1. Tạo Tenant/Customer trong Admin Portal.
2. Customer bấm `Create Bridge`, nhận one-time code.
3. Customer tạo/chọn Zalo/Viber group của họ và add `BridgeZalo`/`BridgeViber`.
4. Customer gửi `/bridge <code>` trong Zalo group.
5. Customer gửi cùng code trong Viber group.
6. Portal realtime hiển thị hai group đã claim (chỉ cho tenant hiện tại).
7. Customer/Admin xác nhận tên group và bấm Activate.
8. Gửi test keyword từ Zalo.
9. Gửi test keyword từ Viber.
10. Enable production beta và lưu sign-off.

## Guardrails

- Không có customer-facing global conversation discovery.
- Unclaimed conversation content không persist/log.
- Tất cả mapping/conversation/message phải có `TenantId`.
- Có kill switch per mapping/customer.
- Có rate limit, max queue length và alert.
- Dedicated system-admin diagnostics phải tách quyền khỏi customer portal.

## Prompt cho AI Agent - Phase 9

```text
Triển khai PHASE 9 - Controlled Beta Onboarding cho 1-10 tenants bằng Group Claim.

Không quay lại flow refresh/discover all conversations cho customer.

Implement:
- Onboarding wizard Create SetupSession -> show code -> wait Zalo/Viber claim -> confirm -> activate.
- Realtime status bằng SignalR hoặc polling đơn giản.
- Per-customer/per-mapping enable/disable và kill switch.
- Simple per-mapping rate limit + queue guard.
- Audit log cho admin actions và claim outcomes.
- Export diagnostics theo tenant, redact message content configurable.
- Replace/Disconnect group bằng claim flow mới.
- Onboarding checklist page/document.

Security regression tests:
- Tenant A không list/view mapping, conversation, messages của B.
- API rejects cross-tenant IDs.
- No raw claim token in logs/database.
- Unclaimed group normal messages do not persist.
- Diagnostics export scoped đúng tenant.

Tạo docs/BETA_ONBOARDING.md và template docs/customer-checklists/<customer-code>.md.
Chạy automated tests và cập nhật local run instructions.
```

# PHASE 10 - Đánh giá Go/No-Go trước khi trả phí/API chính thức

Phase này chủ yếu là phân tích dữ liệu thật, chưa nhất thiết code nhiều.

## Ngưỡng đề xuất

Sau 3-10 khách beta, thu thập:

- Số messages/ngày.
- Relay success rate.
- Duplicate rate.
- Median/p95 latency.
- Số lần Zalo UI update làm connector lỗi.
- Số lần Viber UI update làm connector lỗi.
- Số manual interventions/khách/tháng.
- Thời gian support.
- Khách có sẵn sàng trả tiền không.

## Quyết định

### Nếu Desktop Connector ổn và nhu cầu nhỏ

Tiếp tục beta có kiểm soát, không scale quá nhanh.

### Nếu Zalo connector gây support cao

Migrate Zalo sang Official Account/OpenAPI/GMF.

### Nếu Viber connector gây support cao

Làm việc với Viber commercial/official partner để xác định API phù hợp; giữ `IChatConnector` để thay connector mà không đổi core.

### Nếu cả hai desktop connector không ổn

Không tiếp tục scale commercial theo kiến trúc automation; chuyển sang official integration hoặc thay UX.

## Prompt cho AI Agent - Phase 10

```text
Thực hiện PHASE 10 - Go/No-Go Assessment.

Đọc dữ liệu metrics/log/test reports hiện có trong repository và database local. Không tự bịa dữ liệu chưa thu thập.

Tạo docs/GO_NO_GO.md gồm:
- số customer active;
- message volume;
- success/failure/duplicate rate;
- median/p95 latency nếu đủ dữ liệu;
- số connector restart;
- số NeedsAttention/manual intervention;
- top 10 failure reasons;
- support burden;
- rủi ro ToS/API/desktop UI;
- đề xuất: Continue Desktop Beta / Migrate Zalo Official / Contact Viber Partner / Stop & Redesign.

Nếu thiếu data, ghi “insufficient evidence” và liệt kê chính xác dữ liệu cần thu thêm. Không đưa kết luận production readiness chỉ dựa trên unit tests.
```

---

# PHASE 11 - Migration path sang Official API (sau khi chứng minh thị trường)

## 10.1 Zalo

Tạo `ZaloOfficialConnector` implement cùng `IChatConnector`. Core/Mapping/MessageRouter không đổi.

Tài liệu Zalo Developers hiện có nhóm giải pháp OA với OpenAPI, Webhook và mục `Nhóm chat - GMF`, phù hợp để nghiên cứu migration chính thức.

## 10.2 Viber

Public REST Bot API hiện mô tả bot gửi message tới Viber user đã subscribe với `receiver` là user id. Không giả định API public này tự động giải quyết normal Viber group. Khi thương mại hóa cần xác minh trực tiếp với Viber/official partner về Community/Group/commercial integration phù hợp.

## Prompt cho AI Agent - Phase 11

```text
Thiết kế PHASE 11 - Official API Migration mà không phá core.

Không xóa Desktop Connector. Tạo connector mới song song:
- ZaloOfficialConnector.
- ViberOfficialConnector placeholder/contract cho đến khi có commercial API specification chính thức.

Yêu cầu:
- Connector selection per customer/mapping qua configuration.
- Core MessageRouter không biết connector là Desktop hay Official.
- Migration plan không làm mất conversation mapping/history.
- Secrets chỉ qua secure configuration/environment/secret store, không commit.
- Contract tests dùng Fake HTTP server cho official connector.
- Feature flags để rollback về Desktop Connector khi cần.

Chỉ implement endpoint cụ thể khi có tài liệu API chính thức/credential hợp lệ. Không reverse-engineer hoặc invent undocumented endpoint.
```

---

# 8. Master Prompt dùng cho toàn dự án

Có thể đặt file này thành `AGENTS.md` hoặc đưa vào system prompt của Coding Agent:

```text
Bạn đang phát triển dự án ViberZaloBridge bằng C#/.NET theo kiến trúc connector-based.

MỤC TIÊU SẢN PHẨM
- Bridge hai chiều giữa Zalo group và Viber group.
- MVP free chạy trên một Windows PC 24/7.
- BridgeZalo và BridgeViber là các tài khoản trung gian do chủ hệ thống quản lý.
- Khách không cung cấp password/OTP/session; họ chỉ add bridge account vào group.
- Giai đoạn đầu text only.
- Scale thử nghiệm 1-10 customers trước khi đầu tư official API.

NGUYÊN TẮC KIẾN TRÚC
1. Core không phụ thuộc Zalo/Viber/FlaUI.
2. Mọi platform implement IChatConnector.
3. Luôn hỗ trợ FakeConnector để automated test core.
4. Dữ liệu luôn có CustomerId/TenantId.
5. At-least-once + dedup; không được để infinite loop.
6. Không dùng group display name làm unique identity nếu có thể tránh.
7. SQLite và System.Threading.Channels đủ cho MVP; không tự ý thêm RabbitMQ/Redis/Kafka/SQL Server nếu chưa có nhu cầu đo được.
8. Structured logging bằng Serilog.
9. Không commit secret.
10. Không bypass OTP/CAPTCHA/security control.

QUY TẮC LÀM VIỆC THEO PHASE
- Chỉ làm phạm vi phase hiện tại.
- Đọc code hiện có trước khi sửa.
- Giữ backward compatibility với tests phase trước.
- Sau khi code bắt buộc chạy restore/build/test.
- Nếu có script smoke/self-test thì chạy luôn.
- Cập nhật docs/LOCAL_RUN.md sau mỗi phase.
- Cập nhật docs/TESTING.md sau mỗi phase.
- Nếu test real Zalo/Viber cần interactive Windows session mà bạn không có, nói rõ NOT EXECUTED; tạo exact manual checklist, không giả vờ pass.
- Nếu tôi yêu cầu “agent test luôn”, hãy tự chạy tất cả test có thể chạy an toàn trong môi trường hiện tại và đưa bằng chứng command/result.

REPORT CUỐI MỖI PHASE
1. Summary.
2. Files changed.
3. Architecture decisions.
4. Commands executed.
5. Automated test results.
6. Manual tests required.
7. Known limitations.
8. Exact local run instructions.
9. Phase status: DONE / READY FOR MANUAL TEST / BLOCKED.

Không đánh dấu DONE nếu build hoặc mandatory automated test fail.
```

---

# 9. Chuẩn Local Run bắt buộc sau mọi phase

`docs/LOCAL_RUN.md` phải luôn chứa tối thiểu:

```text
Prerequisites
- Windows 10/11
- .NET 10 SDK
- Git
- Zalo Desktop (từ Phase 5)
- Viber Desktop (từ Phase 6)

First run
1. git clone ...
2. cd ViberZaloBridge
3. ./scripts/reset-local.ps1
4. ./scripts/test-all.ps1
5. ./scripts/run-local.ps1

URLs
- Admin UI: http://localhost:5080
- Health: http://localhost:5080/health

Data
- SQLite: ./data/bridge.db
- Logs: ./logs/

Stop
- Ctrl+C hoặc ./scripts/stop-bridge.ps1 nếu phase có script.

Reset
- ./scripts/reset-local.ps1
```

Các script phải resolve path tương đối theo repository root, không yêu cầu người dùng sửa absolute path thủ công.

---

# 10. Test pyramid

```text
                   Real E2E
             Zalo <-> Viber
                  /     \
           Connector smoke tests
               /             \
          Integration tests
                 /       \
              Unit tests
```

## Unit tests

Luôn chạy, không phụ thuộc desktop app.

## Integration tests

Dùng SQLite test database + Fake Connector.

## Connector smoke tests

Cần Windows UI session.

## Real E2E

Cần hai test groups và account khác gửi message.

Không được để real E2E là loại test duy nhất.

---

# 11. Logging và diagnostics

Structured properties tối thiểu:

```text
Timestamp
Level
CustomerId
MappingId
Platform
ConversationId
MessageId
Operation
DurationMs
Result
ErrorCode
Exception
```

Không log:

- password;
- OTP;
- auth token;
- session cookie;
- toàn bộ dữ liệu private không cần thiết.

MVP có thể log text message để debug nếu người test đồng ý, nhưng phải có option tắt/redact trước khi thương mại hóa.

---

# 12. Security/Privacy checklist cho beta

- Shared `BridgeZalo`/`BridgeViber` có thể tham gia nhiều group, nhưng **customer không bao giờ được browse global group list**.
- Customer-facing endpoint luôn tenant scoped; endpoint global diagnostics chỉ dành system admin local.
- Conversation chưa claim: chỉ inspect tối thiểu để detect `/bridge <token>`; không persist/log message body khác.
- Claim token one-time, TTL ngắn, entropy đủ tốt; DB lưu hash, log phải redact token.
- Claim bind bất biến theo tenant cho tới khi explicit disconnect/replace.
- Cross-tenant ID guessing phải trả `404/403` theo policy thống nhất.
- Bridge accounts chỉ tham gia những group thực sự cần relay; định kỳ review group membership.
- PC bridge bật Windows login/password và BitLocker/disk encryption nếu có dữ liệu thật.
- Không expose SQLite/Admin UI ra Internet trong MVP nếu chưa có authentication/TLS đúng chuẩn.
- Admin UI mặc định bind localhost.
- Nếu cần remote admin, dùng VPN/Tailscale hoặc triển khai authentication/TLS trước.
- Tenant filtering ở service/repository layer, không chỉ UI.
- Backup mã hóa nếu chứa nội dung chat thật.
- Có retention policy/xóa message khi không còn cần.
- Không lưu password, OTP, QR session secret của account khách; customer không cần đăng nhập account vào bridge.
- Có audit log cho claim, activate, disconnect, replace, kill-switch; không log nội dung unclaimed.

# 13. Reliability checklist trước beta

- [ ] Windows sleep/hibernate tắt cho PC bridge.
- [ ] Internet ổn định.
- [ ] Zalo/Viber không bị Windows power saver suspend.
- [ ] App update behavior đã test.
- [ ] Windows Update/reboot policy có kiểm soát.
- [ ] Bridge Agent auto-start/recovery.
- [ ] SQLite backup.
- [ ] Log rotation.
- [ ] Disk free monitoring.
- [ ] Connector `NeedsAttention` rõ ràng.
- [ ] Có cách disable toàn bộ bridge nhanh.
- [ ] 7-day soak test hoàn tất trước beta rộng.

---

# 14. KPI Go/No-Go cho khoảng 10 khách

Mục tiêu tham khảo:

- Relay success > 99% trong điều kiện desktop apps hoạt động bình thường.
- Không infinite loop.
- Duplicate do bridge < 0.1%.
- Median latency < 3 giây nếu UI/client cho phép.
- Không silent drop: failure phải có log/status.
- Manual intervention đủ thấp để có thể support thương mại.

Quan trọng hơn con số tuyệt đối là **support burden**. Nếu mỗi tuần connector hỏng do UI update và cần sửa selector, cần migrate sang official API sớm hơn dù message success khi chạy bình thường cao.

---

# 14.1 Quy tắc scale shared bridge account

Trong beta 1-10 khách có thể dùng chung một cặp account:

```text
Bridge Node 01
- BridgeZalo
- BridgeViber
- Tenant 01..10
```

Khi vượt capacity/support threshold, chuyển sang account pool:

```text
Node 01 -> Tenants 01-10
Node 02 -> Tenants 11-20
Node 03 -> ...
```

Schema nên chuẩn bị `BridgeNode` và `TenantNodeAssignment` từ khi cần scale, nhưng chưa phải implement ở MVP đầu. Plan Enterprise có thể dùng dedicated bridge account per tenant để tăng isolation.

# 15. Nguồn chính thức cần theo dõi khi migrate

- Zalo Developers: https://developers.zalo.me/
- Zalo Developers docs - hiện có OA, Webhook và “Nhóm chat - GMF”: https://developers.zalo.me/docs/
- Viber REST Bot API: https://developers.viber.com/docs/api/rest-bot-api/
- Viber Help Center về Group/Community/Channel và bot capability.

Các API/pricing/terms có thể thay đổi; trước Phase 11 phải xác minh lại tài liệu chính thức tại thời điểm triển khai.

---

# 16. Thứ tự thực thi khuyến nghị

```text
PHASE 0  Repository bootstrap
   ↓
PHASE 1  Core + Fake E2E
   ↓
PHASE 2  Tenant Portal + Claim Session UI
   ↓
PHASE 3  Multi-tenant Claim Security + Conversation Registry
   ↓
PHASE 4  Desktop Automation Foundation
   ↓
PHASE 5  Zalo Desktop Connector
   ↓
PHASE 6  Viber Desktop Connector
   ↓
PHASE 7  Real Zalo <-> Viber E2E
   ↓
PHASE 8  24/7 Reliability / Soak
   ↓
PHASE 9  Beta 1-10 customers bằng Group Claim
   ↓
PHASE 10 Go/No-Go
   ↓
PHASE 11 Official API Migration
```

**Gate bắt buộc:** không bắt đầu Phase 5/6 nếu Phase 3 chưa chứng minh được `unclaimed message -> discard before persistence` và cross-tenant isolation tests chưa pass.

# 17. Kết luận kiến trúc

MVP free phù hợp nhất là một PC Windows 24/7 chạy `BridgeZalo`, `BridgeViber`, Bridge Agent, SQLite và local Admin UI. Một cặp bridge account có thể tham gia nhiều group, còn khách chỉ cần thêm chúng vào group cần đồng bộ và admin tạo mapping. Core phải được xây như một message-routing platform độc lập với platform connector.

Điểm quyết định thành công không phải CPU/RAM mà là độ ổn định của Desktop Connector. Vì vậy roadmap cố tình dành Phase 0-2 cho logic hoàn toàn tự động test được, Phase 4 cho automation framework, sau đó mới tích hợp Zalo/Viber thật. Khi đạt khoảng 10 khách và có dữ liệu support/reliability thật, mới quyết định mua/migrate official API.
