# Roadmap Phases 0–11 — Reference

Bản chắt lọc từ `docs/ROADMAP.md` v2.0. Trạng thái hiện tại nằm ở `docs/PROJECT_STATE.md`, **không** ở file này.

> **Cảnh báo đánh số:** roadmap v1 có 11 phase (Zalo connector = Phase 4). v2 chèn Phase 3 (Claim Security) nên **Zalo = Phase 5, Viber = Phase 6**. Nếu thấy tài liệu/comment nói "Phase 4 Zalo", đó là v1 — đã lỗi thời.

## Thứ tự và gate

```text
0 Repository bootstrap
1 Core + Fake E2E
2 Tenant Portal + Claim Session UI
3 Multi-tenant Claim Security + Conversation Registry   <-- GATE CỨNG
4 Desktop Automation Foundation
5 Zalo Desktop Connector
6 Viber Desktop Connector
7 Real Zalo <-> Viber E2E
8 24/7 Reliability / Soak
9 Beta 1-10 customers bằng Group Claim
10 Go/No-Go
11 Official API Migration
```

**Gate:** không bắt đầu Phase 5/6 nếu Phase 3 chưa chứng minh `unclaimed message -> discard before persistence` và cross-tenant isolation tests chưa pass.

Lý do thứ tự này: Phase 0–3 kiểm chứng được 100% bằng automated test không cần GUI. Nếu nhảy thẳng vào UI automation, bạn sẽ debug đồng thời business logic *và* selector — cực kỳ tốn thời gian và khó biết cái nào hỏng.

---

## Phase 0 — Repository bootstrap + Architecture skeleton

**Mục tiêu:** solution sạch, build/test/run được ngay, chưa đụng Zalo/Viber.

**Phạm vi:** projects theo layout chuẩn · domain primitives/enum/result type · `IChatConnector` · Fake connector · `appsettings.json` + env vars · Serilog console + rolling file · SQLite EF Core + migration đầu tiên (Tenant, Conversation, BridgeMapping, BridgeMessage) · `GET /health` · scripts `reset-local.ps1`, `test-all.ps1`, `run-local.ps1`, `smoke-test.ps1` · `docs/LOCAL_RUN.md`, `docs/TESTING.md`, `docs/TROUBLESHOOTING.md`.

> Nguyên văn roadmap viết "migration for **Customer**, Conversation, ..." nhưng mục 4.1 của chính nó
> định nghĩa `Tenant`. **Bảng là `Tenant`** — đã chốt và đã có migration `InitialCreate`. Đừng "sửa lại
> cho khớp roadmap".

**Acceptance:**

```powershell
./scripts/reset-local.ps1
./scripts/test-all.ps1
./scripts/run-local.ps1
```

rồi `GET http://localhost:5080/health` trả `Healthy`.

---

## Phase 1 — Message Core + Fake end-to-end bridge

**Mục tiêu:** hoàn thành toàn bộ logic bridge bằng Fake Connector trước khi đụng UI Automation.

**Phạm vi:** `MessageRouter` · `BridgeMappingResolver` · `MessageFormatter` · queue bằng `System.Threading.Channels` · dedup service · retry exponential backoff có giới hạn · persist `BridgeMessage` (`Pending/Sending/Sent/Failed/IgnoredDuplicate`) · `FakeChatConnector` inject inbound + capture outbound · seed demo data.

**Test bắt buộc:**

1. Zalo -> Viber relay thành công
2. Viber -> Zalo relay thành công
3. Disabled direction không relay
4. Disabled mapping không relay
5. Duplicate inbound không gửi lại
6. Message do bridge account gửi không loop
7. Send fail tạm thời -> retry -> success
8. Send fail quá số lần -> `Failed`
9. Tenant isolation

**Acceptance:** script tạo hai fake conversation, map chúng, inject `Zalo / Minh / Hello`, Fake Viber nhận đúng:

```text
[ZALO] Minh
Hello
```

Thêm `scripts/demo-fake-bridge.ps1` để chạy local xem output thật.

