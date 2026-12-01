# PHASE E – Báo cáo chuẩn hóa database, Identity Seeder và cấu hình môi trường

## 1. Kết luận tổng quan

**Kết quả: PASS có điều kiện.** Đã chuẩn hóa guard theo môi trường, giới hạn
Identity Seeder đúng chính sách Development opt-in, cập nhật fixture E2E để tự
khởi tạo dữ liệu riêng và bổ sung kiểm thử cấu hình. Build và xUnit thực tế đều
thành công; không chạy ứng dụng, migration, Seeder trên `App.db`, gửi email hay
chạy E2E trong giai đoạn này.

Production **chưa sẵn sàng phát hành** do chưa có domain, AllowedHosts và
connection string triển khai. Guard hiện chủ động fail-fast cho tới khi cấu
hình đó được cung cấp.

## 2. Cấu hình trước và sau

| Hạng mục | Trước E.3 | Sau E.7 | Trạng thái |
|---|---|---|---|
| Development database | Startup bị ghim vào đường dẫn máy cá nhân tới `App_Test.db`; cấu hình gốc trỏ tương đối tới `App.db` | `App.db` được phân giải từ `ContentRootPath`; bắt buộc file tồn tại và dùng `Mode=ReadWrite` | PASS |
| Testing database | Không có mapping theo môi trường; có nguy cơ nhận cấu hình gốc `App.db` | `appsettings.Testing.json` chỉ định `App_Test.db`; guard từ chối các DB không đúng môi trường | PASS |
| E2E database | Đã có guard `App_E2E_Test.db`; startup còn phụ thuộc Seeder để tạo Admin | Tiếp tục chỉ dùng `App_E2E_Test.db`; fixture tạo roles, claims và identities test riêng | PASS (build; E2E chưa chạy) |
| Production database | Có thể kế thừa cấu hình gốc; chưa có fail-fast rõ ràng | Bắt buộc `ConnectionStrings__DemoMvcDb` từ môi trường, đường dẫn tuyệt đối, file có sẵn; từ chối tên DB Development/Testing/E2E/backup | PASS (unit test policy) |
| Migration/tạo DB tự động | Không thấy lệnh migrate trong startup; guard cũ mở đường cho cấu hình SQLite tạo file | Không gọi `Migrate`/`EnsureCreated` trong startup; mọi môi trường yêu cầu database có sẵn và ép `Mode=ReadWrite` | PASS |
| Seeder | Chạy vô điều kiện; có thể xác nhận email và gán role Admin cho account đã tồn tại | Chỉ chạy khi Development và `IdentitySeed:Enabled=true`; không tự sửa hoặc nâng quyền account hiện hữu | PASS (unit test in-memory) |

`appsettings.json` và `appsettings.Development.json` chỉ chứa cấu hình local,
không chứa mật khẩu Admin/SMTP. `appsettings.Testing.json` được thêm riêng.
Không tạo `appsettings.Production.json` hay domain giả. `publish/appsettings.json`
được chỉnh từ wildcard sang AllowedHosts local-only; cấu hình này không đủ để
triển khai Production.

## 3. Database theo môi trường

- **Development:** `App.db`, đường dẫn tương đối tính từ `ContentRootPath`, file
  phải tồn tại. Connection string được chuẩn hóa sang đường dẫn tuyệt đối và
  `Mode=ReadWrite`; không tự tạo DB.
- **Testing:** `App_Test.db` theo `appsettings.Testing.json`; cấu hình trỏ tới
  `App.db` bị từ chối.
- **E2E:** `App_E2E_Test.db`; cấu hình trỏ tới database khác bị từ chối.
- **Production:** chỉ dùng connection string tường minh từ biến môi trường;
  không fallback sang appsettings, `App.db`, database test hoặc backup. Production
  cũng yêu cầu file hiện hữu và đường dẫn tuyệt đối.
- Không chạy migration, không khởi động ứng dụng, không chạy Seeder thật. XUnit
  dùng SQLite in-memory cho test nghiệp vụ; các test an toàn dữ liệu chỉ đọc
  `App_Test.db`/`App_E2E_Test.db`.

## 4. Identity Seeder và kết quả Admin/Role

- Seeder mặc định tắt trong cấu hình. Chỉ `Development` + `IdentitySeed:Enabled`
  rõ ràng là `true` mới qua policy.
- Testing, E2E và Production không chạy Seeder, kể cả khi `Enabled=true`.
- Roles `Admin`, `Manager`, `User` và quyền Manager tiếp tục được tạo idempotent
  khi Seeder được gọi trong phạm vi được phép.
- Admin mới chỉ được tạo khi username/email chưa bị sử dụng; mật khẩu lấy từ
  User Secrets hoặc môi trường.
