using System.Text.Json;
using TheCafePOS_WPF.Core;
using TheCafePOS_WPF.Models;
using TheCafePOS_WPF.Services;
using TheCafePOS_WPF.ViewModels;

// Test conditions of the Test Specification that Lab1_POS v1.3 has no test case for: staff accounts, discounts,
// refunds, shifts, members and packaging rules. Named after the TS, or after the defect they retest.
[TestFixture, FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class NghiepVuBoSungTests : SystemTestBase
{
    private const string Coffee = "Americano Nóng", CupM = "pack-1", Member = "0901111111", Password = "12345678";
    private int _slip;

    [TearDown]
    public void RestoreClock() => CafeClock.UtcNow = () => DateTimeOffset.UtcNow;

    private static bool Rejected(Action action)
    {
        try { action(); return false; }
        catch (InvalidOperationException) { return true; }
    }

    /// <summary>The owner adds a drink sold in size M only, at the given price.</summary>
    private Product Drink(string name, decimal price)
    {
        LoginAdmin();
        var product = new Product { Name = name, CategoryId = Menu(Coffee).CategoryId, BasePrice = price, Sizes = new() { new() { Name = "M" } } };
        Store.SaveProduct(product);
        return product;
    }

    private Order Sell(string id, decimal cash, params OrderItem[] lines) => Store.Checkout(lines, "Cash", cash, id);

    private void Refund(Order order, decimal amount, string reference = "")
    {
        string id = "refund-" + ++_slip;
        Auth.Approve("admin", "admin123", DataStoreService.RefundAction(id, order.Id, amount, "Khách trả món", reference));
        Store.RefundOrder(id, order.Id, amount, "Khách trả món", reference);
    }

    private void Cancel(Order order)
    {
        string id = "cancel-" + ++_slip;
        Auth.Approve("admin", "admin123", DataStoreService.RefundAction(id, order.Id, order.TotalAmount, DataStoreService.CancelReason("Khách đổi ý"), ""));
        Store.CancelOrder(id, order.Id, "Khách đổi ý", "");
    }

    private void Cash(string type, decimal amount, string reason)
    {
        string id = "cash-" + ++_slip;
        Auth.Approve("admin", "admin123", DataStoreService.CashAction(id, type, amount, reason));
        Store.RecordCash(id, type, amount, reason);
    }

    private StoreSettings CopySettings() => JsonSerializer.Deserialize<StoreSettings>(JsonSerializer.Serialize(Store.Settings))!;

    private bool SettingRejected(Action<StoreSettings> change)
    {
        var settings = CopySettings();
        change(settings);
        return Rejected(() => Store.SaveSettings(settings));
    }

    // ---- UC01, UC02: accounts ----

    [TestCase("ab", "12345678", false)]
    [TestCase("abc", "12345678", true)]
    [TestCase("abcd", "123456789", true)]
    [TestCase("abx", "1234567", false)]
    [TestCase("STAFF", "12345678", false)]
    public void TS01_01_TaoNhanVien(string name, string password, bool accepted)
    {
        LoginAdmin();
        Assert.That(Rejected(() => Auth.CreateAccount(name, password, "Cashier")), Is.EqualTo(!accepted));
    }

    [Test]
    public void TS01_02_NhanVienDangGiuCaKhongXoaKhongKhoa()
    {
        StaffOpensShift();
        LoginAdmin();
        Assert.That(Rejected(() => Auth.DeleteAccount("staff")), Is.True);
        Assert.That(Rejected(() => Auth.SetAccountActive("staff", false)), Is.True);
    }

    [Test]
    public void TS01_02_NhanVienCoLichSuChiKhoaDuoc()
    {
        StaffOpensShift();
        Store.CloseShift(0);
        LoginAdmin();
        Auth.CreateAccount("lan", Password, "Cashier");
        Assert.That(Rejected(() => Auth.DeleteAccount("staff")), Is.True, "Staff has worked a shift");
        Assert.That(Rejected(() => Auth.SetAccountActive("staff", false)), Is.False);
        Assert.That(Rejected(() => Auth.DeleteAccount("lan")), Is.False, "No history yet");
    }

    [Test]
    public void TS01_03_KhongThaoTacLenTaiKhoanChuQuan()
    {
        LoginAdmin();
        Assert.That(Rejected(() => Auth.SetAccountActive("admin", false)), Is.True);
        Assert.That(Rejected(() => Auth.ResetPassword("admin", Password)), Is.True);
        Assert.That(Rejected(() => Auth.DeleteAccount("admin")), Is.True);
        Assert.That(Rejected(() => Auth.SetPin("admin", "2580")), Is.True);
        LoginStaff();
        Assert.That(Rejected(() => Auth.CreateAccount("moi", Password, "Cashier")), Is.True, "Staff cannot manage accounts");
    }

    [TestCase("saisai12", "moi12345", false)]
    [TestCase("staff123", "staff123", false)]
    [TestCase("staff123", "1234567", false)]
    [TestCase("staff123", "12345678", true)]
    public void TS02_05_DoiMatKhau(string current, string next, bool accepted)
    {
        LoginStaff();
        Assert.That(Rejected(() => Auth.ChangePassword(current, next)), Is.EqualTo(!accepted));
    }

    [TestCase("123", false)]
    [TestCase("2580", true)]
    [TestCase("258036", true)]
    [TestCase("2580361", false)]
    [TestCase("1111", false)]
    [TestCase("1234", false)]
    [TestCase("9876", false)]
    [TestCase("24a8", false)]
    public void TS02_06_MaPin(string pin, bool accepted)
    {
        LoginAdmin();
        Assert.That(Rejected(() => Auth.SetPin("staff", pin)), Is.EqualTo(!accepted));
    }

    // ---- UC03, UC04: menu and cart ----

    [Test]
    public void TS03_04_DoiGiaKhongAnhHuongHoaDonCu()
    {
        var drink = Drink("Cà Phê Muối", 45000);
        StaffOpensShift();
        var order = Sell("old", 45000, Line(drink, "M", 1));
        LoginAdmin();
        drink.BasePrice = 50000;
        Store.SaveProduct(drink);
        Assert.That(order.Items[0].UnitPrice, Is.EqualTo(45000));
        Assert.That(order.TotalAmount, Is.EqualTo(45000));
    }

    [Test]
    public void ST12_TenSizeTrungKhacHoaThuong()
    {
        LoginAdmin();
        var product = new Product { Name = "Thử size", CategoryId = Menu(Coffee).CategoryId, BasePrice = 30000, Sizes = new() { new() { Name = "M" }, new() { Name = "m " } } };
        Assert.That(Rejected(() => Store.SaveProduct(product)), Is.True);
    }

    private (Product Drink, Product Topping) DrinkWithTopping()
    {
        var drink = Store.Products.First(p => p.IsActive && p.IsBeverage && Store.Categories.Any(c => c.Id == p.CategoryId && c.IsActive)
            && p.AllowedToppingIds.Any(id => Store.Products.Any(t => t.Id == id && t.IsActive && t.IsTopping)));
        return (drink, Store.Products.First(t => drink.AllowedToppingIds.Contains(t.Id) && t.IsActive && t.IsTopping));
    }

    [Test]
    public void ST09_KhongThemDuocToppingHetHang()
    {
        StaffOpensShift();
        var (drink, topping) = DrinkWithTopping();
        Store.SetProductSoldOut(topping.Id, true);
        Assert.That(ErrorOf(() => Line(drink, drink.Sizes[0].Name, 1, (topping.Name, 1))), Does.Contain("hết hàng"));
    }

    [Test]
    public void ST09_ToppingHetHangTrongGioChanThanhToan()
    {
        StaffOpensShift();
        var (drink, topping) = DrinkWithTopping();
        var sales = SalesScreen();
        sales.AddItem(Line(drink, drink.Sizes[0].Name, 1, (topping.Name, 1)));
        Store.SetProductSoldOut(topping.Id, true);
        Assert.That(sales.BeginCheckout(), Is.False);
        Assert.That(sales.CheckoutError, Does.Contain(topping.Name).And.Contain("hết hàng"));
    }

    [Test]
    public void BUG10_ChuaDangNhapKhongDanhDauHetHang()
    {
        Assert.That(Rejected(() => Store.SetProductSoldOut(Menu(Coffee).Id, true)), Is.True);
        Assert.That(Menu(Coffee).IsSoldOut, Is.False);
    }

    [Test]
    public void TS04_05_PhuThuKenhUngDung()
    {
        var drink = Drink("Món 63.500", 63500);
        var settings = CopySettings();
        settings.Channels.Single(c => c.Name == "GrabFood").MarkupPercent = 5;
        Store.SaveSettings(settings);
        StaffOpensShift();
        var sales = SalesScreen();
        sales.SetChannel("GrabFood");
        sales.AddItem(Line(drink, "M", 1));
        Assert.That(sales.ChannelSurcharge, Is.EqualTo(4000), "5% of 63.500 = 3.175, rounded up to 1.000đ");
        Assert.That(sales.PayableTotal, Is.EqualTo(67500));
        Assert.That(Rejected(() => Store.Checkout(sales.CartItems, "Platform", 0, "app", discount: 1000, discountReason: "Khách quen", channel: "GrabFood")), Is.True, "No discount on app orders");
    }

    // ---- UC08: discounts ----

    [TestCase(13, 59, 0)]
    [TestCase(14, 0, 6000)]
    [TestCase(15, 59, 6000)]
    [TestCase(16, 0, 0)]
    public void TS08_01_GioVang(int hour, int minute, int expected)
    {
        var drink = Drink("Món 63.500", 63500);
        Store.SavePromotion(new Promotion { Name = "Giờ vàng", Percent = 10, IsActive = true, Start = new(14, 0, 0), End = new(16, 0, 0) });
        Assert.That(Store.PromotionsFor(new[] { Line(drink, "M", 1) }, Today.AddHours(hour).AddMinutes(minute)).Amount, Is.EqualTo(expected));
    }

    [Test]
    public void TS08_01_MuaHaiTangMotTinhMonReNhat()
    {
        var a = Drink("A", 30000); var b = Drink("B", 40000); var c = Drink("C", 50000);
        Store.SavePromotion(new Promotion { Name = "Mua 2 tặng 1", Type = "Mua X tặng Y", IsActive = true, Start = TimeSpan.Zero, End = new(23, 59, 0) });
        Assert.That(Store.PromotionsFor(new[] { Line(a, "M", 1), Line(b, "M", 1), Line(c, "M", 1) }, Today.AddHours(10)).Amount, Is.EqualTo(30000));
    }

    [Test]
    public void TS08_01_ComboTheoSoBoDu()
    {
        var a = Drink("A", 30000); var b = Drink("B", 40000);
        Store.SavePromotion(new Promotion { Name = "Combo", Type = "Combo", ComboPrice = 60000, ProductIds = { a.Id, b.Id }, IsActive = true, Start = TimeSpan.Zero, End = new(23, 59, 0) });
        Assert.That(Store.PromotionsFor(new[] { Line(a, "M", 2), Line(b, "M", 1) }, Today.AddHours(10)).Amount, Is.EqualTo(10000));
    }

    [Test]
    public void TS08_02_GiamTayCanLyDoVaDuyet()
    {
        var drink = Drink("Món 100", 100000);
        StaffOpensShift();
        Assert.That(Rejected(() => Store.Checkout(new[] { Line(drink, "M", 1) }, "Cash", 100000, "a", discount: 1000)), Is.True, "No reason");
        Assert.That(Rejected(() => Store.Checkout(new[] { Line(drink, "M", 1) }, "Cash", 100000, "b", discount: 1000, discountReason: "Khách quen")), Is.True, "Over the staff limit, not approved");
    }

    [TestCase(99000, true)]
    [TestCase(100000, false)]
    [TestCase(101000, false)]
    public void TS08_03_TongGiamPhaiNhoHonTamTinh(int discount, bool accepted)
    {
        var drink = Drink("Món 100", 100000);
        Store.OpenShift(0);
        Assert.That(Rejected(() => Store.Checkout(new[] { Line(drink, "M", 1) }, "Cash", 1000, "a", discount: discount, discountReason: "Khách quen")), Is.EqualTo(!accepted));
    }

    [Test]
    public void TS08_05_BienCaiDatGiamGia()
    {
        LoginAdmin();
        Assert.That(SettingRejected(s => s.CashierDiscountLimitPercent = 100), Is.False);
        Assert.That(SettingRejected(s => s.CashierDiscountLimitPercent = 101), Is.True);
        Assert.That(SettingRejected(s => s.StampsForReward = 0), Is.True);
        Assert.That(SettingRejected(s => s.StampsForReward = 1), Is.False);
        Assert.That(SettingRejected(s => s.StampsForReward = 50), Is.False);
        Assert.That(SettingRejected(s => s.StampsForReward = 51), Is.True);
        Assert.That(SettingRejected(s => s.StampRewardAmount = 999), Is.True);
        Assert.That(SettingRejected(s => s.StampRewardAmount = 1000), Is.False);
        Assert.That(SettingRejected(s => s.StampRewardAmount = 1000000), Is.False);
        Assert.That(SettingRejected(s => s.StampRewardAmount = 1000001), Is.True);
        LoginStaff();
        Assert.That(SettingRejected(_ => { }), Is.True, "Staff cannot change settings");
        Assert.That(Rejected(() => Store.SavePromotion(new Promotion { Name = "KM" })), Is.True);
    }

    // ---- UC09: payment ----

    [TestCase(0, false)]
    [TestCase(1, true)]
    [TestCase(99999, true)]
    [TestCase(100000, false)]
    public void TS09_03_PhanChuyenKhoanDonKetHop(int transfer, bool accepted)
    {
        var drink = Drink("Món 100", 100000);
        StaffOpensShift();
        Auth.ConfirmTransferByStaff(AuthService.PaymentApprovalAction("mixed", transfer));
        Assert.That(Rejected(() => Store.Checkout(new[] { Line(drink, "M", 1) }, "Mixed", 100000, "mixed", true, transferAmount: transfer)), Is.EqualTo(!accepted));
    }

    [Test]
    public void TS09_06_BamThanhToanHaiLanChiGhiMotDon()
    {
        StaffOpensShift();
        Sell("dup", 55000, Line(Menu(Coffee), "M", 1));
        int cups = Packaging(CupM).StockQuantity;
        Sell("dup", 55000, Line(Menu(Coffee), "M", 1));
        Assert.That(Store.CompletedOrders, Has.Count.EqualTo(1));
        Assert.That(Packaging(CupM).StockQuantity, Is.EqualTo(cups));
    }

    [Test]
    public void BUG04_NoiDungChuyenKhoanKhongDoiQuaNuaDem()
    {
        LoginAdmin();
        TestHost.Bank.SaveSettings(new BankSettings { BankId = "VCB", AccountNo = "0123456789", AccountName = "QUAN CA PHE" });
        CafeClock.UtcNow = () => new DateTimeOffset(2026, 12, 21, 16, 59, 0, TimeSpan.Zero); // 23:59 in Vietnam
        string memo = VietQRService.TransferMemo("abcd1234");
        Assert.That(memo, Is.EqualTo("CF2112ABCD"));
        CafeClock.UtcNow = () => new DateTimeOffset(2026, 12, 21, 17, 1, 0, TimeSpan.Zero); // 00:01 the next day
        Assert.That(TestHost.Bank.GenerateQRUrl(55000, memo), Does.Contain("des=" + memo), "The QR carries the text shown on screen");
    }

    [Test]
    public void BUG07_SizeChuaGanBaoBiBaoRoSizeNao()
    {
        LoginAdmin();
        var drink = Menu(Coffee);
        drink.Sizes.Add(new ProductSize { Name = "S", PackagingId = "" });
        Store.OpenShift(0);
        string error = ErrorOf(() => Store.ValidateCheckoutCart(new[] { Line(drink, "S", 1) }, MainViewModel.DefaultServiceType));
        Assert.That(error, Does.Contain("Size S").And.Contain("chưa gán loại ly"));
    }

    // ---- UC07, UC10: cancel and refund ----

    [Test]
    public void ST08_HuyDonKhongDongTraLyVaBaoBi()
    {
        LoginAdmin();
        var settings = CopySettings();
        settings.StampRewardAmount = 100000;
        Store.SaveSettings(settings);
        StaffOpensShift();
        Store.RegisterCustomer(Member, "Khách A");
        Store.Checkout(new[] { Line(Menu(Coffee), "M", 10) }, "Cash", 550000, "first", customerPhone: Member);
        int cups = Packaging(CupM).StockQuantity;
        var free = Store.Checkout(new[] { Line(Menu(Coffee), "M", 1) }, "Cash", 0, "free", customerPhone: Member, useReward: true);
        Assert.That(free.TotalAmount, Is.EqualTo(0));

        Cancel(free);
        Assert.That(free.IsCancelled, Is.True);
        Assert.That(Store.FindCustomer(Member)!.Stamps, Is.EqualTo(10), "The 10 stamps used are back, the new one is taken away");
        Assert.That(Packaging(CupM).StockQuantity, Is.EqualTo(cups));
        Assert.That(Rejected(() => Cancel(free)), Is.True, "Cannot cancel twice");
        Assert.That(Store.FindCustomer(Member)!.Stamps, Is.EqualTo(10));
    }

    [Test]
    public void ST08_HoanTienKhongDongVanBiTuChoi()
    {
        StaffOpensShift();
        var order = Sell("a", 55000, Line(Menu(Coffee), "M", 1));
        Assert.That(Rejected(() => Refund(order, 0)), Is.True, "Only cancelling a 0đ order may refund 0đ");
    }

    [Test]
    public void TS07_04_HuyDonDaDungUuDai()
    {
        StaffOpensShift();
        Store.RegisterCustomer(Member, "Khách A");
        Store.Checkout(new[] { Line(Menu(Coffee), "M", 10) }, "Cash", 550000, "first", customerPhone: Member);
        var order = Store.Checkout(new[] { Line(Menu(Coffee), "M", 2) }, "Cash", 90000, "second", customerPhone: Member, useReward: true);
        Cancel(order);
        Assert.That(Store.FindCustomer(Member)!.Stamps, Is.EqualTo(10));
        Assert.That(Store.FindCustomer(Member)!.TotalSpent, Is.EqualTo(550000));
    }

    [Test]
    public void TS10_02_HoanNhieuLanKhongVuotSoDaThu()
    {
        var drink = Drink("Món 100", 100000);
        StaffOpensShift();
        var order = Sell("a", 100000, Line(drink, "M", 1));
        Refund(order, 30000);
        Refund(order, 70000);
        Assert.That(Rejected(() => Refund(order, 1)), Is.True);
        Assert.That(order.TotalAmount, Is.EqualTo(100000), "The original receipt is not changed");
    }

    [Test]
    public void TS10_03_HoanTienMatVuotNganKeo()
    {
        var drink = Drink("Món 100", 100000);
        StaffOpensShift();
        var order = Sell("a", 100000, Line(drink, "M", 1));
        Cash("Out", 50000, "Mua đá");
        Assert.That(Rejected(() => Refund(order, 60000)), Is.True);
        LoginAdmin();
        Assert.That(Rejected(() => Store.RefundOrder("x", order.Id, 1000, "Khách trả món", "")), Is.True, "Only the shift's owner may refund");
    }

    [Test]
    public void TS10_04_HoanMotNuaThuHoiLyLamTronLen()
    {
        var drink = Drink("Món 30", 30000);
        StaffOpensShift();
        Store.RegisterCustomer(Member, "");
        var order = Store.Checkout(new[] { Line(drink, "M", 3) }, "Cash", 90000, "a", customerPhone: Member);
        int cups = Packaging(CupM).StockQuantity;
        Refund(order, 45000);
        Assert.That(Store.FindCustomer(Member)!.Stamps, Is.EqualTo(1), "2 of 3 stamps are taken back");
        Assert.That(Store.FindCustomer(Member)!.TotalSpent, Is.EqualTo(45000));
        Assert.That(Packaging(CupM).StockQuantity, Is.EqualTo(cups), "A refund does not put packaging back");
    }

    // ---- UC11: shifts ----

    [TestCase("-1", false)]
    [TestCase("0", true)]
    [TestCase("1", true)]
    [TestCase("100.5", false)]
    public void ST10_TienDauCaLaSoNguyenKhongAm(string amount, bool accepted)
    {
        LoginStaff();
        decimal cash = decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture);
        Assert.That(Rejected(() => Store.OpenShift(cash)), Is.EqualTo(!accepted));
        Assert.That(Store.CurrentShift.Status == "Open", Is.EqualTo(accepted));
    }

    [Test]
    public void ST10_TienDemCuoiCaLaSoNguyen()
    {
        StaffOpensShift();
        Assert.That(Rejected(() => Store.CloseShift(50.25m)), Is.True);
        Assert.That(Rejected(() => Store.CloseShift(50)), Is.False);
    }

    [Test]
    public void TS11_01_MotCaMoVaChiNguoiMoCaDuocBan()
    {
        StaffOpensShift();
        Assert.That(Rejected(() => Store.OpenShift(1)), Is.True, "One open shift at a time");
        LoginAdmin();
        Assert.That(Rejected(() => Sell("a", 55000, Line(Menu(Coffee), "M", 1))), Is.True);
        Assert.That(Rejected(() => Store.CloseShift(0)), Is.True);
    }

    [Test]
    public void TS11_02_TienDuKienVaChotCa()
    {
        var a = Drink("Món 630", 630000); var b = Drink("Món 200", 200000);
        LoginStaff();
        Store.OpenShift(500000);
        Refund(Sell("a", 630000, Line(a, "M", 1)), 63000);
        Cash("In", 50000, "Thu khác");
        Cash("Out", 20000, "Mua đá");
        Auth.ConfirmTransferByStaff(AuthService.PaymentApprovalAction("b", 200000));
        Store.Checkout(new[] { Line(b, "M", 1) }, "VietQR", 0, "b", true);
        Assert.That(Store.ExpectedCash, Is.EqualTo(1097000), "Transfers are not in the drawer");
        Store.CloseShift(1000000);
        Assert.That(Store.CurrentShift.Status, Is.EqualTo("Closed"), "Orders not handed over yet do not block closing");
        Assert.That(Store.CurrentShift.ExpectedCash, Is.EqualTo(1097000));
        Assert.That(Rejected(() => Store.CloseShift(1)), Is.True, "A closed shift cannot be changed");
    }

    [Test]
    public void TS11_04_BienThuChi()
    {
        LoginStaff();
        Store.OpenShift(100000);
        Assert.That(Rejected(() => Cash("In", 0, "a")), Is.True);
        Assert.That(Rejected(() => Cash("In", 1, "")), Is.True);
        Assert.That(Rejected(() => Cash("In", 1, new string('a', 300))), Is.False);
        Assert.That(Rejected(() => Cash("In", 1, new string('a', 301))), Is.True);
        Assert.That(Rejected(() => Store.RecordCash("no-approval", "In", 1, "a")), Is.True);
        Assert.That(Rejected(() => Cash("Out", 100002, "a")), Is.True, "The drawer has 100.001đ");
        Assert.That(Rejected(() => Cash("Out", 100001, "a")), Is.False);
    }

    // ---- UC12: members ----

    [Test]
    public void TS12_02_ChuanHoaSoDienThoai()
    {
        LoginStaff();
        Store.RegisterCustomer("0901 111.111", "");
        Assert.That(Store.Customers.Single().Phone, Is.EqualTo(Member));
        Assert.That(Store.Customers.Single().Name, Is.EqualTo("Khách 1111"));
        Assert.That(Rejected(() => Store.RegisterCustomer("84901111111", "Trùng")), Is.True, "Same number after normalising");
        Assert.That(Rejected(() => Store.RegisterCustomer("090111111", "9 số")), Is.True);
        Assert.That(Rejected(() => Store.RegisterCustomer("09011111112", "11 số")), Is.True);
    }

    [Test]
    public void TS12_03_DoiSoVaXoaHoSo()
    {
        StaffOpensShift();
        Store.RegisterCustomer(Member, "Khách A");
        var order = Store.Checkout(new[] { Line(Menu(Coffee), "M", 1) }, "Cash", 55000, "a", customerPhone: Member);
        Assert.That(Rejected(() => Store.UpdateCustomer(Member, "B")), Is.True, "Staff cannot edit");
        Assert.That(Rejected(() => Store.DeleteCustomer(Member)), Is.True, "Staff cannot delete");
        LoginAdmin();
        Store.UpdateCustomer(Member, "Khách B", "0902222222");
        Assert.That(order.CustomerPhone, Is.EqualTo("0902222222"));
        Store.DeleteCustomer("0902222222");
        Assert.That(Store.CompletedOrders, Has.Count.EqualTo(1), "Old orders stay");
    }

    [Test]
    public void TS12_04_TichLyKhongTinhTopping()
    {
        StaffOpensShift();
        Store.RegisterCustomer(Member, "");
        Store.Checkout(new[] { Line(Menu(Coffee), "M", 9) }, "Cash", 495000, "a", customerPhone: Member);
        var customer = Store.FindCustomer(Member)!;
        Assert.That(Store.CanUseReward(customer), Is.False, "9 stamps are not enough");
        var (drink, topping) = DrinkWithTopping();
        Store.Checkout(new[] { Line(drink, drink.Sizes[0].Name, 2, (topping.Name, 1)) }, "Cash", 900000, "b", customerPhone: Member);
        Assert.That(customer.Stamps, Is.EqualTo(11));
        Assert.That(Store.CanUseReward(customer), Is.True);
    }

    // ---- UC13, UC14: packaging and reports ----

    [Test]
    public void TS13_01_TaoBaoBi()
    {
        LoginAdmin();
        PackagingItem New(string name, int threshold) => new() { Id = "", Name = name, Unit = "Cái", WarningThreshold = threshold };
        Assert.That(Rejected(() => Store.SavePackagingItem(New(Packaging(CupM).Name.ToUpperInvariant(), 1))), Is.True, "Same name, different case");
        Assert.That(Rejected(() => Store.SavePackagingItem(New("Túi giấy", -1))), Is.True);
        Assert.That(Rejected(() => Store.SavePackagingItem(New("Túi giấy", 0))), Is.False);
    }

    [Test]
    public void TS13_04_KhongXoaBaoBiMacDinhHoacConTon()
    {
        LoginAdmin();
        Assert.That(Rejected(() => Store.DeletePackagingItem(CupM)), Is.True);
        Assert.That(Rejected(() => Store.DeletePackagingItem("pack-4")), Is.True);
    }

    [Test]
    public void TS14_02_DoanhThuThuanTruHuyVaHoanKyTruoc()
    {
        var drink = Drink("Món 100", 100000);
        StaffOpensShift();
        void At(int day) => CafeClock.UtcNow = () => new DateTimeOffset(2026, 12, day, 5, 0, 0, TimeSpan.Zero);
        At(20);
        var old = Sell("old", 100000, Line(drink, "M", 1));
        At(21);
        Sell("a", 200000, Line(drink, "M", 2));
        Cancel(Sell("b", 100000, Line(drink, "M", 1)));
        Refund(old, 40000);
        LoginAdmin();
        var day = new DateTime(2026, 12, 21);
        var report = ReportService.Build(Auth, Store.CompletedOrders, day, day, null, Store.Refunds, Store.CashEntries);
        Assert.That(report.Revenue, Is.EqualTo(300000));
        Assert.That(report.Refunded, Is.EqualTo(140000));
        Assert.That(report.NetRevenue, Is.EqualTo(160000), "The cancelled order is not taken off twice");
    }

    [Test]
    public void BUG08_HoanDonKetHopTachTienMatVaChuyenKhoan()
    {
        var drink = Drink("Món 100", 100000);
        StaffOpensShift();
        Auth.ConfirmTransferByStaff(AuthService.PaymentApprovalAction("m", 60000));
        var order = Store.Checkout(new[] { Line(drink, "M", 1) }, "Mixed", 40000, "m", true, transferAmount: 60000);
        Refund(order, 70000, "FT0001");
        LoginAdmin();
        var report = ReportService.Build(Auth, Store.CompletedOrders, Today, Today, null, Store.Refunds);
        Assert.That(report.CashRefunded, Is.EqualTo(40000));
        Assert.That(report.TransferRefunded, Is.EqualTo(30000));
    }
}
