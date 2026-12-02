---
name: demomvc
description: Dùng khi cần sửa mã trong dự án DemoMVC. Giúp tìm đúng tệp MVC, dữ liệu, cấu hình, giao diện và kiểm thử; tuân theo quy ước dự án và chỉ đọc những tệp cần thiết cho yêu cầu.
---

# Kỹ năng làm việc với dự án DemoMVC

Dùng kỹ năng này để tìm đúng vị trí cần làm việc mà không nạp toàn bộ mã nguồn
hoặc mọi tài liệu của dự án vào ngữ cảnh.

## Quy trình tiết kiệm ngữ cảnh

1. Phân loại yêu cầu theo bản đồ vị trí bên dưới. Chỉ đọc các tệp đúng phạm vi
   và phần phụ thuộc trực tiếp; dùng tìm kiếm ký hiệu hoặc tìm kiếm hẹp theo tên
   tệp/nội dung để xác định nơi được gọi.
2. Tìm các kiểm thử liên quan đến hành vi cần sửa và áp dụng quy tắc tự gắn với
   những tệp đó. Không mở tất cả quy tắc, báo cáo hay toàn bộ hướng dẫn phát triển
   nếu chưa cần.
3. Chỉ mở [Hướng dẫn phát triển](../../../docs/DEVELOPMENT_GUIDE.md) khi cần
   quyết định về cấu trúc thư mục/lớp hoặc cần làm rõ môi trường và cơ sở dữ liệu.
   Chỉ mở [README](../../../README.md) để xem cách thiết lập hoặc lệnh kiểm thử/chạy.
4. Thực hiện thay đổi nhỏ nhất đáp ứng yêu cầu. Giữ nguyên phần việc không liên
   quan, tên và cách làm hiện có. Không quét/đọc các thư mục ngoài phạm vi.
5. Chạy kiểm tra phù hợp ở phạm vi nhỏ nhất và báo chính xác kết quả. Không nói
   kiểm tra đạt nếu chưa thực sự chạy.

## Bản đồ vị trí tệp

| Khu vực yêu cầu | Bắt đầu tại | Kiểm tra thêm khi liên quan |
| --- | --- | --- |
| Trang/quản lý sinh viên hoặc khoa | `Controllers/StudentController.cs`, `Controllers/DepartmentController.cs` | `Views/Student/` hoặc `Views/Department/` tương ứng, model/viewmodel liên quan, `DemoMVC.Tests/StudentDepartmentTests.cs` |
| Dashboard, báo cáo, phân tích/tổng hợp | `Controllers/HomeController.cs`, `ViewModels/HomeDashboardViewModel.cs`, `Views/Home/Index.cshtml` | Quyền đọc trong `Authorization/`, kiểm thử dashboard, truy vấn EF và khả năng tiếp cận biểu đồ |
| Đợt thi/cuộc thi, lịch, đăng ký, kết quả | `Controllers/AssessmentController.cs`, `Models/DepartmentAssessment.cs` | `ViewModels/AssessmentViewModels.cs`, `Views/Assessment/`, `Data/ApplicationDbcontext.cs`, `DemoMVC.Tests/AssessmentTests.cs` |
| Tài khoản, đăng nhập, đăng ký, mật khẩu | `Controllers/AccountController.cs`, `ViewModels/AccountViewModels.cs` | `Views/Account/`, `DemoMVC.Tests/AccountTests.cs` |
| Người dùng, vai trò, quyền | `Controllers/UserManagementController.cs`, `Controllers/RoleManagementController.cs`, `Authorization/` | `Data/IdentitySeedData.cs`, view liên quan và `DemoMVC.Tests/IdentityPermissionTests.cs` |
| Nhập Excel sinh viên | `Controllers/StudentImportController.cs`, `Services/StudentImportPreviewStore.cs`, `ViewModels/StudentImportViewModels.cs` | `Views/StudentImport/`, `DemoMVC.Tests/StudentImportTests.cs` |
| Lưu trữ dữ liệu hoặc cấu trúc bảng | `Data/ApplicationDbcontext.cs`, `Configuration/DatabaseConnectionPolicy.cs` | `Models/`, `Migrations/` liên quan, `DemoMVC.Tests/DatabaseSafetyTests.cs` |
| Email hoặc liên kết xác thực | `Services/`, `Configuration/EmailSettings.cs`, `Configuration/AuthenticationLinkSettings.cs` | `Program.cs`, controller tài khoản và kiểm thử liên quan |
| Giao diện dùng chung, kiểu hiển thị, xử lý phía trình duyệt | `Views/Shared/`, `wwwroot/css/`, `wwwroot/js/` | Controller/view cụ thể phụ trách hành vi; dùng thêm skill `ui-ux-pro-max` cho yêu cầu thiết kế/UX |
| Hành vi kiểm thử đơn vị | `DemoMVC.Tests/` | Chỉ mã nguồn và bộ dựng dữ liệu kiểm thử liên quan |
| Hành vi trình duyệt/E2E | `DemoMVC.E2E.Tests/` | Luồng ứng dụng tương ứng; đọc quy tắc cơ sở dữ liệu E2E trước khi chạy |
| Khởi động/cấu hình ứng dụng | `Program.cs`, `Configuration/` | Chỉ phần thiết lập/chính sách môi trường có liên quan |

