# Phase 0 Report — Repository bootstrap + Architecture skeleton

Ngày: 2026-08-07 · Phase status: **DONE**

---

## 1. Summary

Solution .NET 10 gồm 12 project chạy được ngay: build sạch 0 warning, 16/16 automated test pass,
`GET http://localhost:5080/health` trả `Healthy` qua script tự động. Chưa đụng gì tới Zalo/Viber thật —
đúng phạm vi Phase 0.

Điều đáng chú ý nhất: đã có **architecture boundary test** chạy trong CI-able form, fail build ngay khi
`Bridge.Domain` / `Bridge.Application` / `Bridge.Connectors.Abstractions` lỡ reference FlaUI hay một
connector cụ thể. Đây là ràng buộc quan trọng nhất của roadmap (Phase 11 migrate sang official API chỉ
rẻ nếu core không biết message được lấy về bằng cách nào) và giờ nó được máy kiểm chứng, không phải
dựa vào kỷ luật của người viết code.

## 2. Files changed

**Cấu hình repo**

| File | Việc |
|---|---|
| `.gitignore` | template .NET + bỏ qua `/data/`, `/logs/`, `.claude/settings.local.json` |
| `global.json` | pin SDK `10.0.302`, `rollForward: latestMinor` |
| `.config/dotnet-tools.json` | local tool `dotnet-ef` 10.0.10 |
| `ViberZaloBridge.slnx` | solution (định dạng slnx của SDK 10) |

**Source**

| File | Việc |
|---|---|
| `src/Bridge.Domain/Enums.cs` | `ChatPlatform`, `TenantStatus`, `ClaimStatus`, `ChatMessageType`, `BridgeMessageStatus`, `ConnectorState` |
| `src/Bridge.Domain/Entities.cs` | `Tenant`, `Conversation`, `BridgeMapping`, `BridgeMessage` |
| `src/Connectors/Bridge.Connectors.Abstractions/IChatConnector.cs` | contract 5 method |
| `src/Connectors/Bridge.Connectors.Abstractions/ChatContracts.cs` | `ChatConversation`, `SendTextRequest`, `SendResult`, `IncomingChatMessage`, `ConnectorHealth` |
| `src/Connectors/Bridge.Connectors.Fake/FakeChatConnector.cs` | in-memory connector: inject inbound, capture outbound, inject send failure |
| `src/Bridge.Infrastructure/BridgeDbContext.cs` | 4 DbSet + index + unique constraint |
| `src/Bridge.Infrastructure/BridgeDbContextFactory.cs` | design-time factory cho `dotnet ef` |
| `src/Bridge.Infrastructure/DependencyInjection.cs` | `AddBridgeInfrastructure` |
| `src/Bridge.Infrastructure/Migrations/*_InitialCreate.cs` | migration đầu: 4 bảng + 8 index |
| `src/Bridge.AdminApi/Program.cs` | Serilog + health check DB + `/health` |
| `src/Bridge.Agent/Program.cs`, `Worker.cs` | host + DI 2 fake connector + log health mỗi 30s |
| `src/Bridge.AdminApi/appsettings*.json`, `src/Bridge.Agent/appsettings*.json` | Serilog console + rolling file, connection string, port 5080 |

**Tests** (16 test)

`tests/Bridge.Domain.Tests/DomainDefaultsTests.cs` ·
`tests/Bridge.Application.Tests/ArchitectureBoundaryTests.cs` ·
`tests/Bridge.Connectors.Fake.Tests/FakeChatConnectorTests.cs` ·
`tests/Bridge.Infrastructure.Tests/MigrationTests.cs` ·
`tests/Bridge.IntegrationTests/HealthEndpointTests.cs`

**Scripts**

`scripts/_common.ps1` (resolve repo root, set env) · `reset-local.ps1` · `test-all.ps1` ·
`run-local.ps1` · `smoke-test.ps1`

**Docs**

`docs/LOCAL_RUN.md` · `docs/TESTING.md` · `docs/TROUBLESHOOTING.md` · `docs/PROJECT_STATE.md` (cập nhật)

## 3. Architecture decisions

Chi tiết và lý do đã ghi vào `docs/PROJECT_STATE.md` mục "Quyết định kiến trúc đã chốt". Tóm tắt:

