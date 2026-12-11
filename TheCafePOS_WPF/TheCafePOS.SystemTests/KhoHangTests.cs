using TheCafePOS_WPF.Services;
using TheCafePOS_WPF.ViewModels;

// Sheet KhoHang of Lab1_POS v1.3. KH-01 and KH-08 check the preview line of the stock dialog, so they are
// run by hand; the others check what each stock operation and each sale does to the packaging stock.
[TestFixture, FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class KhoHangTests : SystemTestBase
{
    private const string CupM = "pack-1", Lid = "pack-3", Straw = "pack-5", CupXL = "pack-xl", Bag = "pack-4";
    private const string QuantityRule = "Nhập kho và hao hụt cần số dương; kiểm kê cần số không âm; điều chỉnh cần số khác 0.";

    private int Stock(string id) => Packaging(id).StockQuantity;

    [Test]
    public void KH_02_NhapKhoSoLuong0()
    {
        LoginAdmin();
        Assert.That(ErrorOf(() => Store.UpdateStock(CupM, "Nhập kho", 0, "Thử")), Is.EqualTo(QuantityRule));
        Assert.That(Stock(CupM), Is.EqualTo(1200));
    }

    [Test]
    public void KH_03_HaoHutSoDuong()
    {
        LoginAdmin();
        Store.UpdateStock(CupM, DataStoreService.WasteMovement, 5, "Ly bị móp");
        Assert.That(Stock(CupM), Is.EqualTo(1195));
        var move = Store.StockMovements.Last(m => m.PackagingId == CupM);
        Assert.That((move.Type, move.Change, move.Reason), Is.EqualTo(("Hao hụt", -5, "Ly bị móp")));
    }

    [Test]
    public void KH_04_HaoHutBangDungTon()
    {
        LoginAdmin();
        Store.UpdateStock(CupM, DataStoreService.WasteMovement, Stock(CupM), "Kiểm tra biên");
        Assert.That(Stock(CupM), Is.EqualTo(0));
    }

    [Test]
    public void KH_05_HaoHutVuotTon1()
    {
        LoginAdmin();
        Store.UpdateStock(CupM, "Kiểm kê", 0, "Chuẩn bị");
        Assert.That(ErrorOf(() => Store.UpdateStock(CupM, DataStoreService.WasteMovement, 1, "Thử")),
            Is.EqualTo("Tồn kho sau thay đổi phải từ 0 đến 2.147.483.647."));
        Assert.That(Stock(CupM), Is.EqualTo(0));
    }

    [Test]
    public void KH_06_KiemKeDatLaiTon()
    {
        LoginAdmin();
        Store.UpdateStock(CupM, "Kiểm kê", 0, "Chuẩn bị");
        Store.UpdateStock(CupM, "Kiểm kê", 1200, "Đếm cuối ngày");
        Assert.That(Stock(CupM), Is.EqualTo(1200), "Set to exactly 1200, not added");
    }

    [Test]
    public void KH_07_KiemKeBang0()
    {
        LoginAdmin();
        Store.UpdateStock(Bag, "Kiểm kê", 0, "Hết túi");
        Assert.That(Packaging(Bag).Name, Is.EqualTo("Túi Đôi Mang Đi"));
        Assert.That(Stock(Bag), Is.EqualTo(0));
    }

    [Test]
    public void KH_09_DieuChinhBang0()
    {
        LoginAdmin();
        Assert.That(ErrorOf(() => Store.UpdateStock(CupM, "Điều chỉnh", 0, "Thử")), Is.EqualTo(QuantityRule));
        Assert.That(Stock(CupM), Is.EqualTo(1200));
    }

    [Test]
    public void KH_10_BoTrongLyDo()
    {
        LoginAdmin();
        Assert.That(ErrorOf(() => Store.UpdateStock(CupM, "Nhập kho", 10, "")),
            Is.EqualTo("Vui lòng nhập lý do hoặc thông tin phiếu nhập/kiểm kê."));
        Assert.That(Stock(CupM), Is.EqualTo(1200));
    }

    [Test]
    public void KH_11_TonLonHonNguong1()
    {
        LoginAdmin();
        Assert.That(Packaging(CupXL).WarningThreshold, Is.EqualTo(50));
        Store.UpdateStock(CupXL, "Kiểm kê", 51, "Kiểm tra biên");
        Assert.That(Packaging(CupXL).IsLowStock, Is.False, "Row is not highlighted");
    }

    [Test]
    public void KH_12_TonBangNguong()
    {
        LoginAdmin();
        Store.UpdateStock(CupXL, "Kiểm kê", 51, "Kiểm tra biên");
        int lowBefore = Store.PackagingInventory.Count(p => p.IsLowStock);
        Store.UpdateStock(CupXL, "Kiểm kê", 50, "Kiểm tra biên");
        Assert.That(Packaging(CupXL).IsLowStock, Is.True, "Row is highlighted");
        Assert.That(Store.PackagingInventory.Count(p => p.IsLowStock), Is.EqualTo(lowBefore + 1), "The summary count goes up by 1");
    }

    private MainViewModel TwoAmericanos(string serviceType, int cups = 2)
    {
        StaffOpensShift();
        var sales = SalesScreen();
        sales.SetServiceType(serviceType);
        for (int i = 0; i < cups; i++) sales.QuickAdd(Menu("Americano Nóng"));
        return sales;
    }

    [Test]
    public void KH_13_BanMangDiTruBaoBi()
    {
        var before = new[] { CupM, Lid, Straw }.ToDictionary(id => id, Stock);
        var order = SellCash(TwoAmericanos(MainViewModel.DefaultServiceType), 200000);
        Assert.That(order.ServiceType, Is.EqualTo("Mang đi"));
        foreach (var id in before.Keys) Assert.That(Stock(id), Is.EqualTo(before[id] - 2), Packaging(id).Name);
        Assert.That(Store.StockMovements.Count(m => m.OrderId == order.Id), Is.EqualTo(3), "One stock line per packaging for this order");
    }

    [Test]
    public void KH_14_BanTaiChoKhongTruBaoBi()
    {
        var before = new[] { CupM, Lid, Straw }.ToDictionary(id => id, Stock);
        SellCash(TwoAmericanos(MainViewModel.DineIn), 200000);
        foreach (var id in before.Keys) Assert.That(Stock(id), Is.EqualTo(before[id]), Packaging(id).Name);
    }

    [Test]
    public void KH_15_BanDungBangSoLyCon()
    {
        LoginAdmin();
        Store.UpdateStock(CupM, "Kiểm kê", 2, "Kiểm tra biên");
        SellCash(TwoAmericanos(MainViewModel.DefaultServiceType), 200000);
        Assert.That(Stock(CupM), Is.EqualTo(0));
    }

    [Test]
    public void KH_16_BanVuotSoLyCon1()
    {
        LoginAdmin();
        Store.UpdateStock(CupM, "Kiểm kê", 2, "Kiểm tra biên");
        var sales = TwoAmericanos(MainViewModel.DefaultServiceType, cups: 3);
        Assert.That(sales.BeginCheckout(), Is.False, "Payment does not start");
        Assert.That(sales.CheckoutError, Is.EqualTo("Không đủ Vỏ Ly Size M (500ml): cần 3, còn 2. Giảm số lượng hoặc nhập thêm kho."));
        Assert.That(Stock(CupM), Is.EqualTo(2));
    }
}
