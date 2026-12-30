using System.IO.Compression;
using System.Xml;
using TheCafePOS_WPF.Models;
using TheCafePOS_WPF.Services;

/// <summary>Extra unit tests of 30/12/2026 for functions Lab2 did not cover: phone normalisation, VAT, the golden-hour
/// discount, the loyalty reward, weak PINs, the Excel writer and the price a held cart is charged at.
/// Each case names the SRS requirement it checks.</summary>
[TestFixture]
public class KiemThuDonViBoSung3012Tests
{
    // ---- DataStoreService.NormalizePhone (FR-12.02) ----

    [TestCase("0901111111", "0901111111")]
    [TestCase("0901 111.111", "0901111111")]
    [TestCase("+84 901 111 111", "0901111111")]
    [TestCase("84901111111", "0901111111")]
    public void FR12_02_NormalizePhone_ChuanHoaHopLe(string input, string expected) =>
        Assert.That(DataStoreService.NormalizePhone(input), Is.EqualTo(expected));

    [TestCase("")]
    [TestCase("090111111")]      // 9 digits
    [TestCase("09011111111")]    // 11 digits, not 84
    [TestCase("1901111111")]     // does not start with 0
    [TestCase("840901111111")]   // 12 digits
    public void FR12_02_NormalizePhone_TuChoiSoSai(string input) =>
        Assert.Throws<InvalidOperationException>(() => DataStoreService.NormalizePhone(input));

    [Test]
    public void FR12_02_NormalizePhone_NullKhongNemNullReference() =>
        Assert.Throws<InvalidOperationException>(() => DataStoreService.NormalizePhone(null!));

    // ---- DataStoreService.VatFor (BR-01) ----

    [TestCase(100000, 10, false, 10000)]
    [TestCase(110000, 10, true, 10000)]
    [TestCase(55000, 8, true, 4074)]   // 4.074,07 → 4.074
    [TestCase(15, 10, false, 2)]       // 1,5 → 2 (half away from zero)
    [TestCase(0, 10, false, 0)]
    [TestCase(100000, 0, false, 0)]
    public void BR01_VatFor(int net, int percent, bool included, int expected) =>
        Assert.That(DataStoreService.VatFor(net, percent, included), Is.EqualTo(expected));

    // ---- DataStoreService.PromotionDiscount (FR-08.01: rounded down to 1.000đ) ----

    [TestCase(63500, 10, 6000)]
    [TestCase(999, 50, 0)]
    [TestCase(100000, 99, 99000)]
    [TestCase(19999, 10, 1000)]
    public void FR08_01_PromotionDiscount_LamTronXuong(int subtotal, int percent, int expected) =>
        Assert.That(DataStoreService.PromotionDiscount(new Promotion { Percent = percent }, subtotal), Is.EqualTo(expected));

    [Test]
    public void FR08_01_PromotionDiscount_KhongCoKhuyenMai() =>
        Assert.That(DataStoreService.PromotionDiscount(null, 100000), Is.EqualTo(0));

    // ---- AuthService.IsValidPin / IsWeakPin (FR-02.06) ----

    [TestCase("123", false)]
    [TestCase("2468", true)]
    [TestCase("246813", true)]
    [TestCase("2468135", false)]
    [TestCase("24a8", false)]
    public void FR02_06_IsValidPin(string pin, bool valid) => Assert.That(AuthService.IsValidPin(pin), Is.EqualTo(valid));

    [TestCase("1111", true)]
    [TestCase("1234", true)]
    [TestCase("9876", true)]
    [TestCase("456789", true)]
    [TestCase("543210", true)]
    [TestCase("2468", false)]
    [TestCase("1235", false)]
    public void FR02_06_IsWeakPin(string pin, bool weak) => Assert.That(AuthService.IsWeakPin(pin), Is.EqualTo(weak));

    // ---- XlsxWriter.Write (FR-14.04: the exported file must open) ----

    private static string Entry(string path, string name)
    {
        using var zip = ZipFile.OpenRead(path);
        using var reader = new StreamReader(zip.GetEntry(name)!.Open());
        return reader.ReadToEnd();
    }

    private static string Export(string sheetName, params object?[] row)
    {
        string path = Path.Combine(Path.GetTempPath(), "thecafepos-xlsx-" + Guid.NewGuid().ToString("N") + ".xlsx");
        XlsxWriter.Write(path, new[] { (sheetName, (IReadOnlyList<string>)new[] { "Cột" }, (IEnumerable<object?[]>)new[] { row }) });
        return path;
    }

