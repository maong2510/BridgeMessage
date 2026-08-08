# ViberZaloBridge

Relay tin nhắn text hai chiều giữa một Zalo group và một Viber group, chạy local trên một PC Windows 24/7 bằng Desktop Connector (UI Automation). .NET 10 / C#.

## Đọc trước khi làm bất cứ việc gì

1. **Skill `viber-zalo-bridge`** (`.claude/skills/viber-zalo-bridge/SKILL.md`) — kiến trúc, invariant bảo mật, quy tắc làm việc theo phase. Đây là context đầy đủ; không cần quét cả repo để hiểu dự án.
2. **`docs/PROJECT_STATE.md`** — phase hiện tại, cái gì đã xong, blocker.

`docs/ROADMAP.md` là nguồn chân lý (roadmap v2.0) — đọc khi cần chi tiết nguyên văn, **không sửa file này**.

## Ba điều dễ làm sai nhất

1. **Core không được reference FlaUI / Zalo / Viber.** Mọi platform đi qua `IChatConnector`.
2. **Khách hàng không bao giờ browse group list.** Bridge account dùng chung cho mọi tenant — lộ list là lộ danh sách khách hàng. Group được bind bằng one-time claim code `/bridge <token>`.
3. **Conversation chưa claim: discard trước khi persist/log.** Pipeline là `Identify -> Registry check -> Process/Discard`, không phải `Read -> Persist -> Check tenant`.

## Hai quy ước đã chốt, đừng "sửa lại cho đúng roadmap"

- **Entity tên là `Tenant`, không phải `Customer`.** Roadmap tự mâu thuẫn (mục 4.1 dùng `Tenant`, prompt Phase 0 viết `Customer`); dự án theo 4.1 và migration `InitialCreate` đã tạo bảng `Tenants`. Chữ "customer"/"khách hàng" trong tài liệu là khái niệm nghiệp vụ, không phải tên class.
- **Version 1 (Phase 0–10) chỉ dùng dependency miễn phí, cho phép dùng thương mại.** Không trial, không "free for non-commercial", không free-tier có ngưỡng tính phí. Cụ thể: **FluentAssertions pin cứng ở `7.2.0`** vì v8+ là licence trả phí. Chi tiết + bảng bẫy: `SKILL.md` mục 5.1. Thứ trả phí chỉ được cân nhắc từ Phase 11.

## Không báo test PASS nếu chưa thực sự chạy

Từ Phase 5 nhiều test cần Zalo/Viber Desktop thật. Không chạy được thì ghi `NOT EXECUTED` + checklist manual. Cả roadmap tồn tại để đo xem Desktop Connector có đủ ổn định để thương mại hóa không — PASS giả phá hỏng chính câu hỏi đó.