Đây là các điểm bắt đầu, không phải danh sách yêu cầu phải đọc hết. Chỉ lần theo
chuỗi phụ thuộc cần thiết cho yêu cầu.

## Bối cảnh miền dữ liệu và hướng mở rộng

Phân biệt rõ dữ liệu đang có với ý tưởng tương lai; không viết tài liệu hoặc mã
như thể đề xuất dưới đây đã được triển khai.

- `Student` hiện dùng `StudentCode` làm khóa chính; có họ tên, email, địa chỉ,
  năm nhập học, mã hệ đào tạo, mã ngành và `DepartmentCode`. Mã sinh viên được
  tạo theo `YY + TrainingSystemCode + MajorCode + số thứ tự 4 chữ số`. Năm
  nhập học, mã hệ và mã ngành không được sửa sau khi cấp mã.
- `Department` hiện có mã, tên và tập sinh viên. Sinh viên tham chiếu khoa qua
  khóa ngoại `DepartmentCode`; xóa khoa đang được sử dụng bị chặn.
- EF Core/SQLite là lớp lưu trữ; `ApplicationDbcontext` kế thừa Identity
  context. Không nhầm khoa với ngành học hoặc chương trình đào tạo.
- Dashboard hiện hỗ trợ lọc số liệu theo năm nhập học và khoa; tổng hợp sinh
  viên theo tối đa 5 năm gần nhất, khoa, mã ngành và hệ đào tạo. Tổng số khoa
  vẫn là tổng danh mục. Chỉ tài khoản có quyền `Students.Read` mới nhận số liệu
  sinh viên; bộ lọc khoa chỉ được áp dụng khi có `Departments.Read`.
- Nhập Excel hiện là luồng nhập sinh viên có xem trước và xác nhận; không mặc
  định nó là cơ chế đồng bộ/xóa dữ liệu hoặc thay thế CRUD.

### Nghiệp vụ thi và cuộc thi theo khoa đã triển khai

- `DepartmentAssessment` lưu một đợt giữa kỳ/cuối kỳ/cuộc thi hoặc đợt thi
  lại/nâng điểm; gồm khoa, đối tượng `AdmissionYear` tùy chọn, lịch thi, cửa sổ
  đăng ký, tính bắt buộc, điểm tối đa/ngưỡng đạt, chính sách chọn điểm và liên
  kết tùy chọn về đợt gốc. Đợt đã công bố không cho sửa cấu hình; cần tạo đợt
  mới nếu phải điều chỉnh lịch/chính sách.
- `AssessmentRequirement` là snapshot sinh viên thuộc đối tượng bắt buộc tại
  thời điểm công bố. Chỉ đợt bắt buộc được công bố sau khi có ít nhất một sinh
  viên phù hợp. Hủy đăng ký không xóa nghĩa vụ trong snapshot.
- `AssessmentRegistration` giữ trạng thái đăng ký/hủy theo khóa
  `(AssessmentId, StudentCode)`. Trước khi đăng ký, máy chủ dò thời gian giao
  nhau với các đăng ký đang hoạt động; người dùng phải xác nhận rõ ràng mới
  được tiếp tục khi có xung đột.
- `AssessmentAttempt` lưu trạng thái có điểm/vắng/miễn và người/thời điểm cập
  nhật; một sinh viên có tối đa một kết quả hiện tại cho mỗi đợt. Sửa kết quả
  cập nhật bản ghi hiện tại, không tạo lịch sử hiệu chỉnh bất biến. Mỗi lần thi
  lại/nâng điểm là một `DepartmentAssessment` mới liên kết trực tiếp với đợt
  gốc, nên lịch sử giữa các đợt vẫn được giữ. Đợt liên kết dùng cùng thang điểm,
  ngưỡng đạt và chính sách tổng hợp như đợt gốc để so sánh điểm có ý nghĩa.
