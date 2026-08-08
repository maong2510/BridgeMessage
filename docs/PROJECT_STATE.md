# PROJECT STATE — ViberZaloBridge

> File này là **nguồn duy nhất** về trạng thái dự án. Agent đọc file này trước khi làm bất cứ việc gì.
> Cập nhật ngay khi trạng thái phase thay đổi. Nếu file này mâu thuẫn với code thật, **tin code** và sửa lại file này.

**Cập nhật lần cuối:** 2026-08-08 (sau Phase 1 — relay core chạy end-to-end trên fake connector)
**Roadmap version:** v2.0 — Multi-tenant Claim Architecture (`docs/ROADMAP.md`)

---

## Trạng thái hiện tại

| | |
|---|---|
| **Phase hiện tại** | **Phase 2 — Tenant Portal + Claim Session UI** |
| **Trạng thái** | `NOT STARTED` |
| **Blocker** | Không |
| **Việc tiếp theo** | Entity `BridgeSetupSession` + `ConversationClaim` (đã dời từ Phase 0 sang), FK cho `Conversation.ClaimedBySetupSessionId`, sinh claim code `BR-XXXX-XXXX`, UI tạo setup session, Claim Detector nhận `/bridge <token>` |

## Bảng phase

| Phase | Tên | Trạng thái |
|---|---|---|
| 0 | Repository bootstrap + Architecture skeleton | `DONE` |
| 1 | Message Core + Fake end-to-end bridge | `DONE` |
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
| Repo đã `git init` | **Rồi**. Commit đầu tiên `e9ae4ad` (2026-08-08, 60 file) — toàn bộ Phase 0. Chưa có remote. |
| Solution file | `ViberZaloBridge.slnx` (định dạng slnx của SDK 10, không phải `.sln`) |
| `dotnet-ef` | local tool 10.0.10 tại `.config/dotnet-tools.json` (bản global 7.0.8 trên máy **không dùng được** với EF Core 10) |
| Zalo Desktop | Chưa xác nhận |
| Viber Desktop | Chưa xác nhận |
| `BridgeZalo` account | Chưa tạo/chưa login |
| `BridgeViber` account | Chưa tạo/chưa login |

## Quyết định kiến trúc đã chốt

*(ghi lại mọi quyết định lệch khỏi roadmap, kèm lý do — để agent sau không "sửa lại cho đúng roadmap" một cách nhầm lẫn)*

- **Dùng `Tenant`, không dùng `Customer`.** Prompt Phase 0 trong roadmap v2 vẫn viết "migration for Customer, Conversation, ..." nhưng mục 4.1 của chính v2 định nghĩa `Tenant`. Chọn theo 4.1. Đừng đổi ngược lại. Đã ghi rõ trong `CLAUDE.md`, `SKILL.md` mục 2(c), `references/architecture.md` §3, `references/phases.md` Phase 0 để agent sau không "sửa lại cho khớp roadmap". Chữ "customer"/"khách hàng" trong văn xuôi là khái niệm nghiệp vụ, không phải tên class.
- **Version 1 (Phase 0–10) chỉ dùng dependency miễn phí + cho phép dùng thương mại.** Không trial, không "free for non-commercial", không free-tier có ngưỡng tính phí. Lý do: mục tiêu chi phí vận hành ~0đ, và licence trả phí bị phát hiện lúc chuẩn bị bán hàng là lúc đắt nhất để thay. Policy đầy đủ + checklist trước khi thêm package: `SKILL.md` mục 5.1 và `references/conventions.md` §7.1. Thứ trả phí (Zalo OA, Viber commercial partner) chỉ cân nhắc từ Phase 11 sau khi Go/No-Go kết luận.
- **FluentAssertions pin ở 7.2.0.** Từ v8 trở đi FluentAssertions yêu cầu commercial licence có phí; giữ 7.2.0 — bản Apache-2.0 cuối cùng. **Không để Dependabot/`dotnet outdated` bump lên v8+.** Nếu muốn thoát hẳn bẫy licence thì chuyển sang `Shouldly` (MIT) hoặc `Assert` built-in của xUnit, không phải mua licence.
- **`SQLitePCLRaw.bundle_e_sqlite3` pin lên 2.1.12** trong `Bridge.Infrastructure.csproj`. EF Core 10.0.10 kéo về 2.1.11 vốn dính advisory GHSA-2m69-gcr7-jv3q (NU1903). Kiểm tra lại pin này khi nâng EF Core.
- **`Directory.Build.props` được thêm, nhưng CHỈ chứa NuGet audit policy** — đây là sửa đổi có ý thức của quyết định "không dùng `Directory.Build.props`" bên dưới. `NuGetAudit` bật, `NuGetAuditMode=all` (quét cả transitive), advisory từ `moderate` trở lên (`NU1902/1903/1904`) là **error chặn build**; mức `low` vẫn là warning để không chặn việc khi chưa có bản vá. Lý do phải tập trung vào một file: Phase 5/6 sẽ thêm project connector mới, nếu policy nằm rải trong 12 `.csproj` thì project thứ 13 sẽ lặng lẽ không có audit. `TargetFramework`/`Nullable`/`ImplicitUsings` vẫn để trong từng `.csproj`.
- **`BridgeSetupSession` và `ConversationClaim` chưa tạo entity ở Phase 0**, dời sang Phase 2 đúng chỗ chúng được dùng. `Conversation.ClaimedBySetupSessionId` hiện là `Guid?` trần, chưa có FK — Phase 2 sẽ thêm ràng buộc.
- **Không dùng Central Package Management; `Directory.Build.props` chỉ dùng cho security policy.** Template .NET 10 đã phát `net10.0` + nullable + implicit usings đồng nhất; ít thành phần động hơn thì một PC chạy 24/7 dễ chẩn đoán hơn. Ngoại lệ duy nhất là NuGet audit (xem mục trên) vì nó phải áp cho *mọi* project kể cả project chưa tồn tại.
- **Format relay mặc định KHÔNG có timestamp** (`[ZALO] Minh` xuống dòng `Hello`). Roadmap Phase 1 acceptance và `references/architecture.md` §6 (`[ZALO] Nguyễn Minh - 17:23`) mâu thuẫn nhau; chọn theo acceptance vì nó là gate của phase. Biến thể có giờ vẫn còn, bật bằng `RelayOptions.IncludeTimestamp = true`, có test riêng. Đừng "sửa lại cho khớp architecture.md".
- **Dedup dùng TTL cache thay vì time-bucket hash.** `architecture.md` §7 mô tả fingerprint có `timeBucket`; message gửi lúc 10:29:59 đọc lại lúc 10:30:01 sẽ rơi 2 bucket khác nhau và echo lọt lưới. Cache TTL 60s (`RelayOptions.DedupWindow`) không có biên đó. Lệch có chủ ý.
- **`IgnoredDuplicate` được persist, `IgnoredUnclaimed` thì không.** Duplicate xảy ra trên conversation đã claim nên ghi lại là hợp lệ — số row `IgnoredDuplicate` tăng là dấu hiệu connector bắt đầu đọc lặp màn hình. Unclaimed tuyệt đối không ghi gì, và log ở nhánh đó không chứa tên group lẫn nội dung.
- **`RelaySender` / `MessageRouter` là class thường, không phải `BackgroundService`.** Giữ `Bridge.Application` không phụ thuộc `Microsoft.Extensions.Hosting` và test drive được trọn một lần gửi mà không cần dựng host. Vỏ hosted service (`InboundWatcherService`, `RelaySenderService`) nằm ở `Bridge.Agent`.
- **Demo Phase 1 chạy bên trong chính Agent host**, bật bằng `Demo:Enabled=true` (`DemoScenarioService`). Cố ý không viết script tự new object graph riêng: cùng DI graph với production thì demo xanh mới chứng minh được wiring. Phase 5/6 thay fake connector bằng connector thật thì service này đơn giản là không chạy nữa.
- **Đường dẫn DB và log được script ghi đè bằng biến môi trường.** `dotnet run` đặt working directory là thư mục project, nên path tương đối trong `appsettings.json` sẽ ghi vào `src/Bridge.AdminApi/`. `scripts/_common.ps1` set `ConnectionStrings__Bridge` và `Serilog__WriteTo__file__Args__path` bằng đường dẫn tuyệt đối theo repo root. Vì thế sink file trong `appsettings.json` phải khai báo dạng **object có key** (`WriteTo.file`) chứ không phải array — array thì override phải dùng chỉ số, rất dễ vỡ.

