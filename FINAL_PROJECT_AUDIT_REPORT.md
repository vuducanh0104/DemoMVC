# DemoMVC – Báo cáo kiểm toán và trạng thái phát hành cuối

**Ngày kiểm tra:** 2026-11-30

**Nền tảng:** ASP.NET Core MVC / .NET 10, EF Core, SQLite, ASP.NET Core Identity
**Kết luận:** **NEED REVIEW** — build và các bộ test thực thi đều đạt, nhưng chưa thể xác nhận phát hành/commit an toàn do `App.db` vẫn được Git theo dõi, worktree có nhiều thay đổi tồn tại từ trước và nhánh local đang chậm hơn `origin/main`.

## 1. Tổng quan

Đã kiểm tra có mục tiêu ứng dụng MVC, xác thực/phân quyền, cấu hình môi trường và database, các project test, báo cáo hiện có, Git status và integrity của database. Không khởi chạy ứng dụng theo cấu hình Development, không chạy Seeder trên `App.db`, không áp dụng migration, không gửi email thật, không đọc User Secrets và không hiển thị giá trị bí mật.

Playwright đã khởi chạy host E2E với cấu hình và database riêng theo fixture hiện có. Fixture đọc `App_Test.db` ở chế độ chỉ đọc; E2E ghi dữ liệu kiểm thử vào `App_E2E_Test.db`, là database duy nhất được phép thay đổi trong lần chạy này.

## 2. Báo cáo cũ và kết quả kiểm thử mới

Các báo cáo `TEST_REPORT.md` và `E2E_TEST_REPORT.md` ghi kết quả lịch sử (26/26, 28/28), không phản ánh số lượng của lần chạy mới nhất. Không sửa nội dung các báo cáo lịch sử; kết quả dưới đây là bằng chứng thực thi mới nhất sau thay đổi test asset.

| Kiểm tra | Kết quả mới nhất | Chi tiết |
|---|---|---|
| Restore | PASS | Các project đã restore; không có dependency mới cần cài |
| Build ứng dụng | PASS | Release, 0 warning, 0 error |
| Build unit test | PASS | Release, 0 warning, 0 error |
| xUnit | PASS | 51 passed, 0 failed, 0 skipped |
| Build E2E | PASS | Test configuration, 0 warning, 0 error |
| Playwright E2E | PASS | 10 passed, 0 failed, 0 skipped |
| Static asset/browser smoke | PASS | Kiểm tra HTTP status, MIME, nội dung `site.css`, style được áp dụng; trang smoke không có lỗi console hoặc request thất bại |
| NuGet vulnerability audit | PASS | Không phát hiện package vulnerable trong các nguồn package hiện có |
| EF pending model changes | PASS | Không có thay đổi model đang chờ migration; không áp dụng migration |
| `git diff --check` | PASS | Cả staged và unstaged diff đều không có lỗi whitespace |

E2E xác nhận các luồng chính như đăng nhập/đăng xuất, truy cập trang theo vai trò, CRUD sinh viên/khoa qua modal, validation/CSRF cơ bản, import Excel và responsive smoke ở các kích thước viewport đã định. Test không đồng nghĩa với kiểm thử đầy đủ mọi luồng của sản phẩm.

## 3. Rà soát bảo mật

### Kết quả có bằng chứng

- Các POST trong những controller đã rà soát có `[ValidateAntiForgeryToken]`; quyền đọc/quản lý được bảo vệ bằng role/policy ở controller/action, không chỉ bằng cách ẩn nút trên giao diện.
- EF Core được sử dụng cho các truy vấn được rà soát; không tìm thấy `FromSql`, `ExecuteSql` hoặc `Html.Raw` trong phạm vi tìm kiếm. Không xác nhận được lỗ hổng SQL injection/XSS trong phần đã xem.
- Import Excel yêu cầu `Students.Manage`, giới hạn file 5 MiB, giới hạn nội dung giải nén/số dòng, kiểm tra workbook, ràng buộc preview theo người dùng và bảo vệ thao tác xác nhận bằng antiforgery.
- Link xác thực/reset dùng `PublicOrigin` cấu hình; không lấy host từ request. Không thấy mật khẩu/SMTP credential dạng literal trong appsettings khi rà soát mẫu cấu hình. User Secrets không được đọc.
- Identity Seeder chỉ được phép chạy trong Development khi `IdentitySeed:Enabled=true`; Production/Testing/E2E không chạy seeder. Admin hiện hữu không bị reset password hoặc tự động nâng role.
- Không có phát hiện lỗi bảo mật ứng dụng mức nghiêm trọng/cao được xác nhận trong phạm vi đã rà soát. Đây không phải penetration test.

