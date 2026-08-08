---
name: viber-zalo-bridge
description: Context và quy tắc kỹ thuật bắt buộc cho dự án ViberZaloBridge (.NET 10 relay tin nhắn hai chiều Zalo group <-> Viber group qua Desktop Connector, multi-tenant claim architecture). Dùng skill này ngay khi làm bất cứ việc gì trong repo BridgeMessage/ViberZaloBridge - viết code, sửa bug, thêm test, review, hay chỉ trả lời câu hỏi về kiến trúc. Cũng dùng khi người dùng nhắc tới bridge/relay Zalo-Viber, IChatConnector, BridgeMapping, claim code /bridge, SetupSession, tenant isolation, FlaUI/UI Automation cho Zalo hoặc Viber Desktop, hoặc nhắc tới "Phase 0..11" của roadmap. Đọc skill này TRƯỚC khi quét codebase - nó thay thế việc phải đọc lại cả project để lấy context.
---

# ViberZaloBridge — Project Context cho AI Coding Agent

## 0. Đọc gì trước khi làm bất cứ việc gì

1. **`docs/PROJECT_STATE.md`** — phase hiện tại, cái gì DONE, cái gì đang dở, blocker. Đây là nguồn duy nhất về *trạng thái*. Nếu file này mâu thuẫn với code, tin code và cập nhật lại file.
2. Phần 1–5 của skill này — invariant không được vi phạm.
3. Reference file tương ứng với việc bạn sắp làm (bảng ở mục 7).

Không cần grep cả repo để "hiểu context". Nếu skill + PROJECT_STATE không đủ, đó là bug của tài liệu — sửa tài liệu sau khi xong việc.

## 1. Sản phẩm là gì

Nhân viên ở công ty bị chặn Zalo nhưng dùng được Viber; khách hàng của họ lại dùng Zalo. Hệ thống bắc cầu (bridge) tin nhắn **text hai chiều** giữa một Zalo group và một Viber group.

```text
Zalo Group A                        Viber Group B
- Khách hàng                        - Nhân viên
- BridgeZalo (tài khoản trung gian) - BridgeViber (tài khoản trung gian)
        |                                   |
        +----------- Bridge Agent ----------+
```

Zalo -> Viber sẽ hiện:

```text
[ZALO] Nguyễn Minh - 17:23
Anh kiểm tra giúp em hợp đồng.
```

Đặc điểm định hình mọi quyết định kỹ thuật:

- **Không có official API phù hợp.** Zalo personal + Viber normal group không expose API cho bài toán này. MVP dùng **Desktop Connector / Windows UI Automation** và phải được coi là POC/beta, không SLA. Đây là lý do kiến trúc bắt buộc tách `IChatConnector` — để Phase 11 thay bằng Official API mà không viết lại core.
- **Chạy local trên MỘT PC Windows 24/7**, chi phí ~0đ. Không cloud, không Docker, không message broker ngoài.
- **Bridge account dùng chung.** Chỉ có 1 `BridgeZalo` + 1 `BridgeViber` phục vụ tất cả tenant. Đây là nguồn gốc của toàn bộ rủi ro bảo mật ở mục 3.
- **Text only** cho tới hết Phase 10. Không ảnh/video/voice/sticker/file.
- Quy mô mục tiêu: 1 khách -> beta ~10 khách, rồi mới quyết định đầu tư API chính thức.

## 2. Kiến trúc — 3 điều không được phá

**(a) Core không biết Zalo/Viber/FlaUI tồn tại.**
`Bridge.Domain`, `Bridge.Application`, `Bridge.Infrastructure` không được reference FlaUI hay bất cứ class Zalo/Viber-specific nào. Mọi platform đi qua `IChatConnector`:

```csharp
public interface IChatConnector
{
    ChatPlatform Platform { get; }
    Task<IReadOnlyList<ChatConversation>> GetConversationsAsync(CancellationToken ct);
    Task<SendResult> SendTextAsync(SendTextRequest request, CancellationToken ct);
    IAsyncEnumerable<IncomingChatMessage> WatchMessagesAsync(CancellationToken ct);
    Task<ConnectorHealth> GetHealthAsync(CancellationToken ct);
}
```

Nếu bạn thấy mình cần thêm method vào interface để làm một việc Zalo-specific, dừng lại — gần như chắc chắn logic đó thuộc về connector, không phải contract.