## Nợ kỹ thuật / việc bỏ ngỏ

- **Serilog file sink mất buffer khi process bị kill cứng.** Quan sát thấy `logs/agent-*.log` là 0 byte sau khi `Stop-Process -Force`. Không ảnh hưởng Phase 0-3 nhưng phải xử lý ở **Phase 8** (đặt `flushToDiskInterval`, hoặc shutdown có `Log.CloseAndFlush`) vì log là bằng chứng duy nhất khi bridge chạy 24/7 không người trực.
- **Retry chỉ sống trong process.** Agent chết giữa chừng thì `BridgeMessage` kẹt ở `Sending` và không ai nhặt lại. Cần một lượt quét lúc khởi động ở **Phase 8**.
- **Dedup cache nằm trong RAM**, restart là mất → ngay sau restart có thể relay lại một message vừa gửi. Phase 8 (persist fingerprint hoặc quét `BridgeMessages` gần nhất lúc khởi động).
- **Queue capacity hard-code 1000** trong `AddBridgeApplication`. Chưa cần cấu hình, nhưng nhớ khi có nhiều tenant.
- **`Bridge.Domain`/`Bridge.Application` chưa có `Directory.Build.props`-level analyzer.** Mới chỉ có NuGet audit. Cân nhắc bật `TreatWarningsAsErrors` toàn cục ở Phase 8 khi code đã ổn định.
- **Chưa xác nhận Zalo Desktop / Viber Desktop và 2 tài khoản bridge.** Chưa cần tới Phase 4-5, nhưng nên chuẩn bị sớm vì cần số điện thoại riêng.

## Nhật ký phase

*(mỗi phase kết thúc thêm một dòng: ngày, phase, trạng thái, link tới report nếu có)*

| Ngày | Phase | Kết quả |
|---|---|---|
| 2026-08-07 | — | Khởi tạo tài liệu skill + project state. Chưa viết code. |
| 2026-08-07 | 0 | `DONE`. 12 project, 16/16 automated test pass, build 0 warning. `./scripts/smoke-test.ps1` → `GET /health` = `200 Healthy`. Report: `docs/reports/PHASE_00.md` |
| 2026-08-08 | 0 | Commit đầu tiên `e9ae4ad`. Chốt policy sau review: entity là `Tenant` (đồng bộ vào skill + `CLAUDE.md`); v1 chỉ dùng dependency free; thêm `Directory.Build.props` bật NuGet audit chặn build từ mức moderate (đã kiểm chứng bằng cách hạ pin xuống bản dính CVE → build FAILED). |
| 2026-08-08 | 1 | `DONE`. Relay core end-to-end trên fake connector: 40/40 automated test pass (đủ 9 test bắt buộc của roadmap), build 0 warning, `./scripts/demo-fake-bridge.ps1 -Fresh` → `DEMO PASSED - 4/4 checks` đúng format `[ZALO] Minh` / `Hello`. Report: `docs/reports/PHASE_01.md` |