### Tình huống chưa được xác minh đầy đủ

- POST/AJAX từ các vai trò không đủ quyền trên toàn bộ endpoint, lockout và luồng quản trị user/role.
- XSS/SQLi payload nâng cao, IDOR/mass assignment, rate limiting, disclosure qua log/exception.
- File Excel malformed/oversized/archive abuse, race condition và rollback khi lỗi giữa batch.
- Tất cả browser workflow chưa có assertion tổng quát cho lỗi mạng/console; assertion không lỗi được áp dụng rõ ràng cho trang static-asset smoke. Các luồng khác chỉ có assertion tại những test tương ứng.

### Rủi ro repository

`App.db` là file được Git theo dõi (`git ls-files` xác nhận), mặc dù `.gitignore` có quy tắc `/App.db` tại dòng 10. Metadata Git cho thấy file được thêm lần đầu ở commit `ca88ab8f169fd0abb5e9f9bd07e239150dbdab34` (`2026-09-24`, “Add SQLite student and employee migrations”); commit này cũng có trong lịch sử `origin/main`. Nội dung database không được mở/đọc/kiểm tra; do đó không thể xác nhận có hay không dữ liệu cá nhân/nhạy cảm. Đây là rủi ro cần chủ dự án rà soát trước khi phát hành hoặc tạo commit mới. Không xóa, sửa, đổi tên, ghi đè hoặc untrack file trong lần kiểm tra này.

| # | Severity | File | Lines | Vulnerability | Confidence |
|---|----------|------|-------|---------------|------------|
| 1 | 🟡 MEDIUM | App.db | N/A (binary) | Database được Git theo dõi; nội dung không được kiểm tra nên khả năng chứa dữ liệu nhạy cảm chưa xác minh | 9/10 |

## 4. Rà soát source code

- Các danh sách sinh viên/khoa/người dùng/vai trò được truy vấn qua `IQueryable`; tìm kiếm, filter, sort/pagination được áp dụng phía database trước khi materialize. Các truy vấn danh sách đã xem dùng `AsNoTracking`; quan hệ sinh viên–khoa được tải có chủ đích bằng `Include`.
- Các action controller được rà soát dùng async EF Core và `HttpContext.RequestAborted` ở các truy vấn chính. Không thấy `.Result`, `.Wait()` hoặc `Task.Run` trong phạm vi tìm kiếm.
- Sinh mã sinh viên sử dụng transaction tuần tự, kiểm tra tiền tố và xử lý xung đột SQLite/constraint; tuy nhiên kiểm thử đồng thời nhiều yêu cầu cấp mã chưa được thực hiện. Không kết luận tính đúng đắn concurrency chỉ từ test tuần tự.
- Không phát hiện N+1 trong truy vấn danh sách đã xem; đây là rà soát source, không phải profiling dưới tải. Việc sinh mã hiện materialize các mã đã có cùng tiền tố để tính sequence; cần đo dưới dữ liệu lớn trước khi xem là vấn đề hiệu năng thực tế.
- Không tái cấu trúc hoặc thay đổi nghiệp vụ trong lần rà soát này.

## 5. Rà soát test project và khả năng tái sử dụng

- `DemoMVC.Tests` dùng SQLite in-memory với connection mở theo vòng đời test; email được thay bằng sink cục bộ.
- `DemoMVC.E2E.Tests` dùng `App_E2E_Test.db`, Playwright/Edge và email sink. Provisioner chỉ tạo bản sao nếu đích chưa tồn tại, kiểm tra nguồn bằng read-only và không ghi vào `App_Test.db`.
- Test database safety mở `App_Test.db` và `App_E2E_Test.db` ở `Mode=ReadOnly`, kiểm tra integrity/foreign keys và hash ổn định trong lúc kiểm tra.
- Hai project và các fixture/helper có thể giữ lại để chạy CI/local; E2E cần môi trường có browser/runtime tương ứng.
- Các báo cáo cũ cần được đối chiếu/cập nhật riêng nếu muốn chúng phản ánh số test mới nhất; báo cáo này ghi kết quả mới nhất mà không sửa báo cáo lịch sử.

## 6. Rà soát repository/GitHub

