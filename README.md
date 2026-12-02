# DemoMVC

Ứng dụng ASP.NET Core MVC trên .NET 10, sử dụng EF Core, SQLite,
ASP.NET Core Identity, Bootstrap, jQuery/AJAX; hỗ trợ quản lý sinh viên/khoa,
phân quyền, phân trang/tìm kiếm và nhập Excel.

## Thi và cuộc thi theo khoa

- Quản trị viên tạo đợt ở trạng thái bản nháp, chọn khoa, loại đợt (giữa kỳ,
  cuối kỳ, cuộc thi, thi lại/nâng điểm), lịch, thời gian đăng ký, đối tượng theo
  năm nhập học, ngưỡng điểm và cách tổng hợp.
- Khi công bố đợt bắt buộc, hệ thống chụp danh sách sinh viên đủ điều kiện tại
  thời điểm đó. Báo cáo giữ nguyên danh sách này để đối chiếu đăng ký, vắng thi,
  miễn thi và điểm đạt/chưa đạt kể cả khi hồ sơ sinh viên thay đổi sau này.
- Tài khoản sinh viên phải được Admin liên kết thủ công với một hồ sơ trong
  **Người dùng → Chi tiết** trước khi tự đăng ký. Lịch thi chồng lấn sẽ hiện
  cảnh báo; sinh viên có thể quay lại điều chỉnh hoặc xác nhận tiếp tục.
- Đợt thi lại/nâng điểm là một đợt mới liên kết với đợt gốc; báo cáo tổng hợp
  chuỗi theo chính sách **điểm cao nhất** hoặc **lần thi gần nhất**. Hiện mỗi
  sinh viên có một kết quả có thể cập nhật cho mỗi đợt; các lần thi khác nhau
  được lưu ở các đợt liên kết riêng. Đợt liên kết giữ cùng thang điểm, ngưỡng
  đạt và chính sách tổng hợp như đợt gốc.
- Quy tắc điểm, đối tượng và thi lại cần được khoa/nhà trường xác nhận theo
  quy chế đang áp dụng; cấu hình trong ứng dụng không tự khẳng định tuân thủ một
  quy chế của mọi cơ sở đào tạo.

Migration nguồn `AddDepartmentAssessments` được tạo nhưng **chưa áp dụng** vào
`App.db` hay bất kỳ cơ sở dữ liệu nào. Chỉ áp dụng migration theo quy trình được
phê duyệt và sau khi sao lưu/đánh giá dữ liệu triển khai.

## Cấu trúc dự án và hướng dẫn AI

- Xem [hướng dẫn phát triển](docs/DEVELOPMENT_GUIDE.md) để biết trách nhiệm của
  từng thư mục, ranh giới cơ sở dữ liệu và quy trình làm việc.
- Copilot tự nạp skill dự án từ
  [`.github/skills/demomvc/SKILL.md`](.github/skills/demomvc/SKILL.md) khi phù
  hợp với yêu cầu sửa mã; có thể gọi trực tiếp bằng `/demomvc`.
- Skill [UI/UX Pro Max](.github/skills/ui-ux-pro-max/SKILL.md) được dùng cho yêu
  cầu thiết kế giao diện/UX; có thể gọi bằng `/ui-ux-pro-max`. Dữ liệu và script
  tra cứu đi kèm được ghi nguồn tại
  [UPSTREAM.md](.github/skills/ui-ux-pro-max/UPSTREAM.md), theo giấy phép MIT.
  Muốn chạy tra cứu cần Python 3.x; không cần cài gói Python bên ngoài.
- Quy tắc ngắn luôn được áp dụng nằm trong `.github/copilot-instructions.md`;
  quy tắc theo từng loại tệp nằm trong `.github/instructions/`. Skill chỉ dẫn
  đến tài liệu chi tiết khi công việc cần.

## Yêu cầu và khôi phục gói

- .NET 10 SDK.
- Tệp SQLite là dữ liệu cục bộ của ứng dụng; dự án không sử dụng SQL Server.

```powershell
dotnet restore
dotnet build .\DemoMVC.csproj -c Release
```

## Cơ sở dữ liệu và môi trường