---

## Phase 2 — Tenant Portal + Claim Session UI

**Mục tiêu:** onboarding bridge **không expose global conversation list**.

**Phạm vi:** CRUD Tenant · tenant context giả lập local · `Create Bridge SetupSession` · sinh one-time claim code TTL 10 phút (lưu `CodeHash`) · trang trạng thái Zalo/Viber `Waiting/Claimed` · Activate/Cancel/Regenerate · customer chỉ xem claimed conversation + mapping của tenant mình · Fake Connector hỗ trợ inject `/bridge <code>`.

**Acceptance:**

- Customer A không thể list group/customer B
- Không tồn tại customer-facing `GET /all-groups`
- Claim token one-time, expire đúng TTL, không reuse được
- DB không lưu raw token
- Fake E2E claim được Zalo + Viber rồi activate mapping
- Refresh browser không mất setup status

`LOCAL_RUN.md` phải mô tả end-to-end: Create Session -> inject Zalo claim -> inject Viber claim -> Activate -> send fake relay.

---

## Phase 3 — Multi-tenant Claim Security + Conversation Registry  **[GATE]**

**Mục tiêu:** lớp bảo vệ bắt buộc trước khi kết nối app thật. Agent nhìn thấy nhiều group bằng shared account nhưng chỉ process dữ liệu của conversation đã claim.

**Phạm vi:** `IConversationRegistry` · `IClaimDetector` · `IClaimService` · tenant-scoped repository · authorization guard · audit event không chứa body unclaimed · claim race first-wins · disconnect/replace workflow.

**Acceptance:** xem đầy đủ 10 test bắt buộc trong `claim-security.md` mục 6. Cốt lõi:

- Unclaimed normal message -> không tạo `BridgeMessage`, không ghi text vào log/DB
- Chỉ claim command hợp lệ mới sang Claim Service
- Conversation đã claim không tự đổi `TenantId`
- Replace/disconnect có workflow tường minh
- Test chứng minh tenant A không truy cập dữ liệu tenant B

Tạo `docs/SECURITY_CLAIM_FLOW.md`.

---

## Phase 4 — Desktop Automation Foundation + Diagnostic Inspector

**Mục tiêu:** automation framework reusable bằng FlaUI/Windows UI Automation, **chưa** viết selector Zalo/Viber.

**Phạm vi:** process attach/start abstraction · main window discovery · `WaitUntil`/retry helper có timeout rõ ràng · UI element query abstraction · UI tree dump ra text/json · screenshot khi lỗi (chỉ local diagnostic) · connector state machine `NotRunning/Starting/LoggedOut/Ready/Degraded/Failed` · mọi timeout & polling interval cấu hình được.

**Không:** hardcode logic Zalo/Viber vào common layer. Không OCR trừ khi UI Automation không expose text — OCR không phải mặc định.

**Security prerequisite:** mọi conversation event vẫn phải đi qua `ConversationRegistry` của Phase 3. Inspector chỉ dành system admin local.

**Acceptance:**

```powershell
./scripts/inspect-app.ps1 -ProcessName notepad
```

dump được UI tree, chứng minh framework hoạt động. Cập nhật `TROUBLESHOOTING.md`: process không tìm thấy, window chưa ready, selector fail, session bị lock.

---

## Phase 5 — Zalo Desktop Connector (text only)

**Mục tiêu:** `BridgeZalo` liệt kê conversation, mở conversation, phát hiện message text mới + sender name, gửi text, report health/login-required.

**Nguyên tắc:** chỉ dùng chức năng UI mà bridge account có quyền thao tác. Không bypass login/security. Selector tập trung trong một module riêng để sửa nhanh khi UI đổi. Diagnostic dump khi selector fail. Không tự nhập OTP/CAPTCHA/password.

Ưu tiên **stable UI identifier**, không chỉ group name. Không relay outbound của chính `BridgeZalo` thành inbound mới.

**Manual real-app checklist (10 bước):**