- Báo cáo của đợt gốc và các đợt liên kết tổng hợp theo `HighestScore` hoặc
  `LatestAttempt`; trạng thái dự thi (đăng ký, vắng, miễn) tách riêng với kết
  quả đạt/chưa đạt. Không tính GPA, điểm học phần hay tín chỉ vì dự án chưa có
  mô hình môn học/học phần.
- `ApplicationUser.StudentCode` là liên kết tùy chọn, duy nhất tới `Student`.
  Chỉ Admin liên kết/gỡ liên kết qua quản lý người dùng; không tự ghép theo
  email chưa được xác minh. Migration không backfill liên kết tài khoản cũ.
  Xóa sinh viên có liên kết tài khoản/đăng ký/yêu cầu/kết quả thi và xóa khoa
  có đợt thi bị chặn, để không làm mất lịch sử nghiệp vụ.
- Quyền mới: `Assessments.Read`, `Assessments.Register`,
  `Assessments.Manage`, `Assessments.Results`. Seeder cấp quyền đọc/đăng ký cho
  role `User`, quyền quản trị/nhập kết quả cho `Manager`; `Admin` tiếp tục có
  toàn quyền. Đây là quyền toàn cục, chưa có phân vùng quản trị theo khoa.

#### Cơ sở nghiệp vụ và giới hạn

