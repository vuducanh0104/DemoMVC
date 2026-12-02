---
applyTo: "Data/**/*.cs,Migrations/**/*.cs,Configuration/**/*.cs,appsettings*.json"
---

# Quy tắc an toàn cơ sở dữ liệu và cấu hình

- SQLite là hệ quản trị cơ sở dữ liệu duy nhất của ứng dụng. Môi trường
  Development dùng `App.db`; kiểm thử đơn vị dùng SQLite trong bộ nhớ; E2E chỉ
  dùng `App_E2E_Test.db`.
- Ứng dụng không được tự tạo cơ sở dữ liệu hoặc chạy migration khi khởi động.
  Không tự chạy seeder/migration; E2E chỉ được tạo dữ liệu theo bộ dựng kiểm thử
  khi có yêu cầu rõ ràng.
- Không xóa/ghi đè `App.db`, `App_Test.db`, bản sao lưu hay cơ sở dữ liệu cá nhân;
  không sửa trực tiếp tệp WAL/SHM. Chỉ E2E được ghi vào `App_E2E_Test.db` khi có
  yêu cầu rõ ràng.
- Không đổi `DatabaseConnectionPolicy` hoặc cách chọn cơ sở dữ liệu nếu yêu cầu
  không nêu rõ; giữ cơ chế báo lỗi ngay khi cấu hình sai và không tự chuyển sang
  cơ sở dữ liệu khác.
- Không đưa chuỗi kết nối chứa bí mật, mật khẩu, token hoặc dữ liệu cá nhân vào
  appsettings/mã nguồn. Dùng User Secrets hoặc biến môi trường theo README.
- Mọi thay đổi cấu trúc dữ liệu phải cập nhật model/migration nhất quán, có kiểm
  thử phù hợp và được phê duyệt trước khi áp dụng migration vào cơ sở dữ liệu.