- `.gitignore` loại trừ `bin/`, `obj/`, `TestResults/` và các database cá nhân theo tên. Không tìm thấy build/test output được Git theo dõi trong các đường dẫn đã kiểm tra.
- Ngoại lệ quan trọng: `App.db` vốn đã được Git theo dõi; quy tắc ignore không tự bỏ theo dõi file đó.
- Trạng thái Git hiện vẫn có nhiều staged, unstaged và untracked files từ trước, bao gồm thay đổi ở `Program.cs`, migrations, README và database. Các trạng thái đó được giữ nguyên.
- Nhánh là `main`, HEAD `30da36e282aed986c3049ea6a2be85c9f65a2061`, local chậm hơn `origin/main` 1 commit: `5e0951f0773c4f3ca342f02e61552d59d761f95d` (“Update README”). Commit remote chỉ thay đổi `README.md`; HEAD là ancestor của `origin/main`, nên đồ thị commit cho phép fast-forward. Tuy nhiên `README.md` đang có cả staged lẫn unstaged changes local, vì vậy không đồng bộ khi worktree còn dirty.
- Không chạy `git add`, `commit`, `push`, `reset`, `clean`, `checkout` hoặc thao tác làm mất trạng thái hiện có. Commit/push hiện **BLOCKED**.

### Danh sách trạng thái Git hiện tại

Các danh sách dưới đây lấy từ `git status --porcelain=v1 --untracked-files=all`; một file có thể xuất hiện ở cả staged và unstaged nếu có thay đổi ở cả index lẫn worktree. Danh sách bao gồm trạng thái tại lúc lập báo cáo, kể cả báo cáo này.

**Staged**

```text
App.db
appsettings.json
Configuration/EmailSettings.cs
Controllers/AccountController.cs
Controllers/DepartmentController.cs
Controllers/RoleManagementController.cs
Controllers/StudentController.cs
Controllers/UserManagementController.cs
Data/ApplicationDbcontext.cs
Data/IdentitySeedData.cs
DemoMVC.csproj
Migrations/20261119072232_AddIdentityAuthentication.cs
Migrations/20261119072232_AddIdentityAuthentication.Designer.cs
Migrations/ApplicationDbcontextModelSnapshot.cs
Models/ApplicationUser.cs
Program.cs
README.md
Services/EmailService.cs
Services/IEmailService.cs
ViewModels/AccountViewModels.cs
Views/Account/AccessDenied.cshtml
Views/Account/ConfirmEmail.cshtml
Views/Account/ForgotPassword.cshtml
Views/Account/ForgotPasswordConfirmation.cshtml
Views/Account/Login.cshtml
Views/Account/Register.cshtml
Views/Account/ResendConfirmationEmail.cshtml
Views/Account/ResetPassword.cshtml
Views/Account/ResetPasswordConfirmation.cshtml
Views/RoleManagement/Index.cshtml
Views/Shared/_Layout.cshtml
Views/UserManagement/Index.cshtml
```

**Unstaged**

```text
.gitignore
App.db
appsettings.Development.json
appsettings.json
Controllers/AccountController.cs
Controllers/DepartmentController.cs
Controllers/RoleManagementController.cs
Controllers/StudentController.cs
Controllers/UserManagementController.cs
Data/ApplicationDbcontext.cs
Data/IdentitySeedData.cs
DemoMVC.csproj
Migrations/ApplicationDbcontextModelSnapshot.cs
Models/Employee.cs
Program.cs
publish/appsettings.json
README.md
Services/EmailService.cs
ViewModels/AccountViewModels.cs
ViewModels/PagedListViewModel.cs
Views/Account/ConfirmEmail.cshtml
Views/Department/Index.cshtml
Views/RoleManagement/Index.cshtml
Views/Shared/_Layout.cshtml
Views/Shared/_Pagination.cshtml
Views/Student/_EditModal.cshtml
Views/Student/Edit.cshtml
Views/Student/Index.cshtml
Views/UserManagement/Index.cshtml
```

**Untracked**