- **Development:** sử dụng `App.db` có sẵn trong `ContentRootPath` của ứng dụng
  với SQLite `Mode=ReadWrite`. Ứng dụng sẽ báo lỗi nếu thiếu tệp; khi khởi động
  không tự tạo cơ sở dữ liệu hoặc áp dụng migration.
- **Testing:** dùng `App_Test.db` trong thư mục nội dung. Kiểm thử đơn vị chủ yếu
  dùng kết nối SQLite trong bộ nhớ được cô lập, không cần và không ghi vào
  `App_Test.db` hoặc `App.db`.
- **E2E:** chỉ dùng `App_E2E_Test.db`. Fixture E2E tạo cấu trúc kiểm thử từ EF
  model chỉ khi tệp chưa tồn tại, sau đó tạo dữ liệu tài khoản và quyền kiểm thử
  trong tệp này. Fixture không đọc hoặc yêu cầu `App_Test.db`, và không ghi đè
  `App_E2E_Test.db` đã tồn tại.
- **Production:** chưa được cấu hình và chưa sẵn sàng triển khai. Cần biến môi
  trường `ConnectionStrings__DemoMvcDb` trỏ đến đường dẫn SQLite tuyệt đối đã có,
  cùng với `Authentication__PublicOrigin` dùng HTTPS và
  `ASPNETCORE_ALLOWEDHOSTS` không phải máy cục bộ. Ứng dụng không tự chuyển sang
  cơ sở dữ liệu Development, Testing, E2E hoặc bản sao lưu. Hiện chưa có tên miền
  Production được chỉ định.

Không đưa `App.db`, `App_Test.db`, `App_E2E_Test.db`, bản sao lưu hoặc cơ sở dữ
liệu cá nhân vào Git. Ứng dụng không chạy migration khi khởi động thông thường.
Mọi thay đổi cấu trúc dữ liệu trong tương lai phải được xem xét và phê duyệt
riêng trước khi áp dụng migration vào cơ sở dữ liệu.

### Cơ sở dữ liệu mẫu cục bộ

Các DB mẫu nằm trong `SampleData/` và không được đưa vào Git. Tệp được tạo theo
EF model hiện tại, chứa dữ liệu sinh viên/khoa giả lập và tài khoản demo. Xem
[`SampleData/README.md`](SampleData/README.md) để biết số lượng dữ liệu và tên
đăng nhập; mật khẩu được cung cấp riêng khi tạo DB. Các tệp này không thay thế
`App.db` và không tự được ứng dụng chọn khi khởi động.

## Cấu hình và chạy môi trường Development

`AllowedHosts` chỉ cho phép `localhost` và `127.0.0.1`. Cấu hình chạy HTTPS sử
dụng `https://localhost:7056`; trong Development, `Authentication:PublicOrigin`
được đặt cố định thành địa chỉ này và không bao giờ suy ra từ request gửi đến.

Khởi tạo tài khoản Admin bị **tắt theo mặc định**. Cấu hình tài khoản và mật khẩu
khởi tạo bằng User Secrets (hoặc biến môi trường); không lưu thông tin xác thực
trong appsettings hay mã nguồn:

```powershell
dotnet user-secrets set "IdentitySeed:AdminUserName" "<admin-user-name>"
dotnet user-secrets set "IdentitySeed:AdminEmail" "<admin-email>"
dotnet user-secrets set "IdentitySeed:AdminPassword" "<private-strong-password>"
```

Chỉ bật tùy chọn dưới đây khi chủ động khởi tạo tài khoản trên cơ sở dữ liệu
Development cục bộ:

```powershell
dotnet user-secrets set "IdentitySeed:Enabled" "true"
```

Tắt lại bằng lệnh:

```powershell
dotnet user-secrets set "IdentitySeed:Enabled" "false"
```