- Nếu account tương ứng đã tồn tại, Seeder không đổi password, không xác nhận
  email, không gán role Admin và không cập nhật thông tin account. Nếu thiếu role
  Admin, Seeder ghi cảnh báo không chứa thông tin định danh và để account nguyên
  trạng.
- XUnit in-memory xác nhận seeder idempotent, giữ nguyên password, và không
  xác nhận/nâng quyền account đã tồn tại. Có kiểm thử cấu hình thiếu, password
  yếu và xung đột username/email.
- **Không kiểm tra hoặc thay đổi Admin/roles đã lưu trong `App.db`**; thao tác đó
  không được phép trong Giai đoạn E.

## 5. AllowedHosts và PublicOrigin

- Root/Development AllowedHosts giới hạn ở `localhost;127.0.0.1`.
- Development `Authentication:PublicOrigin` là
  `https://localhost:7056`, khớp HTTPS launch profile; link xác thực/reset vẫn
  dùng cấu hình cố định, không lấy host từ request.
- Production policy từ chối AllowedHosts rỗng, wildcard, localhost/loopback;
  yêu cầu HTTPS PublicOrigin có host nằm trong AllowedHosts.
- **Production chưa có domain** nên hiện cố ý không đủ cấu hình để chạy công
  khai. Không có domain hoặc hostname Production nào được tự đặt.
- Không đọc giá trị User Secrets; không thay đổi User Secrets. SMTP không được
  cấu hình hoặc sử dụng trong quá trình kiểm thử này.

## 6. README và repository

README đã được cập nhật với yêu cầu .NET 10 SDK, restore/build/run, cấu hình
User Secrets, mặc định `App.db`, cách bật/tắt Seeder, unit test, E2E, SMTP và
cảnh báo không commit database/backup. README không còn hướng dẫn chạy migration
trên database hiện hữu như một phần của quy trình chạy ứng dụng.

`publish/appsettings.json` trước đây có `AllowedHosts: "*"`. Đã đổi thành
localhost-only và đặt mode SQLite read-write. File này vẫn là artifact được Git
theo dõi; cần review lại trước khi phát hành thật và chỉ thay AllowedHosts bằng
host đã được chủ dự án cấp.

## 7. Build, test và package audit

| Kiểm tra | Kết quả | Bằng chứng |
|---|---|---|
| Build ứng dụng | PASS | `dotnet build .\DemoMVC.csproj -c Release --no-restore`; 0 warning, 0 error |
| Build unit test | PASS | `dotnet build .\DemoMVC.Tests\DemoMVC.Tests.csproj -c Release --no-restore`; 0 warning, 0 error |
| Build E2E test | PASS | `dotnet build .\DemoMVC.E2E.Tests\DemoMVC.E2E.Tests.csproj -c Test --no-restore`; 0 warning, 0 error |
| xUnit | PASS | `dotnet test .\DemoMVC.Tests\DemoMVC.Tests.csproj -c Release`; 51 passed, 0 failed, 0 skipped |
| Playwright E2E | NOT RUN | Không chạy theo giới hạn Giai đoạn E; fixture vừa được thay đổi nên kết quả 10/10 ở Giai đoạn B chỉ là lịch sử, cần chạy lại trước phát hành |
| Khởi chạy ứng dụng / Production | NOT RUN | Chủ động không khởi chạy ứng dụng để tránh kết nối hoặc ghi database |
| NuGet vulnerability audit | PASS | `dotnet list package --vulnerable --include-transitive` trên ứng dụng, unit test và E2E: không có package dễ bị tổn thương theo các nguồn hiện tại |
| `git diff --check` và `git diff --cached --check` | PASS | Cả hai lệnh hoàn tất không có lỗi |

E2E project được build và file cài Chromium được xác nhận có tồn tại; không chạy
host, Playwright, cleanup fixture hay ghi `App_E2E_Test.db`.

## 8. SHA-256 database trước/sau

Các hash trước đã được ghi nhận trong E.1/E.2. Hash sau build/test được tính trực
tiếp từ file; tất cả đều không đổi:

