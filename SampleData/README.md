# Cơ sở dữ liệu mẫu cục bộ

Các tệp SQLite trong thư mục này được tạo theo EF model hiện tại để trình diễn
và thử giao diện với dữ liệu giả lập. Chúng không được theo dõi trong Git.

| Tệp | Dữ liệu sinh viên | Phạm vi dữ liệu |
| --- | ---: | --- |
| `App_Demo_Small.db` | 24 | 12 khoa; năm nhập học 2018–2026; thông tin địa chỉ có trường hợp để trống. |
| `App_Demo_Diverse.db` | 120 | 12 khoa; năm nhập học 2018–2026; đa dạng mã hệ đào tạo, mã ngành, địa chỉ và email. |

Cả hai DB có các vai trò `Admin`, `Manager`, `User`, quyền mặc định cho
`Manager`, và hai tài khoản:

- `demo-admin` — vai trò Admin, không khai báo email.
- `demo-user` — vai trò User, có email giả lập chưa xác nhận.

Đăng nhập vẫn hoạt động mà không cần xác nhận email. Mật khẩu ngẫu nhiên được
cung cấp riêng trong phiên tạo dữ liệu; không ghi mật khẩu vào tài liệu này.

Các DB này độc lập với `App.db`, `App_Test.db`, `App_E2E_Test.db` và các bản sao
lưu. Chính sách Development hiện vẫn chỉ dùng `App.db`; các DB mẫu không được
ứng dụng tự chọn khi khởi động.
