---
applyTo: "Views/**/*.cshtml,wwwroot/**/*.js,wwwroot/**/*.css"
---

# Quy tắc cho Razor và giao diện

- Dùng Razor View để hiển thị; giữ route/action, liên kết dữ liệu model và kiểm
  tra dữ liệu nhất quán với controller/ViewModel hiện có.
- Dùng cơ chế mã hóa đầu ra mặc định của Razor cho dữ liệu động; không dùng
  `Html.Raw` để hiển thị HTML không đáng tin cậy.
- Giữ cách dùng Bootstrap, jQuery/AJAX, modal và kiểm tra biểu mẫu hiện có; không
  thêm thư viện/framework giao diện nếu chưa được yêu cầu.
- Biểu mẫu làm thay đổi dữ liệu phải có bảo vệ chống giả mạo yêu cầu phù hợp; lỗi
  kiểm tra dữ liệu phải hiển thị theo cách hiện có.
- Cập nhật các partial/view liên quan trong cùng luồng; không đặt nghiệp vụ hoặc
  thông tin bí mật trong JavaScript phía trình duyệt.