```text
appsettings.Testing.json
Authorization/ApplicationPermissions.cs
Configuration/AuthenticationLinkSettings.cs
Configuration/DatabaseConnectionPolicy.cs
Configuration/IdentitySeedPolicy.cs
Configuration/ProductionConfigurationPolicy.cs
Controllers/StudentImportController.cs
Data/ApplicationDbcontextFactory.cs
DemoMVC.E2E.Tests/CoreE2ETests.cs
DemoMVC.E2E.Tests/DemoMVC.E2E.Tests.csproj
DemoMVC.E2E.Tests/DemoMvcE2EFixture.cs
DemoMVC.E2E.Tests/E2eDatabaseProvisioner.cs
DemoMVC.E2E.Tests/GlobalUsings.cs
DemoMVC.Tests/AccountTests.cs
DemoMVC.Tests/DatabaseSafetyTests.cs
DemoMVC.Tests/DemoMVC.Tests.csproj
DemoMVC.Tests/EnvironmentConfigurationTests.cs
DemoMVC.Tests/GlobalUsings.cs
DemoMVC.Tests/IdentityPermissionTests.cs
DemoMVC.Tests/StudentDepartmentTests.cs
DemoMVC.Tests/StudentImportTests.cs
DemoMVC.Tests/TestDatabase.cs
DemoMVC.Tests/TestEmailSink.cs
DemoMVC.Tests/TestUrlHelper.cs
E2E_TEST_REPORT.md
FINAL_PROJECT_AUDIT_REPORT.md
Migrations/20261130073558_RemoveEmployeeModel.cs
Migrations/20261130073558_RemoveEmployeeModel.Designer.cs
PHASE_C_FINAL_REPORT.md
PHASE_E_FINAL_REPORT.md
Services/E2eEmailSink.cs
Services/StudentImportPreviewStore.cs
TEST_REPORT.md
ViewModels/StudentImportViewModels.cs
Views/Account/ChangePassword.cshtml
Views/Department/_DetailsModal.cshtml
Views/Department/Details.cshtml
Views/Student/_DetailsModal.cshtml
Views/Student/Details.cshtml
Views/StudentImport/Import.cshtml
Views/UserManagement/_DetailsModal.cshtml
Views/UserManagement/Details.cshtml
```

## 7. Kiểm tra database và bảo toàn dữ liệu

Hash được lấy trực tiếp bằng SHA-256; database không được mở ở chế độ ghi cho các kiểm tra integrity. E2E được phép ghi riêng vào `App_E2E_Test.db`.

| Database | SHA-256 lúc bắt đầu | SHA-256 cuối | Kết quả |
|---|---|---|---|
| `App.db` | `EF50A2AC3251C36FA75786C350F2958C16C923105B8C6492A0C2C5FB424167DF` | `EF50A2AC3251C36FA75786C350F2958C16C923105B8C6492A0C2C5FB424167DF` | PASS — không đổi |
| `App_Test.db` | `6D19AEC94D4263ADDA92D109E1D89DF183590CDED4C3E085EAA7D74D46ECEF61` | `6D19AEC94D4263ADDA92D109E1D89DF183590CDED4C3E085EAA7D74D46ECEF61` | PASS — không đổi |
| `App_E2E_Test.db` | `E75E1395BCDD8ED77D8069A19D64517C9FCC4E2BFE977C9064A4F7FBBB14EE75` | `68E3341B56B6666F6D29F499A4EB0418D2DDCDD705A02A64E7A4737A304812E7` | PASS — thay đổi trong E2E được cho phép |
| `App_Before_2_2_2.db` | `52AAD9F13717FDF8D5722CBD810E8F567F02A745F38C66BCE6A61041F5750B0CC` | `52AAD9F13717FDF8D5722CBD810E8F567F02A745F38C66BCE6A61041F5750B0CC` | NEED REVIEW — baseline lịch sử sai định dạng |
| `App_Before_2_2_5.db` | `52AAD9F13717FDF8D5722CBD810E8F567F02A745F38C66BCE6A61041F5750B0CC` | `52AAD9F13717FDF8D5722CBD810E8F567F02A745F38C66BCE6A61041F5750B0CC` | NEED REVIEW — baseline lịch sử sai định dạng |

Các kiểm tra SQLite `integrity_check`/`foreign_key_check` trước và sau E2E đã đạt; unit test database-safety chạy sau lần E2E cuối và xác nhận `App_Test.db` không đổi, E2E database đọc được/đạt integrity và không đổi trong lượt kiểm tra. Không áp dụng migration, không gọi `Migrate`/`EnsureCreated` trên database dạng file. Baseline hash backup chưa thể xác minh; không suy đoán giá trị thay thế.

## 8. Đã xử lý và chưa xử lý

### Đã xử lý trong lần audit này

