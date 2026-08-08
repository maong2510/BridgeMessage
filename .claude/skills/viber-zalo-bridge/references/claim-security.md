# Claim Security & Tenant Isolation — Reference

Đây là phần khác biệt lớn nhất giữa roadmap v1 và v2, và là **security gate cứng**: Phase 5/6 (connector thật) không được bắt đầu nếu các test ở mục 6 chưa pass.

## 1. Mối đe dọa cụ thể

Chỉ có **một** `BridgeZalo` và **một** `BridgeViber` phục vụ mọi khách. Tài khoản đó nằm trong group của tất cả tenant.

Hệ quả:

- Gọi `GetConversationsAsync()` trả về group của *mọi khách*. Đưa list này ra portal = customer A đọc được tên group, tên công ty, cấu trúc khách hàng của customer B.
- Connector nhìn thấy *nội dung tin nhắn* của mọi group nó tham gia, kể cả group chưa được ai claim, kể cả group đã claim bởi tenant khác.

Vì vậy có hai lớp phòng thủ độc lập: **không cho browse** (mục 2) và **không cho persist cái không được phép đọc** (mục 3).

## 2. One-Time Group Claim flow

```text
Customer A -> [Create Bridge] -> BR-Q7K4-M2PX (TTL 10 phút)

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

Các bước:

1. Chủ hệ thống quản lý `BridgeZalo` / `BridgeViber`. Khách **không** đăng nhập tài khoản cá nhân vào phần mềm.
2. Customer login portal (tenant của mình) -> `Create Bridge`.
3. Backend sinh `BridgeSetupSession` + claim code entropy đủ tốt, TTL mặc định 10 phút. **DB chỉ lưu `CodeHash`.**
4. Customer add `BridgeZalo` vào Zalo group, `BridgeViber` vào Viber group.
5. Customer gửi `/bridge BR-Q7K4-M2PX` trong **chính hai group đó**.
6. Agent nhận diện claim token **chỉ trong conversation chưa đăng ký**. Nội dung khác của unclaimed conversation bị discard.
7. Backend bind hai conversation vào đúng `TenantId` + `SetupSessionId`.
8. Đủ hai đầu -> `Status = Ready` -> customer/admin xác nhận tên group -> `Activate` -> tạo `BridgeMapping`.
9. Token hết hạn hoặc đã dùng -> vô hiệu.

**UI tối thiểu** (không có dropdown chứa toàn bộ conversation):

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

  [Activate]  disabled until both claimed
```

Refresh browser không được làm mất setup status — trạng thái nằm ở server, không ở client state.

## 3. Pipeline bắt buộc: Identify -> Registry -> Process/Discard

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

**Sai:** `Read -> Persist -> Check Tenant`. Nếu bạn insert row rồi mới lọc, nội dung của group bạn không có quyền đọc đã nằm trong database và có thể đã vào log. Không sửa được bằng cách xóa sau.

**Đúng:** identity resolve trước, registry check trước, chỉ khi `Claimed` mới cho đi tiếp vào pipeline có persistence.

## 4. Thành phần cần implement (Phase 3)

| Thành phần | Trách nhiệm |
|---|---|
| `IConversationRegistry` | Lookup nhanh theo `platform + ExternalConversationId` (fallback `Fingerprint`). Có cache vì chạy trên mọi inbound event. |
| `IClaimDetector` | Chỉ nhận đúng dạng `/bridge <token>`. Không log raw token. Không "đoán" gần đúng. |
| `IClaimService` | Validate hash, TTL, tenant, platform, status, first-claim-wins. Bind conversation. |
| Tenant-scoped repository | Mọi query customer-facing nhận `TenantId` như tham số bắt buộc, không phải filter tùy chọn. |
| Authorization guard | Chặn cross-tenant ID ở API, kể cả khi caller đoán đúng GUID. |
| Audit event | `tenant, platform, conversation technical key, outcome`. **Không** chứa message body của group unclaimed. |

