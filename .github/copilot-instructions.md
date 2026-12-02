# Quy tắc Copilot cho DemoMVC

- Dự án dùng ASP.NET Core MVC .NET 10, EF Core/SQLite, Identity và Razor.
- Với yêu cầu sửa mã trong kho này, dùng skill `demomvc` để tìm đúng tệp; chỉ
  đọc bản đồ, tài liệu và mã nguồn liên quan trực tiếp, không đọc toàn bộ kho
  mã hoặc toàn bộ tài liệu.
- Với yêu cầu thiết kế hoặc sửa giao diện, dùng thêm skill `ui-ux-pro-max`;
  không nạp skill này cho công việc thuần backend.
- Quy tắc theo loại tệp nằm trong `.github/instructions/`; chỉ áp dụng quy tắc
  tương ứng với tệp đang sửa, không cần mở tất cả quy tắc.
- Chỉ sửa phần cần thiết; giữ quy ước và các thay đổi có sẵn, không tái cấu trúc
  ngoài phạm vi yêu cầu.
- Không sửa/xóa `App.db`, `App_Test.db`, bản sao lưu hay thông tin bí mật; không
  chạy seeder/migration hoặc E2E có ghi cơ sở dữ liệu nếu chưa được yêu cầu rõ.
- Chạy kiểm tra phù hợp ở phạm vi nhỏ nhất và báo đúng kết quả, kể cả kiểm tra
  chưa chạy.