**(b) `FakeChatConnector` luôn phải chạy được toàn bộ core.**
Đây là lý do Phase 0–3 làm xong trước khi đụng UI Automation: 90% code phải kiểm chứng được bằng `dotnet test` không cần GUI. Thêm feature core mà không thêm được fake test cho nó là dấu hiệu thiết kế sai chỗ.

**(c) Mọi row dữ liệu customer-facing có `TenantId`.**
Lọc tenant ở **service/repository layer**, không phải ở UI hay controller. Xem mục 3.

> **Naming đã chốt: entity tên là `Tenant`, không phải `Customer`.** Roadmap v2 tự mâu thuẫn — mục 4.1
> định nghĩa `Tenant` nhưng prompt Phase 0 của chính nó lại viết "migration for Customer". Dự án theo
> mục 4.1. Trong tài liệu, chữ **"customer"/"khách hàng" là khái niệm nghiệp vụ** (người trả tiền dùng
> bridge), còn **`Tenant` là entity/bảng/`TenantId`** trong code. Đừng tạo entity `Customer`, đừng rename
> `Tenant` thành `Customer` "cho khớp roadmap".

## 3. Security gate — cơ chế One-Time Group Claim

Đây là phần dễ làm sai nhất và là lý do tài liệu lên v2. Đọc kỹ.

**Vấn đề:** `BridgeZalo` tham gia group của mọi khách. Nếu portal cho customer gọi `GetConversations()` để chọn group, customer A sẽ thấy tên group của customer B. **Rò rỉ danh sách khách hàng.**

**Giải pháp:** customer không bao giờ browse group. Họ *claim* group bằng mã dùng một lần.

```text
Customer A -> [Create Bridge] -> BR-Q7K4-M2PX (TTL 10 phút)

Zalo Group A                   Viber Group A
/bridge BR-Q7K4-M2PX           /bridge BR-Q7K4-M2PX
       |                               |
       +---------- Bridge Agent -------+
                       |
                 Validate Claim  -> bind Tenant A -> BridgeMapping
```

Các quy tắc bắt buộc, vi phạm là chặn merge:

| # | Quy tắc | Vì sao |
|---|---|---|
| 1 | Không tồn tại endpoint customer-facing kiểu `GET /all-groups`, `GET /conversations` chưa scope tenant | Lộ danh sách group khách khác |
| 2 | Pipeline là `Identify -> Registry check -> Process/Discard`, **không phải** `Read -> Persist -> Check tenant` | Persist trước rồi mới lọc nghĩa là nội dung chat của group lạ đã nằm trong DB |
| 3 | Conversation **chưa claim**: chỉ được kiểm tra pattern `/bridge <token>`. Mọi nội dung khác **discard trước khi persist/log** | Không được lưu tin nhắn của group mình không được phép đọc |
| 4 | DB chỉ lưu `CodeHash` (SHA-256/HMAC), không lưu raw token; log phải redact token | Token rò rỉ = chiếm group |
| 5 | Claim one-time, TTL mặc định 10 phút, race thì **first valid claim wins**, lần sau reject + audit warning | Chống reuse và chống cướp claim |
| 6 | Conversation đã claim **không thể** đổi `TenantId` bằng một message mới; muốn đổi phải qua Disconnect/Replace workflow tường minh | Chống chiếm quyền group bằng cách gửi token khác vào group đã bind |
| 7 | Cross-tenant ID guessing (đoán GUID) trả 403/404 theo policy thống nhất, kể cả khi ID có thật | Không cho dò dữ liệu bằng ID |
| 8 | Chỉ system admin local mới có diagnostics thấy toàn bộ conversation kỹ thuật, tách hẳn khỏi customer portal | Admin cần debug, customer thì không |

**Gate cứng của roadmap:** không được bắt đầu Phase 5/6 (connector thật) nếu Phase 3 chưa chứng minh bằng test rằng `unclaimed message -> discard before persistence` và cross-tenant isolation pass.

Chi tiết domain model claim, state machine, và bộ test bắt buộc: `references/claim-security.md`.

## 4. Relay semantics

