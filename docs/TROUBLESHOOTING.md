# TROUBLESHOOTING — ViberZaloBridge

Cập nhật lần cuối: 2026-08-08

> Từ Phase 4 file này sẽ có thêm mục về automation failure modes (window không tìm thấy, UI tree đổi,
> Zalo/Viber tự update, session bị Windows suspend...). Hiện tại chỉ có các lỗi môi trường/bootstrap.

## `/health` trả `Unhealthy`

Body sẽ ghi `Cannot connect to the bridge database`.

```powershell
./scripts/reset-local.ps1
```

Nếu vẫn lỗi: kiểm tra `data/bridge.db` có tồn tại và process khác có đang giữ file không.

## Port 5080 đã bị chiếm

```powershell
Get-NetTCPConnection -LocalPort 5080 | Select-Object OwningProcess
Get-Process -Id <OwningProcess>
```

Đổi port tạm thời:

```powershell
$env:Urls = 'http://localhost:5081'
dotnet run --project src/Bridge.AdminApi --no-launch-profile
```

## DB hoặc log xuất hiện trong `src/Bridge.AdminApi/` thay vì repo root

Bạn chạy `dotnet run` trực tiếp thay vì qua script. `dotnet run` đặt working directory là thư mục
project nên đường dẫn tương đối trong `appsettings.json` trỏ vào đó. Dùng `./scripts/run-local.ps1`,
hoặc tự set:

```powershell
$env:ConnectionStrings__Bridge = "Data Source=$PWD/data/bridge.db"
$env:Serilog__WriteTo__file__Args__path = "$PWD/logs/adminapi-.log"
```

## `dotnet ef` báo lỗi version không tương thích

Máy này có `dotnet-ef` global bản 7.0.8, không chạy được với EF Core 10. Repo dùng **local tool**:

```powershell
dotnet tool restore
```

Luôn gọi `dotnet ef ...` từ repository root để nó đọc `dotnet-tools.json`.

## `dotnet build` báo sai SDK version

`global.json` pin `10.0.302` với `rollForward: latestMinor`.

```powershell
dotnet --list-sdks
```

Nếu không có bản 10.x, cài .NET 10 SDK.

## Build fail vì `NU1902` / `NU1903` / `NU1904` (security advisory)

**Đây là cố ý.** `Directory.Build.props` bật NuGet audit cho mọi project, quét cả package transitive, và
biến advisory từ mức `moderate` trở lên thành **error chặn build**. Mức `low` (`NU1901`) chỉ là warning
nhưng vẫn phải xử lý trong phase gần nhất.

**Không** sửa bằng `<NoWarn>` hay tắt `NuGetAudit`. Cách xử lý đúng:

1. Đọc mã advisory trong thông báo lỗi, mở link GHSA để biết version đã vá.
2. Nếu package là **dependency trực tiếp** → nâng version trong `.csproj`.
3. Nếu package là **transitive** (bị package khác kéo về) → thêm `PackageReference` tường minh ở version
   đã vá. Đây là cách chuẩn để override transitive version trong NuGet. Kèm comment nói rõ vì sao pin.
4. Ghi lại vào `docs/PROJECT_STATE.md` mục "Quyết định kiến trúc đã chốt".

Kiểm tra cây phụ thuộc để biết ai kéo package về:

```powershell
dotnet list package --include-transitive
dotnet list package --vulnerable --include-transitive
```

**Tiền lệ đã xử lý — `SQLitePCLRaw.lib.e_sqlite3` NU1903:** EF Core 10.0.10 kéo về
`SQLitePCLRaw.bundle_e_sqlite3` 2.1.11, dính GHSA-2m69-gcr7-jv3q. `Bridge.Infrastructure.csproj` pin
tường minh lên `2.1.12`. Khi nâng EF Core, chạy `dotnet list package --include-transitive` để xem pin
này còn cần không — nếu EF Core đã tự kéo ≥ 2.1.12 thì gỡ pin cho gọn.

## Muốn nâng FluentAssertions

**Đừng.** Từ v8, FluentAssertions yêu cầu commercial licence có phí; v1 của dự án chỉ dùng dependency
miễn phí (xem `CLAUDE.md`). `7.2.0` là bản Apache-2.0 cuối cùng và đang được pin trong cả 5 test project.

Nếu thật sự cần thoát khỏi bẫy licence này, hướng đúng là **thay thế**, không phải mua:

- `Shouldly` (MIT) — cú pháp gần nhất, đổi `x.Should().Be(y)` thành `x.ShouldBe(y)`.
- `Assert` built-in của xUnit — không thêm dependency nào.

## Test SQLite fail vì file bị khóa

Test tạo file SQLite thật trong `%TEMP%`. Nếu thấy lỗi `The process cannot access the file`, thường là
connection pool chưa đóng — fixture đã gọi `SqliteConnection.ClearAllPools()`; nếu thêm test mới có
DbContext riêng, nhớ dispose context trước khi xóa file.