Seeder chỉ chạy khi môi trường là Development và `IdentitySeed:Enabled` được
đặt rõ ràng thành `true`. Seeder không chạy trong Testing, E2E hoặc Production.
Seeder tạo các vai trò `Admin`, `Manager`, `User` theo cách có thể chạy lặp lại
an toàn; Manager có quyền quản lý và nhập kết quả thi, User có quyền xem đợt
thi/đăng ký. Admin có thể liên kết tài khoản với hồ sơ sinh viên. Tài khoản Admin chỉ được tạo nếu tên
đăng nhập và email cấu hình chưa được sử dụng. Tài khoản có sẵn không bị xác
nhận, nâng quyền hay chỉnh sửa theo cách khác; mật khẩu cũng không bị đặt lại.
Cấu hình tên đăng nhập/email bị xung đột sẽ báo lỗi rõ ràng. Không chạy ứng dụng
với seeder được bật trên cơ sở dữ liệu nếu chưa chủ động và phê duyệt thao tác đó.

Chạy ứng dụng bằng cấu hình HTTPS Development:

```powershell
dotnet run --project .\DemoMVC.csproj --launch-profile https
```

## SMTP và liên kết xác thực

Cấu hình SMTP phải được lưu trong User Secrets hoặc biến môi trường. Ví dụ, thay
từng giá trị mẫu bằng thông tin của nhà cung cấp bạn chọn:

```powershell
dotnet user-secrets set "Email:SmtpServer" "<smtp-host>"
dotnet user-secrets set "Email:Port" "587"
dotnet user-secrets set "Email:SenderEmail" "<sender-address>"
dotnet user-secrets set "Email:UserName" "<smtp-user>"
dotnet user-secrets set "Email:Password" "<private-smtp-password>"
dotnet user-secrets set "Email:EnableSsl" "true"
```

Với HTTPS cục bộ, địa chỉ gốc của liên kết là `https://localhost:7056`. Nếu cấu
hình chạy thay đổi, hãy cập nhật rõ `Authentication:PublicOrigin`. Kiểm thử đơn
vị không gửi email; E2E sử dụng bộ nhận email cục bộ.

## Kiểm thử

Kiểm thử đơn vị:

```powershell
dotnet test .\DemoMVC.Tests\DemoMVC.Tests.csproj -c Release
```

Fixture cơ sở dữ liệu của kiểm thử đơn vị dùng kết nối SQLite trong bộ nhớ. Các
kiểm tra an toàn cơ sở dữ liệu chỉ đọc; kiểm thử không được khởi động ứng dụng
chính hoặc sử dụng `App.db`.

Chỉ build và chạy kiểm thử E2E bằng Playwright riêng khi có chủ đích rõ ràng.
Kiểm thử E2E chỉ ghi vào `App_E2E_Test.db`:

```powershell
dotnet build .\DemoMVC.E2E.Tests\DemoMVC.E2E.Tests.csproj -c Test
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\DemoMVC.E2E.Tests\bin\Test\net10.0\playwright.ps1 install chromium
dotnet test .\DemoMVC.E2E.Tests\DemoMVC.E2E.Tests.csproj -c Test --no-build
```

## Chức năng ứng dụng

- Dashboard tổng hợp sinh viên theo năm nhập học, khoa, mã ngành và hệ đào tạo;
  có thể lọc theo năm/khoa tùy theo quyền đọc được cấp.
- Sinh viên liên kết với khoa qua `DepartmentCode`; không thể xóa khoa đang được
  sử dụng. Mã sinh viên có dạng `YY + mã hệ đào tạo + mã ngành + dãy số bốn chữ số`.
- Danh sách sinh viên và khoa hỗ trợ tìm kiếm, phân trang; có thể lọc sinh viên
  theo khoa. Biểu mẫu CRUD dùng AJAX và kiểm tra dữ liệu trong modal.
- Người dùng có quyền `Students.Manage` có thể tải mẫu Excel, xem trước dữ liệu
  nhập và xác nhận các dòng hợp lệ. Tệp nhập tối đa 5 MB và 5.000 dòng.
- Admin có toàn quyền. Quyền của Manager dựa trên claim; người dùng thông thường
  có vai trò `User`. Email khi đăng ký là tùy chọn và không cần xác nhận trước
  khi đăng nhập.
- Identity yêu cầu mật khẩu dài ít nhất tám ký tự, gồm chữ hoa, chữ thường, chữ
  số và ký tự đặc biệt; năm lần đăng nhập sai liên tiếp sẽ khóa tài khoản 15 phút.