- **At-least-once + deduplication.** Không cam kết exactly-once.
- Dedup fingerprint outbound: `SHA256(destinationPlatform + destinationConversationId + normalizedText + timeBucket)`, cache 30–120 giây.
- Ngoài fingerprint, **bỏ qua message có sender là bridge account của chính platform đó** — đây là lớp chống loop chính. Fingerprint là lưới an toàn thứ hai.
- Send fail -> retry exponential backoff có giới hạn -> `Failed` + structured log. **Không silent drop.**
- `BridgeMessage.Status`: `Pending / Sending / Sent / Failed / IgnoredDuplicate`.

## 5. Ràng buộc stack — đừng tự ý mở rộng

.NET 10 / C# · ASP.NET Core Minimal API · SQLite + EF Core · `System.Threading.Channels` (queue in-process) · Serilog · xUnit + FluentAssertions 7.2.0 · FlaUI (chỉ trong project connector Desktop) · Playwright (optional, UI test).

**Không thêm RabbitMQ / Redis / Kafka / SQL Server / Docker** trừ khi có số đo chứng minh SQLite + Channels không đủ. Mọi dependency mới phải nêu lý do trong report cuối phase. Lý do: đây là MVP chạy trên một PC cá nhân — mỗi hạ tầng thêm vào là một thứ nữa có thể chết lúc 3 giờ sáng mà không ai trực.

### 5.1 Version 1 chỉ dùng thứ miễn phí — không có ngoại lệ

**Mọi package, tool, service trong v1 (Phase 0–10) phải free và dùng được cho mục đích thương mại**
(MIT / Apache-2.0 / BSD / MS-PL, hoặc free tier không giới hạn thời gian). Không dùng trial, không dùng
"free cho open-source", không dùng thứ có phí khi vượt ngưỡng.

Lý do: cả roadmap tồn tại để trả lời "Desktop Connector có đủ ổn định để thương mại hóa không". Mục tiêu
chi phí vận hành ~0đ trên một PC. Nếu v1 đã dính licence trả phí thì câu trả lời bị bóp méo bởi chi phí
chứ không phải bởi kỹ thuật — và tệ hơn, licence trả phí bị phát hiện lúc chuẩn bị bán hàng là lúc đắt
nhất để thay.

Bẫy đã biết:

| Package | Bẫy | Quy tắc |
|---|---|---|
| **FluentAssertions** | Từ **v8** trở đi cần **commercial licence có phí**. v7.2.0 là bản Apache-2.0 cuối cùng. | **Pin cứng `7.2.0`.** Không `dotnet outdated`/Dependabot bump lên v8+. Muốn thoát hẳn bẫy thì chuyển sang `Shouldly` (MIT) hoặc `Assert` built-in của xUnit. |
| **MediatR**, **AutoMapper**, **MassTransit** | Đã chuyển sang model thương mại. | Không dùng. Dự án nhỏ, viết tay handler/mapping rẻ hơn. |
| **Playwright** | Free (MIT), nhưng chỉ optional cho UI test. | Được dùng. |
| **FlaUI** | MIT. | Được dùng, chỉ trong project connector Desktop. |

Trước khi thêm bất kỳ `PackageReference` nào: kiểm tra licence và ghi nó vào report cuối phase. Nếu
licence không rõ ràng hoặc có điều khoản "free for non-commercial", **không dùng**.

Thứ trả phí (Zalo OA/Official API, Viber commercial partner) chỉ được cân nhắc từ **Phase 11**, sau khi
Phase 10 Go/No-Go kết luận nên đầu tư.

Solution layout, domain model đầy đủ, cấu trúc thư mục: `references/architecture.md`.

## 6. Cách làm việc theo phase

Roadmap có 12 phase (0–11). Chỉ làm **phạm vi phase hiện tại** — xem `docs/PROJECT_STATE.md`. Không nhảy cóc trừ khi người dùng yêu cầu rõ.

### Vòng lặp chuẩn của một phase

1. Đọc `docs/PROJECT_STATE.md` + phần phase tương ứng trong `references/phases.md`.
2. Đọc code hiện có trước khi sửa. Giữ backward compatibility với test của phase trước.
3. Code.
4. Chạy thật: `dotnet restore` -> `dotnet build` -> `dotnet test` -> script smoke/self-test của phase.
5. Cập nhật `docs/LOCAL_RUN.md`, `docs/TESTING.md`, `docs/PROJECT_STATE.md`.
6. Viết report cuối phase (mục 6.2).