1. **`Tenant` thay vì `Customer`** — theo mục 4.1 của roadmap v2, không theo chữ trong prompt Phase 0 của chính v2 (hai chỗ này mâu thuẫn nhau).
2. **FluentAssertions 7.2.0** — v8+ cần licence thương mại trả phí, dự án nhắm thương mại hóa.
3. **`SQLitePCLRaw.bundle_e_sqlite3` 2.1.12** — vá advisory GHSA-2m69-gcr7-jv3q mà EF Core 10.0.10 kéo về.
4. **Hoãn `BridgeSetupSession` / `ConversationClaim` sang Phase 2** — nơi chúng thực sự được dùng.
5. **Không dùng `Directory.Build.props` / Central Package Management** — ít thành phần động, dễ chẩn đoán.
6. **Script ghi đè path DB/log bằng env var** — `dotnet run` đặt cwd là thư mục project nên path tương đối sẽ ghi nhầm chỗ. Kéo theo: sink file trong `appsettings.json` khai báo dạng object có key (`WriteTo.file`), không phải array.
7. **`Bridge.Agent` là nơi duy nhất biết implementation connector nào đang chạy** — Phase 5/6 chỉ đổi 2 dòng `AddSingleton` ở đó.

## 4. Commands executed

```powershell
dotnet build                              # 0 warning, 0 error
dotnet ef migrations add InitialCreate --project src/Bridge.Infrastructure --output-dir Migrations
dotnet test
./scripts/reset-local.ps1
./scripts/test-all.ps1
./scripts/smoke-test.ps1
dotnet run --project src/Bridge.Agent --no-launch-profile   # chạy thử ~20s
```

## 5. Automated test results

`./scripts/test-all.ps1`, 2026-08-07 — **output thật**:

```text
==> dotnet build
Build succeeded.
    0 Warning(s)
    0 Error(s)

==> dotnet test
Passed!  - Failed: 0, Passed: 4, Skipped: 0, Total: 4 - Bridge.Domain.Tests.dll (net10.0)
Passed!  - Failed: 0, Passed: 3, Skipped: 0, Total: 3 - Bridge.Application.Tests.dll (net10.0)
Passed!  - Failed: 0, Passed: 5, Skipped: 0, Total: 5 - Bridge.Connectors.Fake.Tests.dll (net10.0)
Passed!  - Failed: 0, Passed: 3, Skipped: 0, Total: 3 - Bridge.Infrastructure.Tests.dll (net10.0)
Passed!  - Failed: 0, Passed: 1, Skipped: 0, Total: 1 - Bridge.IntegrationTests.dll (net10.0)
All automated tests passed.
```

`./scripts/smoke-test.ps1` — **output thật** (acceptance criteria của Phase 0):

```text
==> Starting Bridge.AdminApi for the smoke test
[23:20:43 INF] Now listening on: http://localhost:5080
[23:20:45 DBG] Health check database with status Healthy completed after 301.8601ms
[23:20:45 INF] HTTP GET /health responded 200 in 379.8884 ms
GET http://localhost:5080/health -> 200 Healthy
SMOKE TEST PASSED
```

`./scripts/reset-local.ps1` — **output thật**:

```text
==> dotnet ef database update
Applying migration '20260807152024_InitialCreate'.
Done.
Local environment reset. Database: D:\...\BridgeMessage\data\bridge.db
```

`Bridge.Agent` — **output thật**:

```text
[23:22:03 INF] Connector health Zalo Ready fake connector
[23:22:03 INF] Connector health Viber Ready fake connector
```

## 6. Manual tests required

Checklist đầy đủ ở `docs/TESTING.md`. Còn 2 mục **chưa chạy**:

| # | Bước | Expected result |
|---|---|---|
| 4 | `./scripts/run-local.ps1` rồi mở `http://localhost:5080/health` trong browser | Trang hiện đúng chữ `Healthy` |
| 6 | Xóa `data/bridge.db` khi API đang chạy, rồi gọi lại `/health` | Trả `Unhealthy` kèm gợi ý chạy `reset-local.ps1`, **không crash process** |

Mục 4 đã được kiểm chứng gián tiếp bằng `smoke-test.ps1` (cùng endpoint, cùng port) — chỉ còn thiếu
xác nhận bằng mắt trên browser.

## 7. Known limitations

- Chưa có logic relay nào. `Bridge.Agent` mới chỉ log health, chưa đọc/gửi message.
- `Bridge.Application` là project rỗng.
- Chưa có claim flow, chưa có tenant portal, chưa có UI.
- Serilog file sink mất buffer khi process bị kill cứng (log agent 0 byte). Ghi vào nợ kỹ thuật, xử lý ở Phase 8.
- Chưa có commit git nào — file đã `git add`, chờ người dùng quyết định.
- Chưa xác nhận Zalo Desktop / Viber Desktop và 2 tài khoản `BridgeZalo` / `BridgeViber`.

## 8. Exact local run instructions