## 5. Quy tắc chi tiết

**Claim token**

- Entropy đủ tốt, format dễ đọc/dễ gõ trên mobile (ví dụ `BR-Q7K4-M2PX`).
- TTL mặc định 10 phút, cấu hình được.
- One-time. Dùng rồi -> `Used`. Hết hạn -> `Expired`. Cancel -> `Revoked`.
- DB lưu hash. Log redact. Không đưa raw token vào audit event.

**Race condition**

Cùng một token bị gửi ở hai Zalo group (hoặc hai Viber group) gần như đồng thời: **first valid claim wins**, các lần sau reject + ghi audit warning. Cần xử lý ở tầng DB (unique constraint / transaction), không chỉ check-then-act trong bộ nhớ.

**Bind bất biến**

Conversation đã claim **không** đổi `TenantId` bằng một message mới. Nếu ai đó gửi token của tenant khác vào group đã bind -> reject + audit. Muốn đổi phải qua workflow tường minh:

- **Disconnect:** conversation ngừng relay, `ClaimStatus = Disconnected`.
- **Replace:** tạo setup session mới, claim group mới; conversation cũ bị disable. Không có bước nào cho phép browse group list.

**API surface**

- Không tồn tại customer-facing `GET /all-groups` hay `GET /conversations` chưa scope tenant.
- Customer chỉ query được conversation/mapping đã claim thuộc tenant của mình.
- Diagnostics thấy toàn bộ conversation kỹ thuật là quyền **system admin local**, tách hẳn khỏi portal.
- Cross-tenant ID -> 403/404 theo một policy thống nhất trong toàn API (chọn một, đừng lẫn lộn — lẫn lộn tạo oracle để dò ID nào tồn tại).

## 6. Bộ test bắt buộc (gate của Phase 3)

Phase 5/6 bị chặn cho tới khi những test này pass:

1. **100 normal message từ unclaimed group -> 0 `BridgeMessage` record.** Đồng thời assert log không chứa body của những message đó.
2. Valid claim -> đúng **một** `Conversation` bound đúng tenant + platform.
3. Reuse token -> rejected.
4. Cùng token gửi ở hai group đồng thời -> chỉ first claim thắng.
5. Tenant A đoán đúng `ConversationId` của B -> forbidden/not found.
6. Disconnect -> message không relay nữa.
7. Replace -> conversation cũ disabled, conversation mới hoạt động.
8. Token sai / expired / của tenant khác -> reject.
9. Raw token không xuất hiện trong DB và không xuất hiện trong log.
10. Tenant A không list/view được mapping, conversation, message của B.

## 7. Security/Privacy checklist cho beta

- Shared `BridgeZalo`/`BridgeViber` tham gia nhiều group, nhưng customer **không bao giờ** browse global group list.
- Customer-facing endpoint luôn tenant-scoped; global diagnostics chỉ system admin local.
- Conversation chưa claim: chỉ inspect tối thiểu để detect `/bridge <token>`.
- Claim token one-time, TTL ngắn, entropy tốt, DB lưu hash, log redact.
- Claim bind bất biến cho tới khi explicit disconnect/replace.
- Cross-tenant ID guessing trả 403/404 theo policy thống nhất.
- Bridge account chỉ tham gia group thực sự cần relay; định kỳ review membership.
- PC bridge bật Windows login/password + BitLocker nếu có dữ liệu thật.
- Không expose SQLite/Admin UI ra Internet khi chưa có authentication/TLS đúng chuẩn. Admin UI mặc định bind localhost. Cần remote thì dùng VPN/Tailscale.
- Tenant filtering ở service/repository layer, không chỉ UI.
- Backup mã hóa nếu chứa nội dung chat thật. Có retention policy/xóa message khi hết cần.
- Không lưu password, OTP, QR session secret của account khách.
- Audit log cho claim, activate, disconnect, replace, kill-switch — không log nội dung unclaimed.
