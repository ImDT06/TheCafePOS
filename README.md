# TheCafePOS

[![Tests](https://github.com/ImDT06/TheCafePOS/actions/workflows/tests.yml/badge.svg?branch=main)](https://github.com/ImDT06/TheCafePOS/actions/workflows/tests.yml)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)
![Windows x64](https://img.shields.io/badge/Windows-x64-0078D4)

Phần mềm bán hàng cho quán cà phê một quầy, chạy trên Windows. Bao gồm gọi món, thanh toán, pha chế, quản lý ca, kho bao bì và báo cáo. Dữ liệu lưu ngay trên máy nên quán vẫn bán được khi mất mạng.

![Màn hình bán hàng](docs/images/ban-hang.png)

| Tùy chỉnh món | Báo cáo |
|---|---|
| ![Chọn size, đường, đá và topping](docs/images/tuy-chinh-mon.png) | ![Tổng quan doanh thu](docs/images/bao-cao.png) |

## Tính năng

- **Bán hàng:** chọn size, đường, đá, topping và ghi chú cho từng món; giữ đơn, tách hóa đơn; bán tại quầy hoặc qua kênh giao hàng.
- **Thanh toán:** tiền mặt, chuyển khoản bằng mã QR hoặc kết hợp cả hai; tự đối chiếu giao dịch qua SePay nếu đã cấu hình; in hóa đơn khổ 80 mm.
- **Pha chế:** hàng chờ theo thứ tự thanh toán, theo dõi số ly đã làm và đã giao.
- **Ca làm việc:** mở ca, chốt ca mù, hoàn tiền, hủy đơn và thu/chi có chủ quán duyệt.
- **Kho bao bì:** nhập kho, kiểm kê, điều chỉnh, ghi hao hụt; tự trừ kho theo đơn mang đi.
- **Khuyến mãi và thành viên:** giờ vàng, mua X tặng Y, combo giá cố định và tích ly đổi ưu đãi.
- **Báo cáo:** doanh thu, món bán chạy, ca đã đóng, hoàn tiền, thu/chi; xuất Excel.
- **An toàn dữ liệu:** phân quyền chủ quán và nhân viên, tự khóa máy, sao lưu hằng ngày trên máy và lên Supabase (tùy chọn).

## Cài đặt

Dành cho máy bán hàng. Không cần cài .NET.

1. Tải file `TheCafePOS-vX.Y.Z-win-x64.zip` từ trang [Releases](https://github.com/ImDT06/TheCafePOS/releases).
2. Giải nén toàn bộ vào một thư mục. `TheCafePOS_WPF.exe` và thư mục `Images\` phải nằm cạnh nhau.
3. Chạy `TheCafePOS_WPF.exe`, rồi đặt tên đăng nhập và mật khẩu chủ quán. Ứng dụng không có mật khẩu mặc định.

File exe chưa ký số nên Windows SmartScreen có thể cảnh báo ở lần chạy đầu: chọn **More info → Run anyway**.

Để cập nhật, đóng ứng dụng và giải nén bản mới đè lên thư mục cũ. Dữ liệu quán nằm ở thư mục riêng nên được giữ nguyên.

Các bước bán hàng và quản lý có trong [Hướng dẫn sử dụng](docs/user-guide.md).

## Phát triển

Yêu cầu Windows và [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
git clone https://github.com/ImDT06/TheCafePOS.git
cd TheCafePOS
dotnet build TheCafePOS_WPF/TheCafePOS_WPF.slnx -c Release
dotnet run --project TheCafePOS_WPF/TheCafePOS_WPF/TheCafePOS_WPF.csproj -c Release
```

Để không đụng dữ liệu thật khi phát triển, đặt biến môi trường `THECAFEPOS_DATA_DIR` trỏ tới một thư mục riêng trước khi chạy.

**Công nghệ:** WPF, Material Design in XAML, SQLite, Microsoft.Extensions.DependencyInjection, NUnit.

### Cấu trúc thư mục

```text
TheCafePOS_WPF/
├── TheCafePOS_WPF/              Ứng dụng WPF
│   ├── Core/                    Tiện ích và thành phần giao diện dùng chung
│   ├── Models/                  Đơn hàng, món, ca, kho, thành viên
│   ├── Services/                Nghiệp vụ, lưu trữ, thanh toán, sao lưu
│   ├── ViewModels/              Trạng thái màn hình bán hàng
│   ├── Views/                   Hộp thoại và cửa sổ quản lý
│   ├── Themes/                  Màu sắc và style
│   └── Assets/                  Thực đơn, icon, ảnh đăng nhập
├── TheCafePOS.UnitTests/
├── TheCafePOS.RegressionTests/
└── TheCafePOS.SystemTests/
Images/                          Ảnh sản phẩm, đóng gói cùng ứng dụng
docs/                            Tài liệu
scripts/                         Kiểm thử, đóng gói, cập nhật thực đơn
```

### Kiểm thử

| Lệnh | Phạm vi |
|---|---|
| `powershell -File scripts/test-unit.ps1` | Unit test, có đo độ bao phủ |
| `powershell -File scripts/test-regressions.ps1` | Hồi quy nghiệp vụ |
| `powershell -File scripts/test-system.ps1` | Kiểm thử hệ thống theo ca sử dụng |
| `powershell -File scripts/test-ui.ps1` | Kiểm tra nhanh giao diện, có chụp ảnh |

Các bộ kiểm thử dùng cơ sở dữ liệu riêng, không đụng dữ liệu của quán. GitHub Actions chạy cả bốn bộ cho mọi pull request và mỗi lần đẩy lên `dev` hoặc `main`.

Nếu Windows chặn file vừa build với lỗi `0x800711C7`, xem [Chẩn đoán Smart App Control](docs/app-control-diagnosis.md).

### Phát hành

Đẩy tag `vX.Y.Z` lên GitHub. Workflow **Release** sẽ chạy kiểm thử, đóng gói và tạo bản phát hành kèm file zip. Cách đóng gói trên máy có trong [Vận hành và dữ liệu](docs/operations.md#đóng-gói-và-phát-hành).

## Giới hạn hiện tại

- Chỉ hỗ trợ một máy bán hàng; chưa đồng bộ nhiều máy hoặc nhiều chi nhánh.
- Tạo mã QR và đối chiếu SePay cần có mạng.
- Tem ly mới được tạo và ghi nhật ký, chưa gửi tới máy in tem.
- Hoàn tiền theo số tiền của đơn, chưa theo từng món.
- Báo cáo chưa tính giá vốn và lợi nhuận.
- Chưa kiểm tra trên màn hình cảm ứng thật và mọi mức DPI.

## Tài liệu

- [Hướng dẫn sử dụng](docs/user-guide.md): bán hàng, ca, kho, báo cáo, tài khoản và phân quyền.
- [Vận hành và dữ liệu](docs/operations.md): lưu trữ, sao lưu, khôi phục, bảo mật và phát hành.
- [Kế hoạch kiểm thử cốt lõi](docs/core-testing-plan.md): yêu cầu và ma trận kiểm thử.
- [Nguồn thực đơn](TheCafePOS_WPF/TheCafePOS_WPF/Assets/Menu/README.md): nguồn món, giá và ảnh.

## Ghi nhận nguồn

Thực đơn mẫu và phần lớn ảnh sản phẩm lấy từ menu công khai của The Coffee House. Tên thương hiệu và hình ảnh thuộc về chủ sở hữu tương ứng.