1. Login `BridgeZalo` thủ công
2. Add vào group test `TEST-ZALO-BRIDGE`
3. Run connector diagnostic
4. Verify group xuất hiện
5. Từ account khác gửi `ZALO-IN-001`
6. Verify agent nhận đúng sender/text
7. Agent gửi `ZALO-OUT-001`
8. Verify group nhận đúng message
9. Restart Zalo Desktop -> connector recover
10. Logout -> health = `LoggedOut`/`NeedsAttention`, không tự bypass login

Nếu không có app/session thật: ghi **REAL ZALO TEST NOT EXECUTED**, đưa checklist vào `docs/TESTING.md`. Tạo `scripts/test-zalo-connector.ps1`.

---

## Phase 6 — Viber Desktop Connector (text only)

Tương tự Phase 5 cho Viber normal group bằng bridge account riêng.

**Lưu ý:** tuyệt đối không giả định Viber Bot API đọc được normal group — phase này là Desktop UI connector.

**Manual checklist:** login `BridgeViber` -> add `TEST-VIBER-BRIDGE` -> discover -> nhận `VIBER-IN-001` -> gửi `VIBER-OUT-001` -> restart Viber recover -> disconnect/login-required health đúng.

Chỉ báo REAL TEST PASS nếu thực sự có Windows interactive session + Viber Desktop + account đã login **và đã chạy**. Nếu không: NOT EXECUTED. Tạo `scripts/test-viber-connector.ps1`. Mọi fake/core/integration test cũ phải tiếp tục pass.

---

## Phase 7 — Real Zalo <-> Viber E2E trên một PC

**Scenario:** `TEST-ZALO-BRIDGE <-> TEST-VIBER-BRIDGE`. Zalo gửi `E2E-ZV-001` -> Viber nhận `[ZALO] <Sender>\nE2E-ZV-001`. Chiều ngược lại `E2E-VZ-001`.

**Phạm vi:** wiring hai connector vào `MessageRouter` · persist conversation identity/mapping · retry + dedup với connector thật · graceful shutdown · restart agent không mất mapping · diagnostics dashboard (health 2 connector, queue depth, sent/failed, last activity).

**Test bắt buộc:** 100 message sequential mỗi chiều · burst 20 · duplicate simulation · disable direction · disable mapping · restart một desktop app · restart bridge agent · network interruption ngắn · confirm không infinite loop.

**Acceptance:** 100 sequential mỗi chiều không loop · không duplicate do bridge tạo · delay được đo và log · failure visible, không silent drop.

Tạo `scripts/e2e-local.ps1`. Lưu report `docs/test-reports/phase-7.md`. Không đánh dấu production-ready cho tới khi manual E2E pass.

---

## Phase 8 — 24/7 Reliability / Beta hardening

**Phạm vi:** `BridgeSupervisor`/watchdog · auto-start khi Windows boot/login · restart connector khi crash (an toàn) · health check định kỳ · circuit breaker có backoff (không spam restart) · `NeedsAttention` khi cần login thủ công · persistent queue/recovery (restart không silent-drop `Pending`) · log rotation + retention · SQLite backup · message retention cấu hình được · diagnostics dashboard · export diagnostics zip không chứa secret · alert abstraction (core không phụ thuộc Telegram).

**Test:** simulate connector failure · process exit · transient send error · restart agent với `Pending` message · database locked · disk/log rotation · tenant isolation regression.

**Soak test:** tối thiểu 7 ngày, theo dõi tổng inbound, sent success, failed, duplicate blocked, average latency, p95 latency, connector restarts, manual interventions.

Tạo `docs/SOAK_TEST.md` + `scripts/start-bridge.ps1`, `stop-bridge.ps1`, `backup.ps1`, `diagnostics.ps1`.

Chỉ ghi **"Beta Ready"** khi automated test pass *và* soak test thực tế được xác nhận. Chưa soak đủ 7 ngày -> trạng thái là **"Ready for Soak Test"**.

---

## Phase 9 — Beta onboarding 1 -> 10 customers bằng Group Claim

