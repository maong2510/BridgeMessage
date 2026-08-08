# Architecture Reference — ViberZaloBridge

Nguồn: `docs/ROADMAP.md` v2.0 (Multi-tenant Claim Architecture). File này là bản chắt lọc để code; khi mâu thuẫn, ROADMAP.md thắng.

## Mục lục

- [1. Sơ đồ runtime](#1-sơ-đồ-runtime)
- [2. Solution structure](#2-solution-structure)
- [3. Domain model](#3-domain-model)
- [4. Connector abstraction](#4-connector-abstraction)
- [5. Message pipeline](#5-message-pipeline)
- [6. Message format](#6-message-format)
- [7. Deduplication & chống loop](#7-deduplication--chống-loop)
- [8. Persistence](#8-persistence)
- [9. Logging](#9-logging)
- [10. Scale path](#10-scale-path)

---

## 1. Sơ đồ runtime

Tất cả chạy trong một PC Windows, phần lớn trong một process (`Bridge.Agent`), Admin/Portal có thể cùng process hoặc process riêng.

```text
+-------------------------------------------------------------+
|                    WINDOWS BRIDGE PC                        |
|                                                             |
|  +-------------+        +------------------------------+    |
|  | Zalo Desktop|<------>| ZaloDesktopConnector         |    |
|  | BridgeZalo  |        +------------------------------+    |
|  +-------------+                     |                      |
|                                      v                      |
|                        +---------------------------+        |
|                        |      Message Router        |       |
|                        | Mapping / Dedup / Retry    |       |
|                        +---------------------------+        |
|                                      ^                      |
|  +-------------+        +------------------------------+    |
|  |Viber Desktop|<------>| ViberDesktopConnector        |    |
|  |BridgeViber  |        +------------------------------+    |
|  +-------------+                                            |
|                                                             |
|  +-------------------------------------------------------+  |
|  | Tenant Portal / Claim Service / SQLite / Serilog       |  |
|  +-------------------------------------------------------+  |
+-------------------------------------------------------------+
```

Zalo Desktop và Viber Desktop là **ứng dụng của người dùng**, không phải thành phần ta viết. Connector chỉ điều khiển UI của chúng qua Windows UI Automation.

## 2. Solution structure

```text
ViberZaloBridge.slnx                      # định dạng slnx của SDK 10, không phải .sln
Directory.Build.props                     # CHỈ chứa NuGet audit policy, xem conventions.md 7.2
global.json                               # pin .NET SDK
.config/dotnet-tools.json                 # dotnet-ef là local tool
src/
  Bridge.Domain/                        # entity, enum, value object, result type. Zero dependency.
  Bridge.Application/                   # MessageRouter, ClaimService, MappingResolver, interfaces
  Bridge.Infrastructure/                # EF Core, SQLite, repository, Serilog wiring
  Bridge.Agent/                         # host chạy 24/7: connectors + router + supervisor
  Bridge.AdminApi/                      # ASP.NET Core Minimal API, /health, tenant portal API
  Bridge.AdminUi/                       # optional (Web hoặc WPF)
  Connectors/
    Bridge.Connectors.Abstractions/     # IChatConnector + DTO. Domain có thể reference.
    Bridge.Connectors.Fake/             # inject inbound / capture outbound. Bắt buộc luôn tồn tại.
    Bridge.Connectors.ZaloDesktop/      # FlaUI ở đây và chỉ ở đây
    Bridge.Connectors.ViberDesktop/     # FlaUI ở đây và chỉ ở đây
tests/
  Bridge.Domain.Tests/
  Bridge.Application.Tests/
  Bridge.Infrastructure.Tests/
  Bridge.Connectors.Fake.Tests/
  Bridge.IntegrationTests/
scripts/                                # PowerShell, path tương đối theo repo root
docs/
```

**Quy tắc reference:** `Domain` <- `Application` <- `Infrastructure` / `AdminApi` / `Agent`. Connector implementations chỉ được reference `Abstractions` + `Domain`. Không có mũi tên nào từ core trỏ vào `ZaloDesktop`/`ViberDesktop` — chúng được nối vào bằng DI ở `Bridge.Agent`.

## 3. Domain model

### Tenant

```text
Tenant
- Id
- Code
- Name
- Status
- CreatedAt
```

Mọi bảng customer-facing bắt buộc có `TenantId`. Enforce ở service/repository layer.

> **Tên entity là `Tenant`.** Prompt Phase 0 trong `docs/ROADMAP.md` viết "migration for Customer" nhưng
> mục 4.1 của chính roadmap đó định nghĩa `Tenant` — dự án theo 4.1. Không tạo entity `Customer`, không
> rename. Trong tài liệu, "customer"/"khách hàng" là **khái niệm nghiệp vụ**; `Tenant`/`TenantId` là
> **tên trong code**.

### Conversation

```text
Conversation
- Id
- TenantId
- Platform                  # Zalo / Viber
- ExternalConversationId    # stable ID nếu connector lấy được
- DisplayName
- Fingerprint               # fallback khi chưa có stable ID
- ClaimStatus               # Unclaimed / Claimed / Disconnected
- ClaimedAt
- ClaimedBySetupSessionId
- IsActive
- LastSeenAt
```

Không dùng `DisplayName` làm identity — hai group có thể trùng tên. Conversation chưa claim **không được xuất hiện trên customer portal**.

### BridgeSetupSession

```text
BridgeSetupSession
- Id
- TenantId
- Code
- Status                    # Waiting / Ready / Activated / Expired / Cancelled
- ExpiresAt
- ZaloConversationId
- ViberConversationId
- CreatedAt
- ActivatedAt
```

`Ready` = đã claim đủ hai đầu, chờ Activate. Chỉ enable nút Activate khi cả Zalo lẫn Viber đã claimed.

### ConversationClaim

```text
ConversationClaim
- Id
- TenantId
- SetupSessionId
- Platform
- CodeHash                  # SHA-256/HMAC. KHÔNG lưu raw token.
- ExpiresAt
- UsedAt
- ConversationId
- Status                    # Pending / Used / Expired / Revoked
```

MVP có thể dùng **cùng một code** cho cả Zalo và Viber trong một SetupSession, nhưng backend vẫn phải chặn: mỗi platform claim tối đa một conversation cho mỗi session.

### BridgeMapping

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

Điều kiện tạo mapping: cả hai conversation `Claimed`, **cùng** `TenantId`, thuộc setup session hợp lệ.

### BridgeMessage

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
- Status                    # Pending / Sending / Sent / Failed / IgnoredDuplicate
- RetryCount
- Error
- CreatedAt
- UpdatedAt
```

**Privacy rule:** `BridgeMessage` chỉ được tạo *sau khi* source conversation đã claimed. Với conversation chưa claim, agent chỉ được kiểm tra pattern claim; mọi nội dung khác discard, không insert, không log body.

## 4. Connector abstraction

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

`GetConversationsAsync` là API **kỹ thuật, dành cho Agent/system admin**. Nó không bao giờ được expose thẳng ra customer-facing endpoint — xem `claim-security.md`.

Connector state machine: `NotRunning -> Starting -> LoggedOut | Ready -> Degraded -> Failed`. `LoggedOut` và `NeedsAttention` là trạng thái hợp lệ, cần con người, không được tự "sửa".

## 5. Message pipeline

```text
Connector.WatchMessagesAsync
        |
        v
Resolve Conversation Identity      (ExternalConversationId, fallback Fingerprint)
        |
        +-- Claimed? -- NO --> Claim Detector only -> valid /bridge token? -> ClaimService
        |                                            |
        |                                            +-- không hợp lệ --> DISCARD (không persist, không log body)
        YES
        |
        v
Ignore-own-bridge-message check
        |
        v
Resolve BridgeMapping + direction enabled?
        |
        v
Dedup check (fingerprint cache)
        |
        v
Format message ([PLATFORM] Sender - HH:mm)
        |
        v
Channel<T> queue  -> Sender worker -> Connector.SendTextAsync
        |
        v
Persist BridgeMessage status + retry on failure
```

Thứ tự này quan trọng: **registry check đứng trước persistence**. Đừng đảo.

## 6. Message format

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

## 7. Deduplication & chống loop

Hai lớp, cả hai đều cần:

1. **Sender check (lớp chính):** message có sender là bridge account của chính platform đó -> bỏ qua, không coi là inbound.
2. **Outbound fingerprint (lưới an toàn):**

```text
SHA256(
  destinationPlatform +
  destinationConversationId +
  normalizedText +
  timeBucket
)
```

Cache 30–120 giây (in-memory hoặc SQLite). Lớp này xử lý trường hợp send timeout không rõ đã gửi hay chưa — retry sẽ bị chặn nếu thực ra đã gửi thành công.

Delivery semantics: **at-least-once**. Không cam kết exactly-once. Failure phải có structured log + status, không silent drop.

## 8. Persistence

SQLite + EF Core. DB mặc định `./data/bridge.db`, log `./logs/`.

- Migration được commit vào repo.
- Restart agent không được silent-drop message đang `Pending`/retryable (Phase 8).
- Xử lý `database is locked` tường minh, đừng nuốt exception.
- Backup script từ Phase 8; mã hóa backup nếu chứa nội dung chat thật.

## 9. Logging

Serilog, console + rolling file. Structured properties tối thiểu:

```text
Timestamp, Level, TenantId, MappingId, Platform, ConversationId,
MessageId, Operation, DurationMs, Result, ErrorCode, Exception
```

**Không bao giờ log:** password, OTP, auth token, claim token raw, session cookie, nội dung message của conversation chưa claim.

MVP được phép log body của message đã claim để debug, nhưng phải có option tắt/redact trước khi thương mại hóa.

## 10. Scale path

Beta 1–10 khách dùng chung một cặp bridge account:

```text
Bridge Node 01
- BridgeZalo
- BridgeViber
- Tenant 01..10
```

Khi vượt capacity/support threshold, chuyển sang account pool (`Node 02 -> Tenant 11-20`, ...). Schema nên *chuẩn bị chỗ* cho `BridgeNode` và `TenantNodeAssignment` nhưng **chưa implement ở MVP**. Plan Enterprise có thể dedicated bridge account per tenant.
