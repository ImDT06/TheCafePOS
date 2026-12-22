# Hướng dẫn sử dụng

Dành cho chủ quán và nhân viên bán hàng. Phần cài đặt nằm ở [README](../README.md#cài-đặt); sao lưu và khôi phục nằm ở [Vận hành và dữ liệu](operations.md).

- [Bắt đầu](#bắt-đầu)
- [Phím tắt](#phím-tắt)
- [Bán hàng](#bán-hàng)
- [Thanh toán](#thanh-toán)
- [Ca làm việc](#ca-làm-việc)
- [Hoàn tiền, hủy đơn và thu/chi](#hoàn-tiền-hủy-đơn-và-thuchi)
- [Thực đơn](#thực-đơn)
- [Kho bao bì](#kho-bao-bì)
- [Báo cáo](#báo-cáo)
- [Tài khoản và phân quyền](#tài-khoản-và-phân-quyền)

## Bắt đầu

1. Ở lần chạy đầu, đặt tên đăng nhập và mật khẩu chủ quán (tối thiểu 8 ký tự).
2. Vào **Ca & Quản lý → Quản trị** để tạo nhân viên, chỉnh thực đơn và nhập tài khoản nhận chuyển khoản.
3. Chọn **Ca & Quản lý → Mở ca** và nhập tiền mặt đầu ca.
4. Chọn món, thanh toán, rồi **Chốt ca** khi hết ca.

## Phím tắt

| Phím | Thao tác | Phím | Thao tác |
|---|---|---|---|
| F2 | Tìm món | F7 | Giảm giá |
| F3 | Thành viên | F8 | Giữ đơn |
| F4 | Tiền mặt | F9 | Danh sách đơn giữ |
| F5 | Chuyển khoản | F12 | Khóa máy |
| F6 | Pha chế | | |

## Bán hàng

- Chạm món để chọn size, đường, đá, topping và ghi chú (tối đa 300 ký tự). Mỗi loại topping chọn được tối đa 10 phần **trên mỗi ly**; mỗi dòng món từ 1 đến 999 ly.
- Thành tiền = (giá cơ bản + phụ thu size + topping mỗi ly) × số lượng.
- Menu **⋯** trên dòng món dùng để sửa tùy chọn hoặc tách một ly ra sửa riêng. Dòng gốc chỉ giảm sau khi lưu.
- Xóa món có nút **Hoàn tác** trong 6 giây. Xóa cả đơn phải xác nhận.
- Đơn giữ nhớ kênh bán, hình thức phục vụ và khách thành viên; giỏ mới bắt đầu lại từ Tại quầy, Mang đi, chưa gắn khách. Giảm giá tay phải nhập lại.
- Đơn giữ bảo toàn giá và tùy chọn lúc thêm món. Nếu món, size hoặc topping đã ngừng bán hay hết hàng, cần sửa hoặc xóa dòng đó trước khi thanh toán.
- Khi đóng cửa sổ bình thường, giỏ chưa thanh toán tự chuyển thành đơn giữ.
- Ô nhập tiền và số lượng mở được bàn phím số trên màn hình. Hủy bàn phím không thay đổi giá trị cũ.

## Thanh toán

Phải mở ca trước. Ứng dụng kiểm tra món và bao bì trước khi thu tiền và kiểm tra lại khi lưu đơn. Nếu có lỗi, giỏ hàng được giữ nguyên để sửa và thử lại.

- **Tiền mặt:** nhập số tiền khách đưa hoặc chọn nhanh mệnh giá. Tiền thối hiển thị trước khi xác nhận.
- **Chuyển khoản:** khách quét mã QR. Nếu đã cấu hình SePay, ứng dụng tự tìm giao dịch vài giây một lần. Nếu chưa, nhân viên xác nhận sau khi xem biên lai (tên nhân viên được ghi lại), hoặc chủ quán duyệt.
- **Sau khi thanh toán:** hộp xác nhận hiển thị số đơn, tổng thu, tiền thối và nút in hóa đơn, rồi tự đóng sau 3 giây.

## Ca làm việc

- Chỉ nhân viên đang sở hữu ca được thanh toán và chốt ca đó.
- **Chốt ca mù:** nhân viên nhập số tiền đếm được mà không thấy số dự kiến. Hệ thống lưu phần chênh lệch.
- Tiền dự kiến = tiền đầu ca + bán tiền mặt + thu thêm − chi ra − hoàn tiền mặt trong ca.
- Hoàn tiền cho đơn của ca trước chỉ ảnh hưởng ca đang thực hiện. Số liệu ca đã đóng không đổi.

## Hoàn tiền, hủy đơn và thu/chi

Mở **Ca & Quản lý → Hoàn tiền / Thu chi** bằng tài khoản đang sở hữu ca. Mọi phiếu đều cần chủ quán duyệt.

- **Hoàn tiền:** tìm đơn theo ngày bán, số thứ tự hoặc mã đơn, rồi nhập số tiền và lý do. Có thể hoàn một phần nhưng không vượt số còn lại. Đơn chuyển khoản cần chuyển trả trên ứng dụng ngân hàng trước rồi nhập mã giao dịch.
- **Kho khi hoàn tiền:** bao bì không tự cộng lại. Nếu thực sự thu hồi được, dùng **Điều chỉnh** trong kho và ghi lý do.
- **Hủy cả đơn:** chỉ áp dụng cho đơn chưa bắt đầu pha chế và chưa hoàn tiền. Khách được hoàn đủ tiền và bao bì được trả lại kho.
- **Thu/chi:** ghi tiền vào hoặc ra ngăn kéo ngoài bán hàng, không tính vào doanh thu. Không thể chi hoặc hoàn tiền mặt vượt số tiền dự kiến trong ngăn kéo.
- Phiếu đã lưu không sửa hoặc xóa được. Nếu nhập sai phiếu thu/chi, lập phiếu đối ứng có ghi lý do.

## Thực đơn

Vào **Quản trị → Thực đơn**, chọn món để sửa giá, danh mục và trạng thái bán. Phần cấu hình của món cho phép đặt size, phụ thu, bao bì theo size, lựa chọn đường/đá và danh sách topping.

- Giá topping là giá cơ bản của sản phẩm topping. Mặc định topping không bán riêng; chủ quán có thể bật.
- Topping bán riêng không có size, đường, đá, không trừ bao bì và không tạo tem ly.
- Sửa giá không làm thay đổi đơn đã thanh toán.
- Một món có thể xuất hiện ở cả danh mục chính và mục nổi bật như **Món Mới Phải Thử**.

## Kho bao bì

Vào **Quản trị → Bao bì**.

| Thao tác | Số lượng cần nhập |
|---|---|
| Nhập kho | Số bổ sung, lớn hơn 0 |
| Kiểm kê | Tổng số đếm thực tế, có thể bằng 0 |
| Điều chỉnh | Số tăng hoặc giảm, ví dụ `5` hoặc `-3` |
| Hao hụt | Số bị hỏng hoặc mất, lớn hơn 0 |

- Mỗi thay đổi cần ghi lý do, nhà cung cấp hoặc số phiếu. Hệ thống không cho tồn kho âm.
- Đơn **Mang đi** trừ ly theo size, nắp và ống hút. Đơn **Tại chỗ** không trừ bao bì.
- Bao bì chạm ngưỡng cảnh báo được đánh dấu trong danh sách.
- Chỉ xóa được bao bì tự thêm, có tồn bằng 0 và không gán cho size nào.
- Lịch sử lưu người thực hiện, lý do, số lượng trước và sau, kể cả bao bì trừ khi bán.

## Báo cáo

Vào **Ca & Quản lý → Báo cáo**, chọn khoảng ngày và ca, rồi bấm **Xem báo cáo**.

- Doanh thu thuần = doanh thu bán hàng − hoàn tiền. Khoản hoàn tính theo **ngày hoàn**, nên doanh thu thuần của một khoảng có thể âm.
- Món bán chạy và giá trị đơn trung bình tính trước hoàn tiền.
- Thu/chi hiển thị riêng, không cộng vào doanh thu.
- Biểu đồ theo ngày hiển thị tối đa 31 ngày có giao dịch gần nhất trong khoảng lọc.
- **Xuất Excel** tạo file gồm các sheet: Tổng quan, Theo ngày, Đơn hàng, Chi tiết món, Món bán, Hoàn tiền và Thu chi.

## Tài khoản và phân quyền

| Quyền | Nhân viên | Chủ quán |
|---|:---:|:---:|
| Bán hàng, giữ đơn, mở và chốt ca của mình | Có | Có |
| Sửa, xóa món trong giỏ chưa thanh toán | Có | Có |
| Đổi mật khẩu của mình | Có | Có |
| Xác nhận chuyển khoản sau khi xem biên lai | Có, được ghi tên | Có |
| Lập phiếu hoàn tiền, thu/chi trong ca của mình | Cần chủ quán duyệt | Cần xác thực |
| Giảm giá vượt hạn mức | Cần chủ quán duyệt | Có |
| Quản trị thực đơn, kho, tài khoản ngân hàng, báo cáo | Không | Có |
| Tạo, khóa, đặt lại mật khẩu nhân viên | Không | Có |

- **Mã PIN:** chủ quán đặt PIN 4–6 số cho nhân viên trong **Quản trị → Nhân viên**. Nhân viên chạm tên và nhập PIN để vào ca. Chủ quán luôn dùng mật khẩu.
- **Giữ đăng nhập:** có thể giữ 30 ngày trên máy. Đăng nhập bằng PIN không được ghi nhớ.
- **Đặt lại mật khẩu:** mật khẩu mới là tạm thời; nhân viên phải đổi ở lần đăng nhập tiếp theo.
- **Khóa tài khoản:** nhân viên đang giữ ca mở phải chốt ca trước. Tài khoản đã có lịch sử chỉ khóa được, không xóa được.
- **Đăng nhập sai 5 lần:** bị khóa 1 phút. Mỗi lần khóa tiếp theo dài gấp đôi, tối đa 30 phút.
- **Khóa máy:** nhấn F12, hoặc để máy tự khóa khi không thao tác (mặc định 5 phút, đổi trong **Cài đặt**).

> Chưa có chức năng khôi phục mật khẩu chủ quán. Hãy lưu mật khẩu này ở nơi an toàn.