| Database | Trước | Sau | Trạng thái |
|---|---|---|---|
| `App.db` | `EF50A2AC3251C36FA75786C350F2958C16C923105B8C6492A0C2C5FB424167DF` | `EF50A2AC3251C36FA75786C350F2958C16C923105B8C6492A0C2C5FB424167DF` | PASS |
| `App_Test.db` | `6D19AEC94D4263ADDA92D109E1D89DF183590CDED4C3E085EAA7D74D46ECEF61` | `6D19AEC94D4263ADDA92D109E1D89DF183590CDED4C3E085EAA7D74D46ECEF61` | PASS |
| `App_E2E_Test.db` | `E75E1395BCDD8ED77D8069A19D64517C9FCC4E2BFE977C9064A4F7FBBB14EE75` | `E75E1395BCDD8ED77D8069A19D64517C9FCC4E2BFE977C9064A4F7FBBB14EE75` | PASS |
| `App_Before_2_2_2.db` | `52AAD9F13717FDF8D5722CBD810E8F567F02A745F38C66BCE6A61041F5750B0CC` | `52AAD9F13717FDF8D5722CBD810E8F567F02A745F38C66BCE6A61041F5750B0CC` | NEED REVIEW |
| `App_Before_2_2_5.db` | `52AAD9F13717FDF8D5722CBD810E8F567F02A745F38C66BCE6A61041F5750B0CC` | `52AAD9F13717FDF8D5722CBD810E8F567F02A745F38C66BCE6A61041F5750B0CC` | NEED REVIEW |

Hai backup có hash hiện tại hợp lệ về độ dài; tuy nhiên baseline lịch sử được báo
có sai định dạng, nên không suy đoán hoặc tuyên bố đã xác minh được baseline.

## 9. Git status trước/sau

- **Trước E.3:** trạng thái Git ghi nhận ở E.1/E.2 đã được giữ nguyên; trong đó
  có thay đổi staged và unstaged từ trước, bao gồm `App.db` (`MM`),
  `Program.cs` (`MM`), `Data/IdentitySeedData.cs` (`AM`), `appsettings.json`
  (`MM`) và `README.md` (`MM`).
- **Sau E.7:** các trạng thái trên vẫn còn; `appsettings.Development.json` và
  `publish/appsettings.json` có thay đổi working-tree; các policy, test/config
  mới và báo cáo này xuất hiện trong nhóm file chưa được stage.
- Không chạy `git add`, `commit`, `push`, `reset`, `clean` hoặc `checkout`.
  Index/staged changes có sẵn được giữ nguyên. `App.db` vẫn có trạng thái Git
  thay đổi từ trước nhưng SHA-256 không đổi trong giai đoạn này.

## 10. Vấn đề/rủi ro còn lại và đề xuất trước phát hành

1. **BLOCKED – Production:** cần domain thật, AllowedHosts, HTTPS PublicOrigin,
   SQLite connection string tuyệt đối được cấp bởi môi trường triển khai và
   database Production đã được provision. Không deploy trước khi hoàn tất.
2. **NOT RUN – E2E:** chạy lại Playwright trong môi trường được phê duyệt; xác
   nhận fixture mới chỉ tác động `App_E2E_Test.db` và so sánh hash trước/sau.
3. **NEED REVIEW – Backup baseline:** xin baseline SHA-256 đúng từ nguồn đáng
   tin cậy; không sửa/đoán giá trị lịch sử.
4. **NEED REVIEW – Git:** xem riêng staged và unstaged diff trước khi commit.
   `App.db` đang được Git theo dõi và có thay đổi tồn tại từ trước; bảo đảm không
   đưa database cá nhân lên commit.
5. **NEED REVIEW – Publish artifact:** `publish/appsettings.json` vẫn là file
   cấu hình được theo dõi; cập nhật host chỉ sau khi domain thật được xác nhận.
6. Không có migration nào được tạo/chạy; nếu thay đổi schema cần thiết trong
   tương lai, lập phương án riêng và chờ phê duyệt trước khi áp dụng.

## 11. Danh sách xử lý trong Giai đoạn E

- Thay guard đường dẫn cứng bằng policy theo Development/Testing/E2E/Production.
- Bắt buộc file SQLite hiện hữu, chuẩn hóa đường dẫn, ép `Mode=ReadWrite`, chặn
  nhầm database giữa môi trường và chặn Production fallback.
- Chỉ chạy Seeder khi Development và được bật tường minh; loại bỏ xác nhận email
  và gán Admin role tự động cho account hiện hữu.
- Cập nhật E2E fixture để tạo identities/roles/claims trong database E2E riêng.
- Bổ sung kiểm thử policy môi trường, Production config, default Seeder-off và
  không sửa account Admin hiện hữu.
- Cập nhật local configuration, README và AllowedHosts trong publish artifact.
- Không xử lý: kiểm tra/chỉnh sửa dữ liệu thật, chạy Seeder trên `App.db`, chạy
  E2E, chạy migration hoặc xác nhận Production.

## 12. Kết luận cuối cùng

Các thay đổi cấu hình và kiểm thử của Giai đoạn E đã hoàn tất, build thành công,
51/51 xUnit PASS, package audit không ghi nhận lỗ hổng và năm database không
thay đổi hash. Đây **không phải** kết luận toàn hệ thống hoặc Production PASS:
E2E chưa chạy, ứng dụng không được khởi động, backup baseline chưa xác minh và
Production chưa có domain/cấu hình triển khai.
