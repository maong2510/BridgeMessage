# PROJECT STATE — ViberZaloBridge

> File này là **nguồn duy nhất** về trạng thái dự án. Agent đọc file này trước khi làm bất cứ việc gì.
> Cập nhật ngay khi trạng thái phase thay đổi. Nếu file này mâu thuẫn với code thật, **tin code** và sửa lại file này.

**Cập nhật lần cuối:** 2026-08-07 (kết thúc Phase 0)
**Roadmap version:** v2.0 — Multi-tenant Claim Architecture (`docs/ROADMAP.md`)

---

## Trạng thái hiện tại

| | |
|---|---|
| **Phase hiện tại** | **Phase 1 — Message Core + Fake end-to-end bridge** |
| **Trạng thái** | `NOT STARTED` |
| **Blocker** | Không |
| **Việc tiếp theo** | `MessageRouter`, `BridgeMappingResolver`, `MessageFormatter`, queue bằng `System.Threading.Channels`, dedup, retry, `demo-fake-bridge.ps1` |

## Bảng phase

| Phase | Tên | Trạng thái |
|---|---|---|
| 0 | Repository bootstrap + Architecture skeleton | `DONE` |
| 1 | Message Core + Fake end-to-end bridge | `NOT STARTED` |
| 2 | Tenant Portal + Claim Session UI | `NOT STARTED` |
| 3 | Multi-tenant Claim Security + Conversation Registry **[GATE]** | `NOT STARTED` |
| 4 | Desktop Automation Foundation + Diagnostic Inspector | `NOT STARTED` |
| 5 | Zalo Desktop Connector (text only) | `NOT STARTED` |
| 6 | Viber Desktop Connector (text only) | `NOT STARTED` |
| 7 | Real Zalo <-> Viber E2E trên một PC | `NOT STARTED` |
| 8 | 24/7 Reliability / Beta hardening | `NOT STARTED` |
| 9 | Beta onboarding 1-10 customers bằng Group Claim | `NOT STARTED` |
| 10 | Go/No-Go assessment | `NOT STARTED` |
| 11 | Official API Migration | `NOT STARTED` |

Giá trị hợp lệ: `NOT STARTED` · `IN PROGRESS` · `READY FOR MANUAL TEST` · `BLOCKED` · `DONE`

## Gate đang mở/đóng

- **Phase 3 gate** (chặn Phase 5/6): `CHƯA ĐẠT`. Cần test chứng minh `unclaimed message -> discard before persistence` và cross-tenant isolation.

## Môi trường đã xác nhận

| | |
|---|---|
| OS | Windows 11 Pro 10.0.26200 |
| .NET SDK | 10.0.302 (cũng có 8.0.419, 8.0.204, 3.1.426) |
| Git | 2.54.0.windows.1 |
| Repo đã `git init` | **Rồi** (2026-08-07, chưa có commit nào — file đã `git add`) |
| Solution file | `ViberZaloBridge.slnx` (định dạng slnx của SDK 10, không phải `.sln`) |
| `dotnet-ef` | local tool 10.0.10 tại `.config/dotnet-tools.json` (bản global 7.0.8 trên máy **không dùng được** với EF Core 10) |
| Zalo Desktop | Chưa xác nhận |
| Viber Desktop | Chưa xác nhận |
| `BridgeZalo` account | Chưa tạo/chưa login |
| `BridgeViber` account | Chưa tạo/chưa login |

## Quyết định kiến trúc đã chốt

*(ghi lại mọi quyết định lệch khỏi roadmap, kèm lý do — để agent sau không "sửa lại cho đúng roadmap" một cách nhầm lẫn)*

- **Dùng `Tenant`, không dùng `Customer`.** Prompt Phase 0 trong roadmap v2 vẫn viết "migration for Customer, Conversation, ..." nhưng mục 4.1 của chính v2 định nghĩa `Tenant`. Chọn theo 4.1. Đừng đổi ngược lại.
- **FluentAssertions pin ở 7.2.0.** Từ v8 trở đi FluentAssertions yêu cầu commercial licence có phí; dự án này nhắm tới thương mại hóa nên giữ 7.2.0 — bản Apache-2.0 cuối cùng. Nếu cần nâng, phải mua licence hoặc chuyển sang `Shouldly`/assertion built-in của xUnit.
- **`SQLitePCLRaw.bundle_e_sqlite3` pin lên 2.1.12** trong `Bridge.Infrastructure.csproj`. EF Core 10.0.10 kéo về 2.1.11 vốn dính advisory GHSA-2m69-gcr7-jv3q (NU1903). Kiểm tra lại pin này khi nâng EF Core.
- **`BridgeSetupSession` và `ConversationClaim` chưa tạo entity ở Phase 0**, dời sang Phase 2 đúng chỗ chúng được dùng. `Conversation.ClaimedBySetupSessionId` hiện là `Guid?` trần, chưa có FK — Phase 2 sẽ thêm ràng buộc.
- **Không dùng `Directory.Build.props` / Central Package Management.** Template .NET 10 đã phát `net10.0` + nullable + implicit usings đồng nhất; ít thành phần động hơn thì một PC chạy 24/7 dễ chẩn đoán hơn. Nếu số project tăng mạnh ở Phase 4-6 thì cân nhắc lại.
- **Đường dẫn DB và log được script ghi đè bằng biến môi trường.** `dotnet run` đặt working directory là thư mục project, nên path tương đối trong `appsettings.json` sẽ ghi vào `src/Bridge.AdminApi/`. `scripts/_common.ps1` set `ConnectionStrings__Bridge` và `Serilog__WriteTo__file__Args__path` bằng đường dẫn tuyệt đối theo repo root. Vì thế sink file trong `appsettings.json` phải khai báo dạng **object có key** (`WriteTo.file`) chứ không phải array — array thì override phải dùng chỉ số, rất dễ vỡ.

## Nợ kỹ thuật / việc bỏ ngỏ

- **Serilog file sink mất buffer khi process bị kill cứng.** Quan sát thấy `logs/agent-*.log` là 0 byte sau khi `Stop-Process -Force`. Không ảnh hưởng Phase 0-3 nhưng phải xử lý ở **Phase 8** (đặt `flushToDiskInterval`, hoặc shutdown có `Log.CloseAndFlush`) vì log là bằng chứng duy nhất khi bridge chạy 24/7 không người trực.
- **`Bridge.Application` hiện là project rỗng** (chỉ có test architecture boundary trỏ vào). Phase 1 sẽ lấp đầy.
- **Chưa có commit git nào.** File đã `git add` nhưng chưa commit — chờ người dùng quyết định message/author.
- **Chưa xác nhận Zalo Desktop / Viber Desktop và 2 tài khoản bridge.** Chưa cần tới Phase 4-5, nhưng nên chuẩn bị sớm vì cần số điện thoại riêng.

## Nhật ký phase

*(mỗi phase kết thúc thêm một dòng: ngày, phase, trạng thái, link tới report nếu có)*

| Ngày | Phase | Kết quả |
|---|---|---|
| 2026-08-07 | — | Khởi tạo tài liệu skill + project state. Chưa viết code. |
| 2026-08-07 | 0 | `DONE`. 12 project, 16/16 automated test pass, build 0 warning. `./scripts/smoke-test.ps1` → `GET /health` = `200 Healthy`. Report: `docs/reports/PHASE_00.md` |
