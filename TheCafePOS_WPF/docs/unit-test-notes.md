# Ghi chú Unit Test (Lab2) — chuẩn bị điền template

Cập nhật: 02/12/2026. Project: `TheCafePOS.UnitTests` (NUnit). Mỗi test case có mã `UTCIDxx` (`TestName`) ứng với một cột trong sheet Lab2.
Dữ liệu test dùng `TestHost` (thư mục dữ liệu tạm, không đụng dữ liệu thật của quán).

## 1. Các hàm đang có

| # | Hàm | Lớp | File test | Số case | Độ dễ giải thích |
|---|---|---|---|---|---|
| 1 | `TryParse(text, out value)` | `CashAmount` | `CashTryParseTests.cs` | 12 | ⭐⭐⭐ rất dễ |
| 2 | `UpdateStock(packagingId, operation, quantity, reason)` | `DataStoreService` | `UpdateStockTests.cs` | 16 | ⭐⭐⭐ rất dễ (hàm mẫu tốt nhất) |
| 3 | `Create(product, size, sugar, ice, quantity, toppings, note, menu)` | `OrderConfigurationService` | `CreateOrderItemTests.cs` | 16 | ⭐⭐ vừa |
| 4 | `ValidateCheckoutCart(cart, serviceType)` | `DataStoreService` | `ValidateCheckoutCartTests.cs` | 15 | ⭐⭐ vừa–khó |
| 5 | `Login(username, password)` | `AuthService` | `LoginTests.cs` | 20 | ⭐ khó nhất |

### Ghi chú từng hàm
- **CashAmount.TryParse** — 1 dòng + `IsValid`. Phân vùng: số hợp lệ / âm / 0 / số lẻ / khoảng trắng / chữ / vượt 999.999.999.999đ.
- **UpdateStock** — `switch` 4 thao tác: Nhập kho (> 0), Kiểm kê (≥ 0), Điều chỉnh (≠ 0), Hao hụt (> 0); thêm: thiếu lý do, sai mã bao bì,
  không phải chủ quán, tồn sau thay đổi ngoài khoảng 0..2.147.483.647. Mỗi test chỉ đúng vào một dòng code.
- **OrderConfigurationService.Create** — 7 chỗ `throw`, mỗi `throw` là một test case.
- **ValidateCheckoutCart** — ~10 điều kiện, có điều kiện ghép `&&`/`||` dài (size, đường/đá, topping, hết hàng, loại đơn, thiếu bao bì).
  Cần chuẩn bị: test nào phủ điều kiện con nào.
- **Login** — khóa khi sai: 5 lần sai → khóa 1 phút; sau đó mỗi lần sai khóa gấp đôi (2, 4, 8, 16, tối đa 30 phút);
  khóa lưu trên tài khoản nên khởi động lại app vẫn còn; sai PIN và sai mật khẩu chung một bộ đếm.
  Code rải ở `Verify`, `ThrowIfLocked`, `RecordFailure`, `SaveLock` (AuthService.cs).

## 2. Việc còn treo — cần chốt trước khi điền template

**Login chọn hướng nào?**
- **(a)** Giữ nguyên, soạn ghi chú giải thích từng UTCID (phủ dòng code nào, vì sao chọn giá trị đó).
- **(b)** Đơn giản lại: sai 5 lần → khóa 1 phút, bỏ khóa tăng dần. Code dễ giải thích hơn, nhưng phải sửa/bỏ khoảng 5–6 test
  Login (UTCID13–15 và các test khóa tăng dần).

## 3. Hàm có thể thêm (đã có test ở RegressionTests, cần viết lại theo mẫu UTCID nếu đưa vào sheet)

| Hàm | Độ dễ | Giá trị biên tiêu biểu |
|---|---|---|
| `MainViewModel.ShiftName(start)` | ⭐⭐⭐ | 10:59 → Ca sáng, 11:00 → Ca chiều, 16:59 / 17:00 → Ca tối |
| `StampsFor` + `CanUseReward` + `RewardFor` (tích ly) | ⭐⭐⭐ | 9 / 10 / 11 ly; đơn 50k giảm 20k; đơn 15k chỉ giảm 15k; bánh không tính ly |
| `SaveSettings` phần tích ly | ⭐⭐⭐ | số ly 0 / 1 / 50 / 51; số tiền 999 / 1.000 / 1.000.000 / 1.000.001đ; số lẻ |

Không nên chọn `Checkout` (khoảng 40 dòng, quá nhiều nhánh để giải thích).

## 4. Khi điền template, mỗi test case cần ghi
- Mã UTCID, điều kiện tiên quyết (precondition), dữ liệu vào, kết quả mong đợi (giá trị trả về hoặc thông báo lỗi đúng nguyên văn).
- Loại: Normal (N) / Abnormal (A) / Boundary (B).
- Dòng code / nhánh mà test đó phủ (để trả lời khi được hỏi "vì sao có test này").
