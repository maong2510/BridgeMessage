# Conventions — ViberZaloBridge

## 1. Test pyramid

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

| Tầng | Phụ thuộc | Chạy khi nào |
|---|---|---|
| Unit | Không cần desktop app | Luôn luôn, mọi lần build |
| Integration | SQLite test database + Fake Connector | Luôn luôn |
| Connector smoke | Cần Windows UI session | Khi có GUI |
| Real E2E | Cần 2 test group + tài khoản thứ ba gửi tin | Manual, có người |

**Không được để real E2E là loại test duy nhất chứng minh một tính năng.** Nếu một logic chỉ kiểm chứng được bằng E2E thật, hãy tách nó ra thành phần thuần logic (parser, formatter, state machine) test được bằng unit test.

Tooling: xUnit + FluentAssertions **7.2.0** (pin cứng — v8+ là licence trả phí, xem mục 7). Playwright optional cho admin web UI.

## 2. Quy tắc trung thực về kết quả test

Đây là quy tắc nghiêm khắc nhất của dự án, vì mục đích của cả roadmap là trả lời "Desktop Connector có đủ ổn định để thương mại hóa không". Một PASS giả phá hỏng chính câu hỏi đó.

- Chỉ ghi PASS khi đã **thực sự chạy** và có output.
- Không chạy được -> ghi `NOT EXECUTED` + lý do cụ thể (không có GUI session / chưa login BridgeZalo / không có tài khoản thứ hai...).
- Kèm theo: fake/mock harness cho phần logic test được, checklist manual từng bước, expected result cụ thể, command để người dùng tự chạy.
- Không viết "nên chạy `dotnet test`" thay cho việc chạy nó.

## 3. Scripts

Tất cả script PowerShell nằm ở `scripts/`, **resolve path tương đối theo repository root**. Người dùng không phải sửa absolute path.

| Script | Xuất hiện từ | Việc |
|---|---|---|
| `reset-local.ps1` | Phase 0 | Xóa/khởi tạo lại DB + log |
| `test-all.ps1` | Phase 0 | restore + build + test toàn bộ |
| `run-local.ps1` | Phase 0 | Chạy AdminApi/Agent local |
| `smoke-test.ps1` | Phase 0 | Kiểm tra `/health` = Healthy |
| `demo-fake-bridge.ps1` | Phase 1 | Demo relay bằng Fake Connector |
| `inspect-app.ps1` | Phase 4 | Dump UI tree của một process |
| `test-zalo-connector.ps1` | Phase 5 | Smoke test Zalo connector |
| `test-viber-connector.ps1` | Phase 6 | Smoke test Viber connector |
| `e2e-local.ps1` | Phase 7 | Preflight + start + hướng dẫn test E2E |
| `start-bridge.ps1` / `stop-bridge.ps1` / `backup.ps1` / `diagnostics.ps1` | Phase 8 | Vận hành 24/7 |

## 4. `docs/LOCAL_RUN.md` — nội dung tối thiểu bắt buộc

Cập nhật sau **mỗi** phase:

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
- Health:   http://localhost:5080/health

Data
- SQLite: ./data/bridge.db
- Logs:   ./logs/

Stop
- Ctrl+C hoặc ./scripts/stop-bridge.ps1 (từ Phase 8)