**Quy trình:** tạo Tenant -> customer `Create Bridge` nhận code -> add bridge account vào group -> gửi `/bridge <code>` ở Zalo -> gửi ở Viber -> portal realtime hiện hai group đã claim (chỉ tenant hiện tại) -> xác nhận tên group -> Activate -> test keyword hai chiều -> enable beta + sign-off.

**Phạm vi:** onboarding wizard · realtime status (SignalR hoặc polling) · per-customer/per-mapping enable/disable + kill switch · per-mapping rate limit + queue guard · audit log cho admin action và claim outcome · export diagnostics theo tenant, redact message content cấu hình được · Replace/Disconnect bằng claim flow mới.

**Guardrails:** không quay lại flow discover-all-conversations. Unclaimed content không persist/log. Mọi bảng có `TenantId`. Kill switch. Rate limit + max queue length + alert. Diagnostics system-admin tách quyền khỏi portal.

**Security regression tests:** tenant A không list/view dữ liệu B · API reject cross-tenant ID · no raw claim token in logs/DB · unclaimed message không persist · diagnostics export scoped đúng tenant.

Tạo `docs/BETA_ONBOARDING.md` + `docs/customer-checklists/<customer-code>.md`.

---

## Phase 10 — Go/No-Go

Chủ yếu phân tích dữ liệu thật, ít code. Đọc metrics/log/test report có sẵn. **Không bịa dữ liệu chưa thu thập.**

Tạo `docs/GO_NO_GO.md`: số customer active · message volume · success/failure/duplicate rate · median/p95 latency · số connector restart · số `NeedsAttention`/manual intervention · top 10 failure reason · support burden · rủi ro ToS/API/desktop UI · đề xuất *Continue Desktop Beta / Migrate Zalo Official / Contact Viber Partner / Stop & Redesign*.

Thiếu data -> ghi "insufficient evidence" + liệt kê chính xác cần thu thêm gì. Không kết luận production readiness chỉ dựa trên unit test.

**KPI tham chiếu:** relay success > 99% khi desktop app hoạt động bình thường · không infinite loop · duplicate do bridge < 0.1% · median latency < 3 giây · không silent drop · manual intervention đủ thấp để support thương mại.

Quan trọng hơn con số tuyệt đối là **support burden**: nếu mỗi tuần connector hỏng do UI update và phải sửa selector, cần migrate sang official API sớm hơn dù success rate cao.

---

## Phase 11 — Official API Migration

> **Đây là phase đầu tiên được phép phát sinh chi phí.** Phase 0–10 bắt buộc chỉ dùng dependency free
> (xem `SKILL.md` mục 5.1). Zalo OA/Official API và Viber commercial partner là thứ trả phí — chỉ mở
> hầu bao sau khi Phase 10 Go/No-Go kết luận nên đầu tư, kèm số đo thật.

**Không xóa Desktop Connector.** Tạo connector mới song song: `ZaloOfficialConnector` (Zalo OA/OpenAPI/GMF), `ViberOfficialConnector` (placeholder/contract cho tới khi có commercial API spec chính thức).

**Yêu cầu:** connector selection per customer/mapping qua configuration · core `MessageRouter` không biết Desktop hay Official · migration không mất conversation mapping/history · secret qua secure configuration/env/secret store, không commit · contract test dùng Fake HTTP server · feature flag để rollback về Desktop.

**Chỉ implement endpoint cụ thể khi có tài liệu API chính thức + credential hợp lệ.** Không reverse-engineer, không bịa undocumented endpoint.

**Nguồn cần xác minh lại tại thời điểm triển khai:**

- Zalo Developers: https://developers.zalo.me/ và https://developers.zalo.me/docs/ (OA, Webhook, "Nhóm chat - GMF")
- Viber REST Bot API: https://developers.viber.com/docs/api/rest-bot-api/
- Viber Help Center về Group/Community/Channel và bot capability

Lưu ý: Viber public REST Bot API mô tả bot gửi tới **user đã subscribe** (`receiver` = user id), không đương nhiên giải quyết normal group.