- Tham khảo [Thông tư 08/2021/TT-BGDĐT trên Cổng Thông tin điện tử Chính phủ](https://vanban.chinhphu.vn/default.aspx?pageid=27160&docid=203159)
  và [MoodleDocs: Quiz settings](https://docs.moodle.org/405/en/Quiz_settings).
  Thông tư là khung quy chế đào tạo trình độ đại học; cuộc thi riêng của khoa
  không mặc nhiên là học phần/thi học phần. Chính sách cụ thể về điều kiện dự
  thi, vắng/miễn, thi lại, cải thiện điểm và công nhận kết quả phải được xác
  nhận theo quy chế hiện hành của trường/khoa trước khi cấu hình vận hành.
- Ứng dụng hiện hỗ trợ hai chính sách tổng hợp (điểm cao nhất/lần gần nhất);
  chưa có quy tắc lấy trung bình, giới hạn số lần, duyệt kết quả, phân công cán
  bộ theo khoa, nhập bảng điểm hàng loạt hoặc lịch sử kiểm toán chỉnh sửa.
- Khi mở rộng, không biến sự kiện thành `Course`/`Grade` nếu chưa thiết kế
  riêng danh mục học phần, kỳ học, lớp học phần và quy tắc đánh giá.

Khi được yêu cầu mở rộng nghiệp vụ, cân nhắc theo từng giai đoạn và chỉ thêm
thực thể khi có quy trình sử dụng rõ ràng:

1. **Hồ sơ sinh viên:** có thể bổ sung ngày sinh, số điện thoại, trạng thái học
   tập và ngày tạo/cập nhật. Chỉ thu thập trường thật sự cần cho nghiệp vụ; xác
   định tính bắt buộc, định dạng, quyền xem/sửa và chính sách lưu giữ trước khi
   thêm. Không đưa dữ liệu định danh nhạy cảm hoặc sức khỏe vào hệ thống nếu
   chưa có yêu cầu, cơ sở pháp lý và kiểm soát truy cập cụ thể.
2. **Danh mục học thuật:** nếu mã ngành/hệ đào tạo cần quản trị, lọc và kiểm
   tra nhất quán, xem xét danh mục `Major` và `TrainingSystem` với mã duy nhất,
   tên, trạng thái hoạt động và khóa ngoại phù hợp. Lập kế hoạch backfill dữ
   liệu hiện có; không đổi định dạng hay tính bất biến của `StudentCode`.
   Thêm `Cohort`/niên khóa riêng chỉ khi khác biệt nghiệp vụ với `AdmissionYear`
   được xác định.
3. **Vòng đời và lịch sử:** nếu cần lưu chuyển khoa, trạng thái hoặc lịch sử
   theo thời gian, dùng bảng lịch sử có thời điểm hiệu lực và người thực hiện
   thay vì ghi đè mất lịch sử. Có thể bổ sung metadata tạo/cập nhật khi xác định
   rõ ai được ghi và cách xử lý dữ liệu cũ.
4. **Đào tạo và kết quả học tập:** chỉ khi phạm vi bao gồm quản lý môn học/điểm,
   thiết kế riêng các thực thể như `AcademicTerm`, `Course`, `CourseOffering`,
   `Enrollment` và `Grade`, kèm khóa duy nhất, quan hệ và quy tắc sửa/xóa. Không
   lưu GPA hoặc tổng số môn như trường nhập tay nếu có thể tính từ dữ liệu gốc.
5. **Khoa:** có thể xem xét mô tả, thông tin liên hệ hoặc trạng thái hoạt động
   nếu có màn hình/quy trình quản lý tương ứng. Chỉ bổ sung trưởng khoa hoặc
   quan hệ người phụ trách sau khi định nghĩa nguồn dữ liệu, lịch sử bổ nhiệm
   và quyền truy cập.

Đây là danh sách để phân tích yêu cầu, không phải lệnh tạo toàn bộ bảng. Trước
khi đổi schema, xác định thuật ngữ, cardinality, bắt buộc/tùy chọn, tính duy
nhất, vòng đời, dữ liệu cũ, quyền, chỉ mục và cách truy vấn. Ưu tiên khóa ngoại
và ràng buộc DB cho tính toàn vẹn; tránh lưu trùng dữ liệu suy ra. Mọi thay đổi
cần model, cấu hình EF, migration và kiểm thử nhất quán; không tự chạy migration
trên DB.

## Hướng phân tích và tổng hợp

- Định nghĩa từng chỉ số trước khi viết truy vấn: phạm vi sinh viên (mọi hồ sơ
  hay chỉ đang học), kỳ/năm, cách xử lý bản ghi thiếu trạng thái và quy tắc
  tính tỷ lệ. Hiển thị rõ bộ lọc và thời điểm/phạm vi dữ liệu.
- Các lát cắt có thể mở rộng gồm khoa, ngành, hệ đào tạo, khóa/niên khóa, trạng
  thái và kỳ học khi dữ liệu tương ứng đã tồn tại. Không tạo số liệu giả cho
  khoảng thời gian không có bản ghi.
- Tính tổng hợp phía cơ sở dữ liệu bằng projection/GroupBy; chỉ lấy các cột cần
  thiết, dùng `AsNoTracking()` cho truy vấn chỉ đọc và hỗ trợ hủy qua
  `HttpContext.RequestAborted`. Tránh tải toàn bộ hồ sơ hoặc thông tin cá nhân
  để tính các chỉ số.
- Kiểm tra quyền máy chủ cho cả truy vấn và phản hồi; che/không gửi chỉ số nhạy
  cảm cho người không có quyền. Bộ lọc UI hoặc ẩn liên kết không thay thế phân
  quyền.
- Kiểm thử quyền, dữ liệu rỗng, dữ liệu biên, phân nhóm và độ chính xác của
  phép tính. Dùng SQLite trong bộ nhớ theo quy ước; không dùng DB cá nhân để
  kiểm thử.
- Khi thêm báo cáo hoặc xuất dữ liệu, giới hạn phạm vi, quyền, số lượng dòng và
  trường được xuất; không coi dữ liệu dashboard đã tổng hợp là nguồn dữ liệu
  giao dịch.

## Trình tự khi mở rộng tính năng

1. Xác nhận mục tiêu người dùng, trạng thái nghiệp vụ, quy tắc quyền và chỉ số
   mong muốn; tách tính năng hiện có khỏi phần đề xuất.
2. Lần theo controller → model/ViewModel/service → DbContext/migration → view
   → kiểm thử; chỉ mở những tệp liên quan.
3. Chọn thay đổi nhỏ nhất đáp ứng quy trình. Giữ trách nhiệm controller,
   ViewModel, service và entity như hướng dẫn phát triển.
4. Nếu có schema mới, thiết kế migration tương thích dữ liệu cũ và ghi rõ cách
   backfill/rollback; chờ phê duyệt trước khi áp dụng lên DB.
5. Cập nhật view và trải nghiệm theo skill `/ui-ux-pro-max`, giữ MVC/Razor,
   Bootstrap và jQuery/AJAX hiện có.
6. Bổ sung kiểm thử tập trung cho logic mới, quyền, validation và truy vấn;
   chạy đúng lệnh nhỏ nhất cần thiết và báo kết quả thực tế.

## Giới hạn an toàn

- Không xóa, thay thế hoặc dùng `App.db`, `App_Test.db`, bản sao lưu hay tệp
  SQLite cá nhân làm dữ liệu kiểm thử.
- E2E có thể ghi vào `App_E2E_Test.db`; chỉ chạy khi được yêu cầu/phê duyệt rõ
  và không xóa/tạo lại tệp đã tồn tại.
- Không chạy migration, seeder hoặc thao tác khác làm thay đổi cơ sở dữ liệu khi
  chưa được phê duyệt rõ. Không để lộ thông tin bí mật hoặc gửi email thật.
- Không chạy Git add, commit, push, reset, clean hoặc checkout.
- Khi thay đổi hành vi, bổ sung/cập nhật kiểm thử tập trung. Tuân theo các hướng
  dẫn theo phạm vi trong `.github/instructions/`.
