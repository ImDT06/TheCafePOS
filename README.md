# TheCafePOS WPF

Ứng dụng bán hàng tại một máy Windows, dùng .NET 10 và WPF.

## Chạy ứng dụng

```powershell
dotnet build TheCafePOS_WPF/TheCafePOS_WPF.slnx -c Release
dotnet run --project TheCafePOS_WPF/TheCafePOS_WPF/TheCafePOS_WPF.csproj -c Release
```

Nếu Visual Studio hoặc bản ứng dụng cũ đang giữ file Debug, đóng bản đó trước khi build Debug; có thể build Release riêng.

## Đóng gói bản phát hành

```powershell
powershell -File scripts/publish-release.ps1 -Version 1.0.0
```

Script chạy test hồi quy, unit và system, sau đó build bản self-contained cho Windows x64 (máy quán không cần cài .NET) và nén thành `artifacts/release/TheCafePOS-v1.0.0-win-x64.zip`. Nếu có test lỗi, script dừng và không tạo file zip. Bản zip gồm `TheCafePOS_WPF.exe` và thư mục `Images\`; hai thứ này phải để cùng một chỗ.

- Cài đặt: giải nén ra một thư mục rồi chạy `TheCafePOS_WPF.exe`. Cập nhật: giải nén bản mới đè lên thư mục cũ. Dữ liệu nằm ở `%LOCALAPPDATA%\TheCafePOS` nên vẫn giữ nguyên.
- File exe chưa ký số, nên lần đầu chạy Windows SmartScreen sẽ cảnh báo: chọn **More info → Run anyway**. Muốn ký số, xem [docs/app-control-diagnosis.md](docs/app-control-diagnosis.md).
- Phát hành trên GitHub: push tag `vX.Y.Z` (ví dụ `git tag v1.0.0; git push origin v1.0.0`). Workflow **Release** sẽ chạy test, đóng gói và tạo GitHub Release có đính kèm file zip.

1. Lần chạy đầu: tự đặt tên đăng nhập và mật khẩu chủ quán. Không có mật khẩu/PIN mặc định. Mật khẩu tối thiểu 8 ký tự.
2. Chọn **Mở ca**, nhập tiền mặt đầu ca.
3. **Quản trị** cho phép thêm/sửa món, giá cơ bản, danh mục, trạng thái bán; tạo nhân viên và cấu hình tài khoản nhận chuyển khoản.
4. Chọn món và thanh toán. Tiền mặt phải đủ tổng tiền. VietQR cần cấu hình ngân hàng và chủ quán kiểm tra giao dịch thực tế, sau đó nhập tài khoản chủ quán để duyệt.
5. **Báo cáo** lọc theo khoảng ngày/ca, xem đơn và chi tiết món, doanh thu theo phương thức, món bán chạy, ca đã đóng và xuất Excel (.xlsx).
6. **Chốt ca mù** ghi số tiền thực tế và lưu chênh lệch. Chỉ nhân viên sở hữu ca được thanh toán/chốt ca; phải mở ca mới để bán tiếp.
7. **Đăng xuất / Đổi nhân viên** xóa phiên đã lưu và mở màn hình đăng nhập. Đóng màn hình đăng nhập lúc này sẽ thoát ứng dụng. Giỏ hàng phải được giữ hoặc hoàn tất trước khi đổi nhân viên. Khi đóng cửa sổ bình thường, giỏ chưa thanh toán tự chuyển thành đơn giữ.

Chọn **Giữ đăng nhập trên máy này (30 ngày)** để mở lại ứng dụng vào thẳng màn hình bán hàng. Phiên được mã hóa bằng Windows DPAPI theo tài khoản Windows, không lưu mật khẩu. Đăng xuất hoặc bỏ chọn sẽ xóa phiên; đổi/reset mật khẩu hay khóa tài khoản sẽ vô hiệu hóa phiên cũ. Khôi phục đăng nhập không tự mở hoặc đóng ca.

## Phân quyền

### Giao diện cảm ứng

- Thực đơn có các mục **Combo 20/10**, **Món Mới Phải Thử** và **Ưu đãi riêng bạn**. Món có thể xuất hiện ở mục nổi bật và danh mục chính mà không nhân đôi sản phẩm; các combo ưu đãi hiển thị giá bán và giá gốc gạch ngang.
- Giỏ hàng dùng icon Material, các thao tác số lượng/xóa/menu **⋯** nằm cùng hàng. Menu **⋯** mở sửa tùy chọn hoặc tách một sản phẩm. Xóa món có **Hoàn tác** trong 6 giây; thao tác này hết hiệu lực khi giữ đơn, thanh toán, gọi đơn khác hoặc xác nhận xóa toàn giỏ.
- Chọn **Tiền mặt (F4)** để mở hộp thoại nhập tiền khách đưa, chọn nhanh số tiền và xem tiền thối. Chỉ nhận số nguyên đồng từ 0 đến 999.999.999.999, không dùng dấu phân cách; nút xác nhận chỉ bật khi nhập hợp lệ và đủ tiền. Hủy/Esc giữ nguyên giỏ.
- Cột giỏ nhắc **Mở ca ngay** trước khi thanh toán. Món và bao bì được kiểm tra trước khi mở hộp tiền mặt/QR và kiểm tra lại lúc lưu đơn; lỗi bao bì ghi rõ tên, số cần và số còn. Lỗi thanh toán hiện ngay trong cột giỏ, giữ nguyên món để chỉnh và thử lại. Các nút thanh toán bị khóa trong lúc đang xử lý.
- Sau thanh toán, hộp xác nhận hiển thị số đơn, tổng thu và tiền thối, tự đóng sau khoảng **3 giây**; có thể nhấn **Đơn mới / Enter** để đóng sớm.
- Topping hiển thị tối đa **4 món mỗi trang** (2 × 2), giữ số phần đã chọn khi chuyển trang.

- Tùy chỉnh món dùng bố cục tĩnh: kích cỡ/đường/đá bên trái, topping bên phải có nút chuyển trang. Ghi chú trải hết chiều ngang phía dưới, tự xuống dòng, tối đa 300 ký tự; không có vùng cuộn trong hộp tùy chỉnh. Nút số lượng và xác nhận luôn ở chân hộp thoại.

- Các chức năng mở/chốt ca, báo cáo, quản trị, hoàn tiền/thu chi và tài khoản nằm trong menu **Ca & Quản lý** ở thanh trên màn hình bán hàng (Mở ca, Chốt ca, Hoàn tiền / Thu chi, Báo cáo, Quản trị, Đổi mật khẩu, Khóa máy, Đăng xuất). **Đơn giữ** và **Pha chế (F6)** nằm ngay trên thanh; **Kho bao bì** nằm trong tab **Bao bì** của **Quản trị**.
- Nút/ô nhập dùng vùng chạm tối thiểu 48; dòng bảng và danh sách cao 52. Có thể vuốt danh sách món, giỏ hàng và các bảng dữ liệu. Danh mục món vuốt ngang.
- Chạm ô khách đưa, tiền mở/chốt ca, tiền hoàn, thu/chi, giá món/phụ thu size hoặc số lượng kho để mở bàn phím số. Hủy bàn phím giữ nguyên dữ liệu cũ; xác nhận mới cập nhật. Điều chỉnh tồn kho hỗ trợ số âm. Bàn phím vật lý vẫn sử dụng được; nhập chữ/mật khẩu sử dụng bàn phím hệ thống hoặc bàn phím vật lý.
- Nhật ký tem được thu gọn ở đáy màn hình, chạm **Nhật ký tem / In lại** để mở. Nút lưu phiếu hoàn và nút duyệt luôn nằm ngoài vùng cuộn của biểu mẫu.
- Hộp thoại được giới hạn trong vùng làm việc màn hình; biểu mẫu quản trị dài có vùng vuốt dự phòng. Chưa kiểm tra trực tiếp trên thiết bị cảm ứng hoặc các mức DPI thực tế.

### Hoàn tiền và thu/chi trong ca

Mở **Hoàn tiền / Thu chi** khi đang đăng nhập bằng nhân viên sở hữu ca mở.

- **Hoàn tiền:** chọn ngày bán, tìm số thứ tự hoặc mã đơn, chọn đơn và nhập số tiền hoàn toàn bộ/một phần cùng lý do. Hoàn theo phương thức thanh toán gốc. Với QR, thực hiện chuyển khoản ngoài ứng dụng và nhập mã giao dịch. Đánh dấu đã trả tiền, sau đó chủ quán nhập tài khoản để duyệt và ghi nhận.
- Không được hoàn vượt số tiền còn lại. Cùng mã phiếu không bị ghi nhận hai lần. Phiếu lưu đơn gốc, thời gian, ca thực hiện, nhân viên, người duyệt và lý do. Đơn gốc không bị xóa; trạng thái hoàn được hiển thị trong màn hình tìm đơn.
- Kho không tự tăng khi hoàn tiền vì đồ uống có thể đã pha. Nếu có bao bì thực sự thu hồi, dùng điều chỉnh kho và ghi rõ lý do.
- **Thu/chi:** nhập số tiền nguyên dương, chọn thu vào/chi ra và nhập lý do hoặc chứng từ; chủ quán duyệt trước khi ghi sổ. Phiếu không làm tăng doanh thu bán hàng. Không cho chi/hoàn tiền mặt vượt tiền dự kiến trong ngăn kéo.
- Tiền chốt ca = tiền đầu ca + bán tiền mặt + thu thêm − chi ra − hoàn tiền mặt trong ca. Hoàn một đơn bán ở ca trước chỉ ảnh hưởng ca thực hiện hoàn; số liệu ca đã đóng giữ nguyên.
- Báo cáo và file Excel có riêng bán hàng, hoàn tiền, thu/chi. Khoản hoàn được lọc theo **ngày/ca hoàn**, không theo ngày bán gốc; doanh thu thuần của một khoảng có thể âm. Món bán chạy vẫn thống kê số lượng và doanh thu trước hoàn vì hoàn theo số tiền, chưa phân bổ theo dòng món.

### Đổi mật khẩu và khóa nhân viên

- Mọi người dùng có thể chọn **Đổi mật khẩu**, nhập mật khẩu hiện tại và xác nhận mật khẩu mới.
- **Vào ca bằng mã PIN:** chủ quán đặt PIN 4–6 số cho nhân viên trong **Quản trị → Nhân viên**. Màn đăng nhập hiện tên các nhân viên có PIN; chạm tên rồi nhập PIN. Đăng nhập bằng PIN không được ghi nhớ, lần mở ứng dụng sau phải đăng nhập lại. Nhân viên tự đổi PIN trong **Đổi mật khẩu** (xác nhận bằng mật khẩu). Chủ quán không dùng PIN, luôn đăng nhập và duyệt bằng mật khẩu. Sai PIN 5 lần sẽ khóa đăng nhập 1 phút như mật khẩu.
- **Quản trị → Nhân viên:** chủ quán chọn tài khoản nhân viên rồi đặt lại mật khẩu hoặc khóa/mở khóa. Không khóa/reset được tài khoản chủ quán qua luồng này.
- Mật khẩu được reset là mật khẩu tạm; lần đăng nhập tiếp theo bắt buộc đổi trước khi thao tác nghiệp vụ. Không cho khóa nhân viên đang giữ ca mở; chốt ca trước khi khóa.
- Ứng dụng có hai vai trò: chủ quán và nhân viên. Tài khoản tạo mới luôn là nhân viên; tài khoản "Quản lý" từ dữ liệu cũ được chuyển thành nhân viên khi mở ứng dụng. Chỉ xóa được tài khoản chưa từng làm ca hay giao dịch (tạo nhầm); tài khoản đã có lịch sử thì khóa thay vì xóa, để đơn, ca và phiếu hoàn vẫn gắn đúng người và tên đăng nhập không bị dùng lại.
- Các thao tác tài khoản được ghi nhật ký. Chưa có khôi phục mật khẩu chủ quán qua email hay màn hình tra cứu toàn bộ nhật ký xác thực.

### Chọn món, sửa món và topping

- Trong **Quản trị → Thực đơn**, lưu/chọn món rồi mở **Cấu hình size / topping / đường đá**. Chọn loại đồ uống hoặc topping, size M/L/XL được bán, phụ thu từng size, bao bì ly tương ứng, tùy chọn đường/đá và mức mặc định. Chọn danh sách topping được thêm vào từng đồ uống.
- Giá topping là giá cơ bản của sản phẩm topping. Mỗi loại có thể chọn 0–10 phần trên **mỗi ly**. Thành tiền = (giá cơ bản + phụ thu size + tổng giá topping mỗi ly) × số lượng.
- Topping mẫu được chuyển sang món thêm, mặc định không bán riêng. Chủ quán có thể bật bán riêng; topping bán riêng không có size/đường/đá, không trừ bao bì đồ uống và không tạo tem ly.
- **Sửa** thay đổi cả dòng món; **Tách 1** mở một sản phẩm để sửa riêng và chỉ giảm dòng gốc sau khi lưu. Đóng hộp thoại không thay đổi giỏ. Có ghi chú pha chế, số lượng mỗi dòng từ 1–999.
- Giỏ chưa thanh toán là đơn nháp: nhân viên được sửa/xóa; xóa toàn giỏ cần xác nhận. Chưa có luồng gửi đơn pha chế trước thanh toán. Phê duyệt của chủ quán vẫn áp dụng cho xác nhận chuyển khoản.
- Đơn giữ bảo toàn giá và tùy chọn lúc thêm. Sửa món áp dụng thực đơn hiện tại và có thông báo. Món, size hoặc topping ngừng bán sẽ chặn thanh toán và yêu cầu sửa/xóa dòng.
- Bao bì ly lấy theo size đã chọn; mỗi đồ uống trừ thêm nắp và ống hút. Chỉ đơn **Mang đi** mới trừ bao bì; đơn **Tại chỗ** không trừ. Tem đánh số liên tục trên toàn bộ số ly trong đơn. Chưa có tùy chọn không lấy ống hút hay số túi theo đơn.

Kiểm tra thủ công: chọn 2 ly cùng loại có 2 phần topping mỗi ly → đối chiếu tiền → tách 1 ly, đổi đường/topping → giữ đơn và gọi lại → thanh toán → kiểm tra tồn ly/nắp/ống hút và tem 1/2, 2/2. Kiểm tra hủy hộp thoại sửa không làm đổi giỏ. Đóng/mở lại để kiểm tra cấu hình được lưu.

### Nhập kho, kiểm kê và điều chỉnh bao bì

Mở **Quản trị → Bao bì**, chọn một dòng bao bì. Chủ quán có thể chọn:

- **Nhập kho:** nhập số lượng bổ sung, phải lớn hơn 0.
- **Kiểm kê:** nhập tổng số lượng đếm thực tế, có thể bằng 0. Hệ thống tính chênh lệch với tồn hiện tại.
- **Điều chỉnh:** nhập số tăng hoặc giảm, ví dụ `5` hoặc `-3` cho bao bì hỏng.

Nhập lý do, nhà cung cấp hoặc số phiếu rồi bấm **Lưu thay đổi kho**. Tồn sau thay đổi hiển thị trước khi lưu; hệ thống chặn tồn âm và số vượt giới hạn. Tồn kho và lịch sử lưu cùng giao dịch SQLite. Nhân viên chỉ được xem. Dòng màu vàng là bao bì chạm ngưỡng cảnh báo.

Tab **Danh mục bao bì** trong màn hình Bao bì (chủ quán) cho thêm/sửa tên, đơn vị, ngưỡng cảnh báo. Bao bì mới có tồn 0, nhập số lượng qua Nhập kho. Chỉ xóa được bao bì tự thêm, tồn bằng 0 và không gán cho size nào; ly M/L/XL, nắp và ống hút mặc định không xóa được.

Lịch sử lưu thời gian, người thực hiện, lý do, số lượng trước/sau và cả bao bì trừ khi bán hàng. Có thể lọc theo bao bì đang chọn. Dữ liệu cũ tiếp tục sử dụng được, lịch sử chỉ bắt đầu từ các thay đổi sau nâng cấp. Đây là thao tác từng loại bao bì, chưa có phiếu nhập nhiều dòng, giá nhập hoặc công nợ nhà cung cấp.

| Quyền | Nhân viên (Cashier) | Chủ quán (Owner) |
|---|---|---|
| Bán hàng, giữ đơn, mở/chốt ca của mình | Có | Có |
| Quản trị thực đơn, kho, tài khoản ngân hàng, báo cáo | Không | Có |
| Tạo nhân viên | Không | Có |
| Duyệt xác nhận chuyển khoản, giảm giá vượt hạn mức | Không | Có |
| Sửa/xóa món trong giỏ chưa thanh toán | Có | Có |
| Lập phiếu hoàn tiền và thu/chi trong ca của mình | Cần chủ quán duyệt | Cần xác thực duyệt |
| Đổi mật khẩu của mình | Có | Có |
| Reset mật khẩu / khóa tài khoản nhân viên | Không | Có |

Mật khẩu được băm PBKDF2-SHA256 với salt riêng. Năm lần đăng nhập sai liên tiếp khóa tên đăng nhập 1 phút; mỗi lần khóa sau đó gấp đôi thời gian, tối đa 30 phút, và trạng thái khóa được lưu lại khi mở lại ứng dụng. Nhật ký phê duyệt lưu người thao tác, người duyệt, hành động và thời gian. Kiểm soát này áp dụng trong ứng dụng; người có quyền sửa trực tiếp file dữ liệu Windows vẫn có thể thay đổi dữ liệu.

## Dữ liệu

- File SQLite: `%LOCALAPPDATA%\TheCafePOS\cafe.db` (theo tài khoản Windows).
- Có thể đặt biến `THECAFEPOS_DATA_DIR` để dùng thư mục dữ liệu riêng; bộ kiểm thử sử dụng thư mục riêng trong `artifacts`.
- SQLite lưu các tài liệu JSON trong bảng `documents`: trạng thái cửa hàng, tài khoản/nhật ký duyệt, đơn giữ và cấu hình ngân hàng. Đơn hàng, kho và ca được lưu cùng một giao dịch; nếu ghi thất bại, trạng thái bộ nhớ được khôi phục.
- Mọi mốc thời gian nghiệp vụ (đơn, ca, hoàn tiền, thu/chi, kho, đơn giữ, tem, ngày báo cáo) đều dùng giờ Việt Nam (`CafeClock`), dù Windows đang đặt múi giờ nào, nên đặt sai múi giờ trên máy quầy cũng không làm báo cáo lệch ngày. Riêng sao lưu theo giờ của máy, vì nó so với thời gian tạo file.
- Đơn đã thanh toán lưu bản sao các dòng món, không thay đổi theo sửa giá thực đơn về sau. Mã đơn duy nhất tách biệt số thứ tự trong ngày. Thanh toán lặp cùng mã không trừ kho lần nữa.
- Dữ liệu mẫu chỉ tạo khi chưa có trạng thái cửa hàng. Nếu không đọc được dữ liệu, ứng dụng báo lỗi thay vì ghi đè bằng dữ liệu mẫu.
- Không lưu cơ sở dữ liệu thật vào Git.

## Sao lưu và khôi phục

- Ứng dụng tự sao lưu mỗi ngày khi mở và sau mỗi lần chốt ca vào thư mục `Backups` cạnh `cafe.db`, giữ 14 bản gần nhất. Bản sao lưu dùng SQLite online backup nên vẫn đúng khi đang bán hàng.
- Mỗi bản được đưa lên Supabase Storage (bucket riêng tư `backups`, thư mục theo tên máy) để máy hỏng hoặc mất không làm mất dữ liệu. Mất mạng thì bản sao lưu nằm trong hàng đợi và được tải lại lần sau; quầy bán không bị chặn. Trạng thái xem ở **Quản trị > Sao lưu dữ liệu**.
- Cấu hình một lần trên máy bán hàng:
  1. Supabase Dashboard > SQL Editor: chạy [docs/supabase-backup.sql](docs/supabase-backup.sql) (tạo bucket riêng tư và quy tắc chỉ cho phép tải lên).
  2. PowerShell, rồi mở lại ứng dụng:
     ```powershell
     setx THECAFEPOS_SUPABASE_URL "https://<project>.supabase.co"
     setx THECAFEPOS_SUPABASE_KEY "<publishable key>"
     ```
  Chỉ dùng **publishable (anon) key**; ứng dụng từ chối secret/service_role key vì khóa đó đọc và xóa được mọi bản sao lưu. Khóa trên máy chỉ được thêm file mới, không xem hay xóa được bản nào.
- Khôi phục: tải file `.db` từ Supabase Storage (hoặc lấy trong thư mục `Backups`), vào **Quản trị > Khôi phục từ bản sao lưu…**. Dữ liệu hiện tại được giữ thành một bản sao lưu an toàn trước khi thay; ứng dụng đóng lại sau khi khôi phục.

## Kiểm thử

Phạm vi cho môn Kiểm chứng phần mềm tập trung vào **bán hàng/tính tiền, thanh toán, kho bao bì, đăng nhập/phân quyền và quản lý thực đơn**. Xem [kế hoạch và ma trận test cốt lõi](docs/core-testing-plan.md) để đối chiếu yêu cầu, dữ liệu biên, test hiện có và phần cần bổ sung.

```powershell
powershell -File scripts/test-regressions.ps1   # hồi quy
powershell -File scripts/test-unit.ps1          # unit test Lab3, có đo statement/branch coverage
powershell -File scripts/test-system.ps1        # kiểm thử hệ thống Lab4
```

Bộ kiểm thử hồi quy dùng NUnit (`dotnet test`, cũng chạy được từ Test Explorer của Visual Studio), giống dự án unit test `TheCafePOS.UnitTests`. Mỗi test chạy các service thật trên một cơ sở dữ liệu tạm riêng, không đụng dữ liệu của quán. Kiểm tra: phân quyền, băm mật khẩu, khóa đăng nhập, dữ liệu thực đơn, tiền mặt thiếu/âm, duyệt QR, thanh toán trùng, hoàn tác khi thiếu kho, đóng/mở ca, tổng hợp báo cáo và xuất Excel. Kiểm tra dữ liệu tồn tại qua khởi động lại bằng cách dựng lại toàn bộ service trên cùng cơ sở dữ liệu. GitHub Actions chạy bộ hồi quy, unit test (kèm độ bao phủ, kết quả ở artifact `unit-test-results`), kiểm thử hệ thống và kiểm thử giao diện cho mọi pull request và mỗi lần đẩy lên dev, main.

Kiểm tra giao diện thủ công: tạo chủ quán → thêm nhân viên/món → mở ca → bán tiền mặt → giữ/gọi đơn → cấu hình QR và chủ quán duyệt → chốt ca → lọc báo cáo/xuất Excel → đóng/mở lại ứng dụng và kiểm tra dữ liệu.

Trên máy phát triển có bật Smart App Control, Windows có thể chặn file test vừa build (lỗi `0x800711C7`, xem [docs/app-control-diagnosis.md](docs/app-control-diagnosis.md)); khi đó dựa vào kết quả GitHub Actions của pull request.

## Giới hạn hiện tại

- QR tạo ảnh từ dịch vụ VietQR qua mạng. Ứng dụng tự kiểm tra giao dịch qua SePay mỗi vài giây nếu đã cấu hình; nếu chưa có hoặc chưa thấy tiền, nhân viên xác nhận sau khi xem biên lai ngân hàng, hoặc chủ quán duyệt. Chưa có đối soát cuối ngày với ngân hàng.
- Dịch vụ tem tạo dữ liệu và nhật ký, chưa gửi lệnh tới máy in vật lý.
- Supabase chỉ dùng để giữ bản sao lưu ngoài máy, không đồng bộ dữ liệu: không hỗ trợ nhiều máy cùng bán hay nhiều chi nhánh. Khi khôi phục, các đơn sau lần sao lưu gần nhất sẽ mất.
- Cách lưu snapshot phù hợp quy mô một máy; cần tách bảng và truy vấn có chỉ mục khi lượng dữ liệu lớn. Ứng dụng giới hạn một tiến trình trong phiên Windows, không dùng chung file dữ liệu giữa các phiên/máy.
- Hoàn tiền hiện theo số tiền của đơn, chưa chọn số lượng từng món để hoàn hoặc tự chuyển tiền qua ngân hàng. Báo cáo chưa tính giá vốn/lợi nhuận. Chưa có sửa/xóa phiếu tài chính; nhập sai cần ghi phiếu đối ứng có lý do và chủ quán duyệt khi phù hợp.
- Giỏ đang nhập được giữ khi đóng cửa sổ bình thường; chưa phục hồi tự động khi mất điện hoặc tiến trình bị dừng đột ngột.

## Cập nhật giao diện POS (08/10/2026)

- Màn hình bán hàng chia thực đơn co giãn và đơn hàng rộng cố định; vùng tổng tiền, tiền khách đưa và thanh toán luôn ở cuối cột đơn hàng. Kích thước cửa sổ tối thiểu 960×680.
- Thẻ món tự chia cột theo chiều rộng; hiển thị số kết quả và hướng dẫn khi không tìm thấy món. Nút xem tất cả xóa cả bộ lọc danh mục và từ khóa.
- Tông xanh đậm dùng cho thao tác chính; VietQR là lựa chọn phụ rõ ràng; màu đỏ dành cho xóa. Giỏ trống vô hiệu hóa giữ đơn/thanh toán. Vùng chạm tối thiểu 48 và trạng thái focus bàn phím được giữ trong theme chung.
- Đồng bộ màu nhấn ở đăng nhập và các hộp thoại. Đây là áp dụng nguyên tắc UX, không phải chứng nhận tuân thủ toàn bộ WCAG.
- Tham chiếu: [WCAG 2.2](https://www.w3.org/TR/WCAG22/) về tương phản, vùng thao tác và focus; [Shopify POS smart grid](https://help.shopify.com/en/manual/sell-in-person/shopify-pos/customize-pos/smart-grid-management/edit) về truy cập nhanh sản phẩm và thao tác thường dùng.
- Kiểm tra đợt này: build Release thành công; 134 kiểm tra nghiệp vụ, khởi động lại, tài chính và phiên đăng nhập đạt. Kiểm tra phiên cần chạy ngoài sandbox để Windows DPAPI truy cập hồ sơ người dùng. Dựng ảnh WPF ở 1240×780 và 960×680 để rà giỏ trống/có món. Chưa kiểm tra cảm ứng vật lý hoặc DPI thực tế. NuGet báo NU1900 khi không truy cập được dữ liệu cảnh báo bảo mật qua mạng trong lượt dựng preview.

### Tổng quan báo cáo

Trong **Ca & Quản lý → Báo cáo → Tổng quan**, dùng Hôm nay, 7 ngày qua (gồm hôm nay), Tháng này hoặc chọn khoảng ngày và ca rồi bấm Xem báo cáo. Bộ lọc nhanh trở về Tất cả ca. Dòng Đang xem ghi rõ bộ lọc đã áp dụng.

- Thẻ số liệu: doanh thu bán hàng, doanh thu thuần sau hoàn, số đơn hoàn tất và giá trị đơn trung bình trước hoàn.
- Biểu đồ bán hàng/hoàn tiền theo ngày dùng cùng thang đo; hiển thị tối đa 31 ngày có giao dịch gần nhất trong khoảng lọc, bao gồm ngày chỉ hoàn tiền. Ngày không có bán/hoàn không có cột. Doanh thu thuần có thể âm.
- Top 5 món xếp theo doanh thu trước hoàn. Thu/chi ngoài bán hàng hiển thị riêng và không cộng vào doanh thu. Chưa có giá vốn nên chưa tính lợi nhuận.
- File Excel xuất từ nút **Xuất Excel** gồm các sheet: Tổng quan, Theo ngày (toàn bộ ngày có bán/hoàn trong bộ lọc), Đơn hàng, Chi tiết món, Món bán, Hoàn tiền và Thu chi.
- Kiểm tra: 7 kiểm tra tổng hợp mới và 124 kiểm tra hồi quy nghiệp vụ/khởi động lại/tài chính đạt; dựng giao diện WPF có dữ liệu ở vùng 1180×750 và 900×590. Build Release thành công; môi trường có cảnh báo NU1900 do không truy cập được nguồn kiểm tra bảo mật NuGet.

### Menu The Coffee House và ảnh sản phẩm

Đã nhập snapshot menu công khai ngày 08/10/2026: **79 món/hàng hóa, 22 topping, 14 nhóm**, kèm ảnh đóng gói offline. Chọn món rồi chọn size theo bảng giá chính thức; giá trên thẻ là size mặc định. Các món mẫu cũ được ẩn khi nâng cấp một lần, lịch sử đơn được giữ. Đọc [nguồn và phạm vi menu](TheCafePOS_WPF/TheCafePOS_WPF/Assets/Menu/README.md) và [bảng tên/giá/size/ảnh](TheCafePOS_WPF/TheCafePOS_WPF/Assets/Menu/menu-reference.csv). Hai ảnh Matcha Layers Dâu/Xoài chưa có giá xác minh trong menu nguồn nên chưa đưa vào bán.

Ảnh đã được gom trực tiếp vào `Images`, thống nhất tên `kebab-case` (ví dụ `americano-classic.png`, `tra-dao-cam-sa-da.png`). 83 ảnh được kiểm tra SHA256 trước/sau, nội dung không thay đổi. Các đường dẫn ảnh cũ trong cơ sở dữ liệu được chuyển bằng bảng `Assets/Menu/image-renames.json`, không nhập lại menu hoặc ghi đè giá.

### Đồng bộ giao diện tiện ích

Các màn hình quản trị, tài chính, kho bao bì, đơn tạm giữ, đăng nhập và hộp thoại nghiệp vụ dùng chung theme Workspace với màn hình chính. Menu **Ca & Quản lý** chia nhóm ca làm việc và vận hành cửa hàng; quản trị có tìm món; biểu mẫu dài cuộn độc lập với nút xác nhận cố định. Kho bao bì tách tồn kho và lịch sử thành hai tab. Các hộp thoại tạo bằng C# dùng DialogLayout để thống nhất bố cục.

Kiểm tra: build thành công; 131 kiểm tra hồi quy nghiệp vụ đạt. Đã dựng 16 ảnh bố cục XAML tĩnh, gồm các kích thước thu nhỏ. Chưa kiểm tra tương tác đầy đủ trên bộ preview mới vì Windows Application Control chặn DLL preview; ảnh tĩnh không thay thế kiểm tra thao tác trực tiếp. Cảnh báo NU1900 do không truy cập được nguồn kiểm tra bảo mật NuGet.

### Rà giao diện và trạng thái nhập liệu

Đã chạy được preview WPF thực: 14 hộp thoại cùng các tab và màn hình chính ở chiều rộng 960/1240 px, tạo 32 ảnh kiểm tra. Đã sửa chữ gợi ý tìm kiếm chồng con trỏ, viền focus làm xê dịch nội dung, khoảng trống thẻ món/ghi chú, vùng ảnh QR trống khi lỗi và nhãn vai trò nhân viên. Kiểm tra focus, nhập tiếng Việt, chuỗi trắng, xóa/blur, vị trí nội dung, cuộn danh mục và trạng thái đầu/cuối đã qua. Bộ kiểm tra lưu ở scripts/ui-smoke; chạy scripts/test-ui.ps1. Dùng dữ liệu riêng trong artifacts, không thay dữ liệu cửa hàng. Chưa kiểm chứng toàn bộ mức DPI và thiết bị cảm ứng thực tế.

### Bàn phím nhập tiền

Ô số cho gõ trực tiếp khi dùng chuột/bàn phím; nút bàn phím bên phải mở bộ nhập số, chạm cảm ứng cũng mở bộ nhập. Bàn phím dùng ô nhập có thể sửa/chọn/dán, phím số lớn, 00/000, xóa lùi, Enter áp dụng và Esc hủy. Chọn sẵn giá trị ban đầu để nhập thay; có bản đọc tiền theo vi-VN. Tiền khách đưa hiển thị cần thu, tiền thối/còn thiếu, các nút đặt mệnh giá và đúng số. Áp dụng không thanh toán; hủy không đổi ô nguồn. Hoàn tiền bị giới hạn theo số còn hoàn, số lượng kho theo Int32, chỉ điều chỉnh kho được nhập âm. Tiền đầu ca/chốt ca/giá/phụ thu có tiêu đề riêng; chốt ca mù không hiện tiền dự kiến. Build Release sạch và 17 kiểm tra keypad mới qua; chưa thử thao tác chạm trên thiết bị vật lý.