    /// <summary>Excel does not accept a sheet name with [ ] : * ? / \ ; the writer is meant to strip them.</summary>
    [TestCase("Doanh thu 12/2026")]
    [TestCase("Thu:Chi")]
    public void FR14_04_TenSheetBoKyTuKhongHopLe(string name)
    {
        string path = Export(name, "a");
        var workbook = new XmlDocument();
        workbook.LoadXml(Entry(path, "xl/workbook.xml"));
        string saved = workbook.GetElementsByTagName("sheet")[0]!.Attributes!["name"]!.Value;
        Assert.That(saved.IndexOfAny("[]:*?/\\".ToCharArray()), Is.EqualTo(-1), $"Sheet name saved as \"{saved}\"");
    }

    [Test]
    public void FR14_04_TenSheetDaiCatCon31KyTu()
    {
        string path = Export(new string('a', 40), "a");
        Assert.That(Entry(path, "xl/workbook.xml"), Does.Contain("name=\"" + new string('a', 31) + "\""));
    }

    [Test]
    public void FR14_04_ChuTiengVietVaKyTuDacBietDungNguyen()
    {
        string path = Export("Đơn hàng", "Trà & bánh <ngon> \"Đặc biệt\"");
        var sheet = new XmlDocument();
        sheet.LoadXml(Entry(path, "xl/worksheets/sheet1.xml"));
        Assert.That(sheet.GetElementsByTagName("t")[1]!.InnerText, Is.EqualTo("Trà & bánh <ngon> \"Đặc biệt\""));
    }

    /// <summary>A reason pasted with a control character (here U+0001) must not make the sheet unreadable XML.</summary>
    [Test]
    public void FR14_04_KyTuDieuKhienKhongLamHongFile()
    {
        string path = Export("Hoàn tiền", "Khách trả\u0001món");
        var sheet = new XmlDocument();
        Assert.DoesNotThrow(() => sheet.LoadXml(Entry(path, "xl/worksheets/sheet1.xml")));
    }

    // ---- DataStoreService.Checkout: price of a cart line (FR-03.03, FR-05.03) ----

    /// <summary>FR-03.03: each order line stores the price at the time of payment, and FR-05.03 recalculates the
    /// subtotal when a held cart is opened again. A line put in the cart at 25.000đ and paid after the owner
    /// raised the price to 30.000đ is charged 30.000đ.</summary>
    [Test]
    public void FR03_03_DonGiaLayTaiThoiDiemThanhToan()
    {
        using var host = new TestHost();
        var store = host.Store;
        var coffee = new Product { Id = "cfs", CategoryId = store.Categories.First(c => c.IsActive).Id, Name = "Cà phê sữa", BasePrice = 25000 };
        store.SaveProduct(coffee);
        var line = OrderConfigurationService.Create(coffee, "M", coffee.DefaultSugar, coffee.DefaultIce, 1, Array.Empty<(string, int)>(), "", store.Products);

        coffee.BasePrice = 30000;
        store.SaveProduct(coffee);
        store.OpenShift(0);
        var order = store.Checkout(new[] { line }, "Cash", 30000, "price-check", serviceType: "Tại chỗ");

        Assert.That(order.Items[0].UnitPrice, Is.EqualTo(30000));
    }

    /// <summary>FR-03.03, FR-09.04: a cart line whose price does not match the menu (25.000đ item stored at 1.000đ)
    /// is not accepted as it is.</summary>
    [Test]
    public void FR03_03_DongGioSaiGiaKhongDuocChapNhan()
    {
        using var host = new TestHost();
        var store = host.Store;
        var coffee = new Product { Id = "cfs", CategoryId = store.Categories.First(c => c.IsActive).Id, Name = "Cà phê sữa", BasePrice = 25000 };
        store.SaveProduct(coffee);
        store.OpenShift(0);
        var line = new OrderItem { ProductId = coffee.Id, ProductName = coffee.Name, Size = "M", Quantity = 1, BasePrice = 1000, IsBeverage = true };

        Order? order = null;
        try { order = store.Checkout(new[] { line }, "Cash", 25000, "forged", serviceType: "Tại chỗ"); }
        catch (InvalidOperationException) { }
        Assert.That(order is null || order.Items[0].UnitPrice == 25000, Is.True,
            $"The order was saved at {order?.Items[0].UnitPrice:N0}đ for a 25.000đ item");
    }
}