```powershell
cd D:\1.MySelf\13.MMO\2.SoftWare\BridgeMessage
./scripts/reset-local.ps1
./scripts/test-all.ps1
./scripts/smoke-test.ps1        # tự start + tự tắt, in PASS/FAIL

# chạy thường trực:
./scripts/run-local.ps1            # chỉ Admin API
./scripts/run-local.ps1 -WithAgent # kèm Bridge Agent
# rồi mở http://localhost:5080/health
```

## 9. Phase status

**DONE** — build sạch, toàn bộ automated test bắt buộc pass, acceptance criteria (`/health` = `Healthy`)
đã được chứng minh bằng output thật.

Phase tiếp theo: **Phase 1 — Message Core + Fake end-to-end bridge**.

---

## 10. Addendum 2026-08-08 — policy chốt sau review

Ba quyết định phát sinh từ review Phase 0, đã áp dụng và chạy lại toàn bộ test.

**(1) `Tenant` là tên entity duy nhất.** Trước đây chỉ ghi trong `PROJECT_STATE.md`; giờ đồng bộ vào
`CLAUDE.md`, `SKILL.md` mục 2(c) + mục 8, `references/architecture.md` §3, `references/phases.md` Phase 0.
Phân biệt rõ: "customer"/"khách hàng" là khái niệm nghiệp vụ trong văn xuôi, `Tenant`/`TenantId` là tên
trong code. Không đổi tên, không tạo entity `Customer`.

**(2) Version 1 (Phase 0–10) chỉ dùng dependency miễn phí + cho phép dùng thương mại.** Không trial,
không "free for non-commercial", không free-tier có ngưỡng tính phí. Policy + bảng bẫy đã biết ở
`SKILL.md` mục 5.1; checklist trước khi thêm package ở `references/conventions.md` §7.1. Thứ trả phí
(Zalo OA, Viber commercial partner) chỉ cân nhắc từ Phase 11 sau Go/No-Go.

Audit licence hiện tại — **toàn bộ đều free**:

| Package | Licence |
|---|---|
| xUnit, FluentAssertions **7.2.0** | Apache-2.0 |
| `Microsoft.*` (EF Core, ASP.NET Core, Test.Sdk, Mvc.Testing), `coverlet.collector` | MIT |
| Serilog + sink Console/File | Apache-2.0 |
| `SQLitePCLRaw.bundle_e_sqlite3` | Apache-2.0 |

FluentAssertions v8+ là licence trả phí — pin `7.2.0` giờ được ghi ở cả 4 nơi (`CLAUDE.md`,
`SKILL.md`, `TESTING.md`, `TROUBLESHOOTING.md`) kèm đường thoát (`Shouldly` MIT hoặc `Assert` của xUnit),
để lần sau không ai bump lên vì "bản mới hơn".

**(3) Advisory NuGet giờ chặn build, không chỉ cảnh báo.** Thêm `Directory.Build.props` chỉ chứa
security policy: `NuGetAudit` bật, `NuGetAuditMode=all` (quét cả transitive), `NU1902/1903/1904` là
**error**; `NU1901` (low) giữ ở mức warning để advisory chưa có bản vá không chặn toàn bộ công việc.

Đây là sửa đổi có ý thức của quyết định "không dùng `Directory.Build.props`" ở mục 3.5. Lý do phải tập
trung một file: Phase 5/6 sẽ thêm project connector, nếu policy nằm rải trong 12 `.csproj` thì project
thứ 13 sẽ lặng lẽ không có audit. `TargetFramework`/`Nullable`/`ImplicitUsings` vẫn ở từng `.csproj`.

Gate đã được **kiểm chứng thật**, không chỉ cấu hình: tạm hạ pin `SQLitePCLRaw.bundle_e_sqlite3` từ
`2.1.12` xuống `2.1.11` rồi build —

```text
error NU1903: Warning As Error: Package 'SQLitePCLRaw.lib.e_sqlite3' 2.1.11 has a known high severity
vulnerability, https://github.com/advisories/GHSA-2m69-gcr7-jv3q
Build FAILED.
    1 Error(s)
```

Đáng chú ý: package bị bắt là `SQLitePCLRaw.lib.e_sqlite3` — **transitive của** `bundle_e_sqlite3` mà ta
pin. Nghĩa là audit thật sự quét sâu chứ không chỉ dependency trực tiếp. Sau khi khôi phục pin `2.1.12`:

```text
dotnet list package --vulnerable --include-transitive
-> 12/12 project: "has no vulnerable packages given the current sources"

./scripts/test-all.ps1
Build succeeded.  0 Warning(s)  0 Error(s)
Passed! - 4 + 3 + 5 + 1 + 3 = 16/16
All automated tests passed.
```
