# Vận hành và dữ liệu

Dành cho người cài đặt, bảo trì và phát hành TheCafePOS.

## Lưu trữ dữ liệu

- Dữ liệu nằm trong file SQLite `%LOCALAPPDATA%\TheCafePOS\cafe.db`, riêng cho từng tài khoản Windows.
- Đặt biến môi trường `THECAFEPOS_DATA_DIR` để dùng thư mục khác.
- Dữ liệu được lưu dưới dạng tài liệu JSON trong bảng `documents`. Đơn hàng, kho và ca được ghi trong cùng một giao dịch; nếu ghi thất bại, trạng thái trong bộ nhớ được khôi phục.
- Đơn đã thanh toán giữ bản sao các dòng món. Thanh toán lặp cùng mã đơn không trừ kho lần nữa.
- Dữ liệu mẫu chỉ được tạo khi chưa có dữ liệu cửa hàng. Nếu không đọc được dữ liệu, ứng dụng báo lỗi thay vì ghi đè.
- Mọi mốc thời gian nghiệp vụ dùng giờ Việt Nam (`CafeClock`), không phụ thuộc múi giờ của Windows. Riêng sao lưu dùng giờ của máy.
- Mỗi phiên Windows chỉ chạy một tiến trình ứng dụng. Không dùng chung file dữ liệu giữa nhiều phiên hoặc nhiều máy.
- Không đưa cơ sở dữ liệu thật vào Git.

Cách lưu này phù hợp quy mô một máy. Khi lượng dữ liệu lớn, cần tách bảng và thêm chỉ mục.

## Sao lưu

Ứng dụng tự sao lưu mỗi ngày khi mở và sau mỗi lần chốt ca vào thư mục `Backups` cạnh `cafe.db`, giữ 14 bản gần nhất. Xem trạng thái ở **Quản trị → Cài đặt → Sao lưu**.

### Sao lưu lên Supabase (tùy chọn)

Bản sao ngoài máy giúp giữ dữ liệu khi máy hỏng hoặc mất. Khi mất mạng, bản sao lưu chờ trong hàng đợi và được tải lên lần sau; việc bán hàng không bị ảnh hưởng.

1. Trong Supabase Dashboard, mở SQL Editor và chạy [supabase-backup.sql](supabase-backup.sql) để tạo bucket riêng tư `backups` chỉ cho phép tải lên.
2. Chạy lệnh sau trong PowerShell trên máy bán hàng, rồi mở lại ứng dụng:

   ```powershell
   setx THECAFEPOS_SUPABASE_URL "https://<project>.supabase.co"
   setx THECAFEPOS_SUPABASE_KEY "<publishable key>"
   ```

> Chỉ dùng **publishable (anon) key**. Ứng dụng từ chối secret/service_role key vì khóa đó đọc và xóa được mọi bản sao lưu.

Supabase chỉ giữ bản sao lưu, không đồng bộ dữ liệu giữa các máy.

## Khôi phục

1. Lấy file `.db` từ thư mục `Backups` hoặc tải từ Supabase Storage.
2. Vào **Quản trị → Cài đặt → Sao lưu → Khôi phục từ bản sao lưu…** và chọn file.
3. Mở lại ứng dụng sau khi nó tự đóng.

Dữ liệu hiện tại được giữ thành một bản sao lưu trước khi thay. Các đơn phát sinh sau thời điểm của bản được khôi phục sẽ không còn trong dữ liệu đang dùng.

## Bảo mật

- Mật khẩu được băm bằng PBKDF2-SHA256 với salt riêng cho từng tài khoản.
- Phiên giữ đăng nhập được mã hóa bằng Windows DPAPI và không chứa mật khẩu. Đăng xuất, đổi mật khẩu hoặc khóa tài khoản làm phiên cũ hết hiệu lực.
- Nhật ký phê duyệt lưu người thao tác, người duyệt, hành động và thời gian.
- Phân quyền chỉ có hiệu lực trong ứng dụng. Người có quyền sửa trực tiếp file dữ liệu trên Windows vẫn có thể thay đổi dữ liệu.

## Dịch vụ bên ngoài

| Dịch vụ | Mục đích | Bắt buộc |
|---|---|---|
| `qr.sepay.vn` | Tạo ảnh mã QR; nhận số tài khoản, ngân hàng, số tiền và nội dung chuyển khoản | Khi nhận chuyển khoản bằng QR |
| `my.sepay.vn` | Tự đối chiếu giao dịch bằng API Token | Không |
| Supabase Storage | Giữ bản sao lưu ngoài máy | Không |

## Đóng gói và phát hành

```powershell
powershell -File scripts/publish-release.ps1 -Version 1.2.3
```

Script chạy kiểm thử hồi quy, unit và hệ thống, rồi tạo `artifacts/release/TheCafePOS-v1.2.3-win-x64.zip`. Bản này chạy độc lập, không cần cài .NET. Nếu có kiểm thử lỗi, script dừng và không tạo file zip.

Để phát hành trên GitHub, đẩy tag phiên bản:

```powershell
git tag v1.2.3
git push origin v1.2.3
```

File exe chưa được ký số. Cách ký và xử lý khi Windows chặn ứng dụng có trong [Chẩn đoán Smart App Control](app-control-diagnosis.md).
