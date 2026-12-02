# Cấu trúc và quy trình phát triển

## Công nghệ sử dụng

- ASP.NET Core MVC và Razor trên .NET 10.
- EF Core với SQLite; ASP.NET Core Identity và phân quyền theo quyền hạn.
- Bootstrap, jQuery/AJAX; kiểm thử đơn vị bằng xUnit và kiểm thử E2E riêng.

## Cấu trúc thư mục và trách nhiệm

| Thư mục/tệp | Trách nhiệm |
| --- | --- |
| `Controllers/` | Xử lý HTTP, phối hợp kiểm tra dữ liệu, dịch vụ và phản hồi/giao diện. |
| `Models/` | Thực thể và model dùng chung trong ứng dụng. |
| `ViewModels/` | Dữ liệu đầu vào/đầu ra cho giao diện; ưu tiên dùng thay thực thể khi phù hợp. |
| `Services/` | Nghiệp vụ dùng lại và tích hợp như email/nhập dữ liệu. |
| `Data/` | EF `DbContext`, bộ tạo lúc thiết kế và khởi tạo dữ liệu Identity. |
| `Configuration/` | Thiết lập, chính sách chọn cơ sở dữ liệu và cấu hình môi trường. |
| `Authorization/` | Quyền hạn và chính sách/yêu cầu phân quyền. |
| `Views/` | Giao diện Razor theo tên controller; `Shared/` chứa bố cục và thành phần dùng chung. |
| `wwwroot/` | CSS, JavaScript và tài nguyên tĩnh. |
| `Migrations/` | Migration EF Core và ảnh chụp model; mọi thay đổi cần được phê duyệt. |
| `DemoMVC.Tests/` | Kiểm thử đơn vị/tích hợp cô lập, chủ yếu dùng SQLite trong bộ nhớ. |
| `DemoMVC.E2E.Tests/` | Kiểm thử E2E bằng Playwright, chỉ dùng `App_E2E_Test.db`. |
| `.github/` | Quy trình CI/CD, hướng dẫn Copilot, quy tắc theo phạm vi và skill tự nạp khi phù hợp. |
| `docs/` | Tài liệu dự án và quy trình phát triển. |

`DemoMVC/` ở thư mục gốc cũng có `DemoMVC/Views/Home/Lesson.cshtml/Index.cshtml`.
Giữ nguyên cấu trúc này khi thay đổi không liên quan; trước khi di chuyển hoặc
xóa cần kiểm tra tham chiếu và được yêu cầu rõ ràng.

## Quy tắc thêm hoặc sửa chức năng

1. Tìm controller, view, model/viewmodel, service, quyền hạn và kiểm thử hiện có
   cho luồng cần sửa; ưu tiên mở rộng cách làm hiện tại.
2. Đặt tệp mới vào lớp phù hợp ở trên. Chỉ tạo thư mục/lớp mới khi có trách
   nhiệm thực sự mới và yêu cầu cần đến.
3. Với dữ liệu người dùng, kiểm tra dữ liệu ở phía máy chủ, chống giả mạo yêu
   cầu, quyền truy cập và mã hóa đầu ra theo cách hiện hành.
4. Khi thay đổi cấu trúc dữ liệu, cập nhật model và migration nhất quán; không
   tự áp dụng migration vào bất kỳ cơ sở dữ liệu nào.
5. Cập nhật tài liệu khi thay đổi cấu trúc, cách chạy, cấu hình hoặc hành vi công khai.

## Môi trường và cơ sở dữ liệu

| Môi trường | Cơ sở dữ liệu | Quy tắc |
| --- | --- | --- |
| Development | `App.db` | Dùng tệp có sẵn; không tự tạo hoặc chạy migration khi khởi động. |
| Kiểm thử đơn vị | SQLite trong bộ nhớ | Không dùng `App.db` hoặc `App_Test.db`. |
| E2E | `App_E2E_Test.db` | Chỉ chạy khi được yêu cầu; không xóa hoặc tạo lại tệp đã tồn tại. |
| Production | Đường dẫn tuyệt đối từ biến môi trường | Không chuyển dự phòng sang cơ sở dữ liệu Development/Testing; cấu hình Production hiện chưa sẵn sàng triển khai. |

Không xóa/ghi đè `App.db`, `App_Test.db`, cơ sở dữ liệu cá nhân hoặc bản sao lưu;
không bật seeder, gửi email thật hay dùng thông tin xác thực thật nếu chưa được
phê duyệt. E2E có thể ghi dữ liệu kiểm thử vào cơ sở dữ liệu E2E, vì vậy chỉ chạy
khi được yêu cầu rõ ràng. Xem cách cấu hình và chạy trong [`README.md`](../README.md).

## Lệnh kiểm tra thường dùng

Chạy từ thư mục gốc kho mã bằng PowerShell:

```powershell
dotnet build .\DemoMVC.csproj -c Release
dotnet test .\DemoMVC.Tests\DemoMVC.Tests.csproj -c Release
```

E2E là bước riêng và có thể ghi vào cơ sở dữ liệu E2E; chỉ chạy khi được yêu
cầu/phê duyệt. Lệnh đầy đủ nằm trong README. Báo rõ lệnh đã chạy và kết quả;
không xem kết quả build là kết quả kiểm thử hoặc ngược lại.
