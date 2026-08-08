# ViberZaloBridge

Relay tin nhắn text hai chiều giữa một Zalo group và một Viber group, chạy local trên một PC Windows 24/7 bằng Desktop Connector (UI Automation). .NET 10 / C#.

## Đọc trước khi làm bất cứ việc gì

1. **Skill `viber-zalo-bridge`** (`.claude/skills/viber-zalo-bridge/SKILL.md`) — kiến trúc, invariant bảo mật, quy tắc làm việc theo phase. Đây là context đầy đủ; không cần quét cả repo để hiểu dự án.
2. **`docs/PROJECT_STATE.md`** — phase hiện tại, cái gì đã xong, blocker.

`docs/ROADMAP.md` là nguồn chân lý (roadmap v2.0) — đọc khi cần chi tiết nguyên văn, **không sửa file này**.

## Ba điều dễ làm sai nhất

1. **Core không được reference FlaUI / Zalo / Viber.** Mọi platform đi qua `IChatConnector`.
2. **Customer không bao giờ browse group list.** Bridge account dùng chung cho mọi tenant — lộ list là lộ danh sách khách hàng. Group được bind bằng one-time claim code `/bridge <token>`.
3. **Conversation chưa claim: discard trước khi persist/log.** Pipeline là `Identify -> Registry check -> Process/Discard`, không phải `Read -> Persist -> Check tenant`.

## Không báo test PASS nếu chưa thực sự chạy

Từ Phase 5 nhiều test cần Zalo/Viber Desktop thật. Không chạy được thì ghi `NOT EXECUTED` + checklist manual. Cả roadmap tồn tại để đo xem Desktop Connector có đủ ổn định để thương mại hóa không — PASS giả phá hỏng chính câu hỏi đó.