Reset
- ./scripts/reset-local.ps1
```

## 5. Tài liệu phải cập nhật theo phase

| File | Khi nào |
|---|---|
| `docs/PROJECT_STATE.md` | Mỗi lần trạng thái phase đổi |
| `docs/LOCAL_RUN.md` | Mỗi phase |
| `docs/TESTING.md` | Mỗi phase (đặc biệt manual checklist) |
| `docs/TROUBLESHOOTING.md` | Từ Phase 4 (automation failure modes) |
| `docs/SECURITY_CLAIM_FLOW.md` | Phase 3 |
| `docs/SOAK_TEST.md` | Phase 8 |
| `docs/BETA_ONBOARDING.md` | Phase 9 |
| `docs/GO_NO_GO.md` | Phase 10 |
| `docs/ROADMAP.md` | **Không sửa** — nguồn chân lý |

## 6. Logging fields

Structured properties tối thiểu trên mọi log liên quan message/connector:

```text
Timestamp, Level, TenantId, MappingId, Platform, ConversationId,
MessageId, Operation, DurationMs, Result, ErrorCode, Exception
```

**Cấm log:** password, OTP, auth token, claim token raw, session cookie, message body của conversation chưa claim.

Message body của conversation **đã claim** được phép log để debug ở MVP, nhưng phải có option tắt/redact — bật redact trước khi thương mại hóa.

## 7. Dependency policy

Stack chốt: .NET 10 · ASP.NET Core Minimal API · SQLite + EF Core · `System.Threading.Channels` · Serilog · xUnit + FluentAssertions 7.2.0 · FlaUI (chỉ project connector Desktop) · Playwright (optional).

Không thêm RabbitMQ/Redis/Kafka/SQL Server/Docker nếu chưa có nhu cầu **đo được**. Mọi dependency mới phải nêu lý do trong report cuối phase.

Lý do: hệ thống chạy trên một PC cá nhân không ai trực ban đêm. Mỗi hạ tầng thêm vào là một điểm hỏng nữa, và chi phí vận hành phải gần 0.

### 7.1 Version 1 chỉ dùng thứ miễn phí

**Mọi dependency của v1 (Phase 0–10) phải free và cho phép dùng thương mại.** Không trial, không
"free for non-commercial", không free-tier có ngưỡng tính phí. Chi tiết + bảng bẫy đã biết: mục 5.1 của
`SKILL.md`.

Checklist trước khi thêm một `PackageReference`:

- [ ] Licence là MIT / Apache-2.0 / BSD / MS-PL (hoặc tương đương permissive)?
- [ ] Version *kế tiếp* của nó có đổi sang model trả phí không? (FluentAssertions v8, MediatR, AutoMapper đã làm thế)
- [ ] Có pin version cụ thể chưa? Range kiểu `7.*` sẽ tự trôi qua bản trả phí.
- [ ] Đã ghi licence vào report cuối phase chưa?

Nếu không chắc → không thêm. Với dự án quy mô này, viết tay thường rẻ hơn nợ licence.

### 7.2 Vá security advisory của package

`Directory.Build.props` bật NuGet audit cho **mọi** project, quét cả package transitive. Advisory từ
mức `moderate` trở lên (`NU1902`/`NU1903`/`NU1904`) **fail build**; mức `low` (`NU1901`) hiện thành
warning và phải xử lý trong phase gần nhất. Không tắt cảnh báo, không `NoWarn`.

Cách xử lý đúng khi build fail vì advisory:

1. Nâng package trực tiếp nếu nó là dependency trực tiếp.
2. Nếu là **transitive** (bị package khác kéo về), thêm `PackageReference` tường minh ở version đã vá —
   đây là cách chuẩn để override transitive version trong NuGet. Kèm comment nói rõ vì sao pin và khi nào
   gỡ được.
3. Ghi vào `docs/TROUBLESHOOTING.md` + decision log của `docs/PROJECT_STATE.md`.

Tiền lệ: EF Core 10.0.10 kéo về `SQLitePCLRaw.bundle_e_sqlite3` 2.1.11 dính GHSA-2m69-gcr7-jv3q; xử lý
bằng cách pin tường minh lên 2.1.12 trong `Bridge.Infrastructure.csproj`.

## 8. Ranh giới an toàn khi automation

- Không tự động nhập hoặc bypass OTP, CAPTCHA, password, anti-bot, hay bất kỳ security control nào.
- Không reverse-engineer private protocol làm kiến trúc mặc định.
- Không thay đổi security/login setting của Zalo/Viber Desktop khi chạy test.
- Cần login -> trạng thái `LoggedOut` / `NeedsAttention` để con người xử lý.
- Không lưu password/OTP/QR session secret của tài khoản khách — customer không đăng nhập vào bridge.

## 9. Reliability checklist trước beta

- [ ] Windows sleep/hibernate tắt cho PC bridge
- [ ] Internet ổn định
- [ ] Zalo/Viber không bị Windows power saver suspend
- [ ] App update behavior đã test
- [ ] Windows Update/reboot policy có kiểm soát
- [ ] Bridge Agent auto-start/recovery
- [ ] SQLite backup
- [ ] Log rotation
- [ ] Disk free monitoring
- [ ] Connector `NeedsAttention` rõ ràng
- [ ] Có cách disable toàn bộ bridge nhanh (kill switch)
- [ ] 7-day soak test hoàn tất trước beta rộng

## 10. Report cuối phase

```text
1. Summary
2. Files changed
3. Architecture decisions
4. Commands executed
5. Automated test results       <- output thật
6. Manual tests required        <- checklist + expected result
7. Known limitations
8. Exact local run instructions
9. Phase status: DONE / READY FOR MANUAL TEST / BLOCKED
```

Không đánh dấu DONE nếu build hoặc mandatory automated test fail.