- Điều chỉnh E2E assertion cho `site.css`: kiểm tra selector thực tế thay vì ngưỡng kích thước không phù hợp.
- Bổ sung assertion cho lỗi console và request thất bại trên trang browser static-asset smoke.
- Build và chạy lại đầy đủ: xUnit 51/51, E2E 10/10.
- Ghi nhận hash cuối, database integrity, Git status và các giới hạn bảo mật trong báo cáo này.

### Chưa xử lý / cần quyết định

1. **NEED REVIEW:** Chủ dự án cần xác nhận nội dung/phạm vi lưu trữ của `App.db` trong Git. Không sửa/xóa/untrack vì database được bảo vệ và trạng thái Git có sẵn cần được giữ nguyên.
2. **BLOCKED:** Không commit/push do worktree dirty (staged/unstaged/untracked), `App.db` tracked và local branch chậm hơn `origin/main`.
3. **BLOCKED:** Production chưa có domain/AllowedHosts/PublicOrigin và connection string được cấp bởi môi trường triển khai; không đủ điều kiện phát hành công khai.
4. **NOT RUN:** Test đầy đủ các POST/AJAX theo vai trò, Excel malformed/abuse, lockout/reset/password change, và kiểm thử concurrency.
5. **NEED REVIEW:** Cần baseline SHA-256 hợp lệ cho hai backup để so sánh lịch sử.
6. Các báo cáo test lịch sử còn ghi số test cũ; cần cập nhật riêng sau khi chủ dự án quyết định quy trình quản lý báo cáo.

## 9. Đề xuất trước khi phát hành

- Xác minh `App.db` có chủ ý nằm trong Git hay không; nếu không, lập thao tác bảo toàn file và lịch sử phù hợp, không trộn với các thay đổi đang staged.
- Review staged và unstaged diff riêng biệt; không tạo commit từ toàn bộ worktree hiện tại.
- Đồng bộ nhánh với `origin/main` sau khi xử lý xung đột README có chủ đích.
- Bổ sung test tích hợp HTTP cho authorization/CSRF và test concurrency/import rollback trên database test cô lập.
- Chỉ xem Production sẵn sàng sau khi domain, AllowedHosts, HTTPS PublicOrigin và database triển khai đã được cấp/cấu hình.

### Kế hoạch Git an toàn cho `App.db` và remote

1. Hiện tại giữ nguyên `.gitignore`; `/App.db` đã có ở dòng 10. Quy tắc này ngăn file chưa được track bị thêm mới, nhưng không gỡ một file đã có trong index/history.
2. Chưa chạy `git rm --cached App.db`: `App.db` đang có staged lẫn unstaged changes. Lệnh đó sẽ thay đổi index và làm mất trạng thái staged hiện có của file, dù file local được giữ lại; cần chủ dự án quyết định cách xử lý trạng thái staged trước.
3. Sau khi chủ dự án duyệt riêng việc thay đổi index, có thể lập thao tác chỉ bỏ `App.db` khỏi index (không xóa file local), xác minh file vẫn tồn tại và `.gitignore` tiếp tục áp dụng. Không được gộp database vào commit.
4. Không thể loại bỏ các blob đã có trong lịch sử chỉ bằng `git rm --cached`; viết lại lịch sử không được đề xuất hoặc thực hiện. Vì file đã xuất hiện trong lịch sử remote, nếu nội dung được xác nhận nhạy cảm thì cần đánh giá quy trình xử lý lịch sử và phạm vi remote riêng với chủ dự án.
5. Đồ thị remote chỉ cần fast-forward một commit, nhưng remote-only commit sửa `README.md`, file đang có staged/unstaged thay đổi local. Trước đồng bộ phải bảo toàn và review riêng các phiên bản README; không merge/rebase/checkout tự động.
6. Chỉ xem xét commit/push sau khi xử lý rủi ro database, review staged/unstaged/untracked riêng và xác nhận commit candidate không chứa `App.db` hoặc dữ liệu nhạy cảm. Không force push.

## 10. Kết luận

**PASS:** Build, 51/51 xUnit, 10/10 Playwright E2E, package audit và whitespace checks. Database được bảo vệ không đổi hash; chỉ `App_E2E_Test.db` thay đổi như được cho phép.

**NEED REVIEW / BLOCKED:** Không kết luận toàn hệ thống hoặc Production PASS. Rủi ro `App.db` đang được theo dõi bởi Git, worktree có thay đổi tồn tại từ trước, nhánh local chậm hơn remote, baseline backup chưa xác minh và một số trường hợp security/functional chưa được thực thi. Không có commit hoặc push nào được thực hiện.