### 6.1 Definition of Done — không đủ thì không được ghi DONE

- [ ] `dotnet build` pass (thật, có output).
- [ ] `dotnet test` pass cho test của phase **và tất cả phase trước**.
- [ ] `docs/LOCAL_RUN.md` cập nhật, chạy được từ clean checkout.
- [ ] Script PowerShell của phase chạy được, resolve path tương đối theo repo root (không bắt user sửa absolute path).
- [ ] Không commit secret/token/password/OTP.
- [ ] `docs/PROJECT_STATE.md` cập nhật.

### 6.2 Report cuối phase (format cố định)

```text
1. Summary
2. Files changed
3. Architecture decisions
4. Commands executed
5. Automated test results       <- copy output thật
6. Manual tests required        <- checklist từng bước + expected result
7. Known limitations
8. Exact local run instructions
9. Phase status: DONE / READY FOR MANUAL TEST / BLOCKED
```

### 6.3 Quy tắc trung thực về test — quan trọng nhất

Từ Phase 5 trở đi, nhiều test cần Zalo/Viber Desktop thật + tài khoản đã login + một tài khoản thứ hai để gửi tin. Agent thường không có đủ những thứ này.

**Nếu bạn không thực sự chạy được một test, ghi `NOT EXECUTED` và nói rõ lý do.** Không được ghi PASS. Thay vào đó:

- tạo fake/mock harness cho phần logic có thể test được (parsing, selector mapping, state machine);
- viết checklist manual từng bước với expected result cụ thể;
- ghi rõ command để người dùng tự chạy.

Lý do quy tắc này tồn tại: cả roadmap được thiết kế để phát hiện sớm "Desktop Connector có đủ ổn định để thương mại hóa không". Một PASS giả làm hỏng chính câu hỏi mà dự án đang cố trả lời.

### 6.4 Ranh giới an toàn khi automation

Không bao giờ tự động nhập/bypass OTP, CAPTCHA, password, hay bất kỳ security control nào của Zalo/Viber. Không reverse-engineer private protocol làm kiến trúc mặc định. Nếu connector cần login, trạng thái đúng là `LoggedOut` / `NeedsAttention` để con người xử lý — không phải tự vượt qua.

## 7. Reference files — đọc khi cần

| Bạn đang làm | Đọc file |
|---|---|
| Domain model, solution layout, entity đầy đủ, connector contract | `references/architecture.md` |
| Bất cứ gì liên quan claim, tenant isolation, privacy, Phase 2/3/9 | `references/claim-security.md` |
| Scope + acceptance criteria + prompt gốc của một phase cụ thể | `references/phases.md` |
| Naming, test layout, logging fields, script conventions, checklist trước beta | `references/conventions.md` |
| Nguyên văn roadmap v2 (nguồn chân lý, không sửa) | `docs/ROADMAP.md` |
| Trạng thái hiện tại của dự án | `docs/PROJECT_STATE.md` |

## 8. Những nhầm lẫn hay gặp

- **"Thêm dropdown chọn group cho tiện"** — sai, đó chính xác là thứ v2 loại bỏ. Xem mục 3.
- **"Lưu message vào DB rồi lọc tenant sau"** — sai, vi phạm quy tắc 2 & 3.
- **"Dùng group display name làm khóa"** — sai, hai group có thể trùng tên. Ưu tiên `ExternalConversationId` ổn định, fallback `Fingerprint`.
- **"Phase 4 là Zalo connector"** — sai với v2. v2 chèn Phase 3 (claim security) nên connector Zalo là **Phase 5**, Viber là **Phase 6**. Nếu gặp tài liệu đánh số cũ (Zalo = Phase 4), đó là roadmap v1 — dùng v2.
- **"Core cần biết đang chạy Desktop hay Official connector"** — sai, đó là toàn bộ mục đích của `IChatConnector`.
- **"Roadmap viết `Customer` nên đổi `Tenant` thành `Customer`"** — sai, xem note ở mục 2(c). Entity là `Tenant`; "customer" chỉ là chữ trong văn xuôi.
- **"Nâng FluentAssertions lên bản mới nhất"** — sai, v8+ là licence trả phí. Xem mục 5.
