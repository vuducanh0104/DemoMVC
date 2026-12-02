---
applyTo: "Controllers/**/*.cs,Models/**/*.cs,ViewModels/**/*.cs,Services/**/*.cs,Authorization/**/*.cs"
---

# Quy tắc cho mã MVC

- Giữ đúng trách nhiệm của từng lớp hiện có: luồng HTTP ở `Controllers/`, thực
  thể/miền nghiệp vụ ở `Models/`, dữ liệu biểu mẫu/giao diện ở `ViewModels/`,
  nghiệp vụ dùng lại ở `Services/`, chính sách/quyền ở `Authorization/`.
- Không đặt nghiệp vụ hoặc truy cập cơ sở dữ liệu trong Razor View; không đưa
  trực tiếp thực thể cơ sở dữ liệu vào biểu mẫu khi dự án đã có ViewModel phù hợp.
- Tuân theo cách tiêm phụ thuộc, xử lý bất đồng bộ, kiểm tra dữ liệu và xử lý lỗi
  đang dùng trong tệp/khu vực tương ứng; không thêm `.Result`/`.Wait()` hoặc
  `catch` rộng để che lỗi.
- Kiểm tra quyền ở phía máy chủ. Khi thêm/thay đổi chức năng cần quyền, cập nhật
  chính sách/quyền và kiểm thử tương ứng; không chỉ ẩn nút trên giao diện.
- Giữ nguyên cách đặt tên và namespace hiện có, kể cả tên tệp/lớp; không đổi tên
  công khai khi sửa lỗi không liên quan.
