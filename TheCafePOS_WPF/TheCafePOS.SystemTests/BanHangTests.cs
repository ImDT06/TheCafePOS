using TheCafePOS_WPF.ViewModels;

// Sheet BanHang of Lab1_POS v1.3, signed in as staff. BH-09, 12–15, 20–23, 25 and 28 check the option
// dialog, menus, prompts or toasts, so they are run by hand on the app.
[TestFixture, FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class BanHangTests : SystemTestBase
{
    private static readonly string[] Americanos = { "Americano Classic", "Americano Nóng", "Americano Yuzu" };

    private MainViewModel StaffSalesScreen()
    {
        LoginStaff();
        var sales = SalesScreen();
        sales.SelectCategory(MainViewModel.AllCategories);
        return sales;
    }

    [Test]
    public void BH_01_TimDungTenMon() =>
        Assert.That(StaffSalesScreen().FilterProducts("Americano").Select(p => p.Name), Is.EquivalentTo(Americanos));

    [Test]
    public void BH_02_TimKhongPhanBietHoaThuong() =>
        Assert.That(StaffSalesScreen().FilterProducts("AMERICANO").Select(p => p.Name), Is.EquivalentTo(Americanos));

    [Test]
    public void BH_03_KhoangTrangHaiDauDuocBoQua() =>
        Assert.That(StaffSalesScreen().FilterProducts("  americano  ").Select(p => p.Name), Is.EquivalentTo(Americanos));

    [Test]
    public void BH_04_KhongTimThayMon()
    {
        var sales = StaffSalesScreen();
        sales.SearchText = "xyz123";
        Assert.That(sales.HasNoProducts, Is.True, "Shows the empty state \"Không tìm thấy món\"");
        sales.ResetMenuFilter();   // "Xem tất cả món"
        Assert.That(sales.SearchText, Is.Empty);
        Assert.That(sales.HasNoProducts, Is.False, "All products are listed again");
    }

    [Test]
    public void BH_05_KyTuDacBiet()
    {
        var sales = StaffSalesScreen();
        Assert.DoesNotThrow(() => sales.SearchText = "@#$%'");
        Assert.That(sales.HasNoProducts, Is.True);
    }

    [Test]
    public void BH_06_TimTrongDanhMucKhac()
    {
        var sales = StaffSalesScreen();
        sales.SelectCategory(CategoryNamed("Trà Trái Cây").Id);
        Assert.That(sales.FilterProducts("americano"), Is.Empty, "Search stays inside the selected category");
    }

    [Test]
    public void BH_07_ThemMon1SizeBangMotLanChon()
    {
        var sales = StaffSalesScreen();
        var line = sales.QuickAdd(Menu("Americano Nóng"));
        Assert.That(sales.CartItems, Has.Count.EqualTo(1));
        Assert.That(line.Quantity, Is.EqualTo(1));
        Assert.That(line.TotalPrice, Is.EqualTo(55000));
    }

    [Test]
    public void BH_08_ChonLaiCungMonThiTangSoLuong()
    {
        var sales = StaffSalesScreen();
        sales.QuickAdd(Menu("Americano Nóng"));
        sales.QuickAdd(Menu("Americano Nóng"));
        Assert.That(sales.CartItems, Has.Count.EqualTo(1), "No duplicate line");
        Assert.That(sales.CartItems[0].Quantity, Is.EqualTo(2));
        Assert.That(sales.Subtotal, Is.EqualTo(110000));
    }

    [Test]
    public void BH_10_ChonSizeL()
    {
        var caPheMuoi = AddCaPheMuoi();
        var sales = StaffSalesScreen();
        sales.AddItem(Line(caPheMuoi, "L", 1));
        Assert.That(sales.CartItems.Single().Size, Is.EqualTo("L"));
        Assert.That(sales.CartItems.Single().TotalPrice, Is.EqualTo(50000), "45.000 + 5.000");
    }

    [Test]
    public void BH_11_ChonSizeXL2Ly()
    {
        var caPheMuoi = AddCaPheMuoi();
        var sales = StaffSalesScreen();
        sales.AddItem(Line(caPheMuoi, "XL", 2));
        var line = sales.CartItems.Single();
        Assert.That((line.Size, line.Quantity, line.TotalPrice), Is.EqualTo(("XL", 2, 110000m)), "2 × 55.000");
    }

    [Test]
    public void BH_16_TangSoLuongBangNutCong()
    {
        var sales = StaffSalesScreen();
        var line = sales.QuickAdd(Menu("Americano Nóng"));
        sales.IncreaseQuantityCommand.Execute(line);
        Assert.That(line.Quantity, Is.EqualTo(2));
        Assert.That(sales.Subtotal, Is.EqualTo(110000));
    }

    [Test]
    public void BH_17_GiamSoLuongBangNutTru()
    {
        var sales = StaffSalesScreen();
        var line = sales.QuickAdd(Menu("Americano Nóng"));
        sales.IncreaseQuantityCommand.Execute(line);
        sales.DecreaseQuantityCommand.Execute(line);
        Assert.That(line.Quantity, Is.EqualTo(1));
        Assert.That(sales.Subtotal, Is.EqualTo(55000));
    }

    [Test]
    public void BH_18_NhanNutTruKhiSoLuongLa1()
    {
        var sales = StaffSalesScreen();
        var line = sales.QuickAdd(Menu("Americano Nóng"));
        sales.DecreaseQuantityCommand.Execute(line);
        Assert.That(line.Quantity, Is.EqualTo(1));
        Assert.That(sales.CartItems, Does.Contain(line), "The line is not removed");
    }

    [Test]
    public void BH_19_XoaMonVaHoanTac()
    {
        var sales = StaffSalesScreen();
        var messages = new List<PosMessage>();
        sales.MessageRaised += (_, m) => messages.Add(m);
        var line = sales.QuickAdd(Menu("Americano Nóng"));
        sales.IncreaseQuantityCommand.Execute(line);
        sales.RemoveItemCommand.Execute(line);
        Assert.That(sales.CartItems, Is.Empty);
        var removed = messages.Last();
        Assert.That((removed.Text, removed.ActionLabel), Is.EqualTo(("Đã xóa 2× Americano Nóng", "Hoàn tác")));
        removed.Action!();
        Assert.That(sales.CartItems.Single().Quantity, Is.EqualTo(2), "Undo brings the line back with quantity 2");
    }

    [Test]
    public void BH_24_Them1Topping()
    {
        var line = Line(Menu("Americano Nóng"), "M", 1, ("Shot Espresso", 1));
        Assert.That(line.Toppings, Is.EqualTo(new[] { "1 × Shot Espresso" }));
        Assert.That(line.TotalPrice, Is.EqualTo(65000), "55.000 + 10.000");
    }

    [Test]
    public void BH_26_SizeLonCoToppingNhieuLy()
    {
        var line = Line(Menu("Americano Classic"), "L", 2, ("Shot Espresso", 1));
        Assert.That(line.TotalPrice, Is.EqualTo(150000), "(49.000 + 16.000 + 10.000) × 2");
    }

    [Test]
    public void BH_27_SizeNhoKhongToppingNhieuLy()
    {
        var line = Line(Menu("Americano Classic"), "S", 3);
        Assert.That(line.TotalPrice, Is.EqualTo(147000), "49.000 × 3");
    }

    [Test]
    public void BH_29_BoHetTopping()
    {
        var sales = StaffSalesScreen();
        var withTopping = Line(Menu("Americano Nóng"), "M", 1, ("Shot Espresso", 1));
        sales.AddItem(withTopping);
        sales.ReplaceItem(withTopping, Line(Menu("Americano Nóng"), "M", 1));   // "Sửa tùy chọn", Shot Espresso back to 0
        var line = sales.CartItems.Single();
        Assert.That(line.Toppings, Is.Empty);
        Assert.That(line.TotalPrice, Is.EqualTo(55000));
    }

    [Test]
    public void BH_30_MonKhongCauHinhTopping()
    {
        var caPheMuoi = AddCaPheMuoi();
        Assert.That(caPheMuoi.AllowedToppingIds, Is.Empty, "The option dialog has no topping section");
        Assert.That(caPheMuoi.Sizes.Select(s => s.Name), Is.EqualTo(new[] { "M", "L", "XL" }), "Only size, sugar, ice and note to choose");
    }
}
