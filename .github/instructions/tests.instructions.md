---
applyTo: "DemoMVC.Tests/**/*.cs,DemoMVC.E2E.Tests/**/*.cs"
---

# Quy tắc kiểm thử

- Kiểm thử đơn vị trong `DemoMVC.Tests/` ưu tiên SQLite trong bộ nhớ/bộ dựng dữ
  liệu cô lập; không khởi động ứng dụng chính hoặc truy cập `App.db`, `App_Test.db`.
- Kiểm thử E2E trong `DemoMVC.E2E.Tests/` chỉ dùng `App_E2E_Test.db`; không ghi
  đè cơ sở dữ liệu đã tồn tại.
- Tạo kiểm thử có thể chạy lặp lại, giải phóng tài nguyên đã tạo và không phụ
  thuộc SMTP, tài khoản thật, thông tin bí mật hoặc dịch vụ bên ngoài.
- Ưu tiên dự án kiểm thử và trường hợp kiểm thử nhỏ nhất phù hợp; không chạy E2E
  nếu chưa được yêu cầu hoặc phê duyệt rõ ràng.
- Khi kiểm thử cơ sở dữ liệu/cấu hình, xác nhận cả hành vi an toàn: không tự tạo,
  không chuyển dự phòng sang nguồn khác và không ghi ngoài phạm vi cho phép.
