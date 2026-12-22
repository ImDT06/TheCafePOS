using TheCafePOS_WPF.Models;
using TheCafePOS_WPF.Services;
using TheCafePOS_WPF.ViewModels;

// Held orders and what the next customer gets (Test Specification TS04-04, TS04-05, TS05-02, TS13-05).
// Defects ST-05, ST-06 and ST-07 of the Lab4 defect log were found and are retested here.
[TestFixture, FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class DonGiuTests : SystemTestBase
{
    private const string Coffee = "Americano Nóng", CupM = "pack-1", MemberA = "0901111111";

    private MainViewModel StartSelling()
    {
        StaffOpensShift();
        Store.RegisterCustomer(MemberA, "Khách A");
        return SalesScreen();
    }

    private static void Recall(MainViewModel sales) =>
        sales.RecallHeldOrder(TestHost.Holds.RecallOrder(TestHost.Holds.HeldOrders[0].Id)!);

    [Test]
    public void ST05_GiuDonXongKhachSauKhongDinhThanhVien()
    {
        var sales = StartSelling();
        sales.AddItem(Line(Menu(Coffee), "M", 1));
        sales.SetCustomer(MemberA);
        sales.HoldCurrentOrder();
        Assert.That(sales.CustomerPhone, Is.Empty, "The new cart has no member");

        sales.AddItem(Line(Menu(Coffee), "M", 3));
        var order = SellCash(sales, 200000);
        Assert.That(order.CustomerPhone, Is.Empty);
        Assert.That(Store.FindCustomer(MemberA)!.Stamps, Is.EqualTo(0), "Member A gets no stamps for someone else's drinks");
    }

    [Test]
    public void ST05_GoiLaiDonGiuConDungThanhVien()
    {
        var sales = StartSelling();
        sales.AddItem(Line(Menu(Coffee), "M", 2));
        sales.SetCustomer(MemberA);
        sales.HoldCurrentOrder();
        ReopenApp();
        LoginStaff();
        sales = SalesScreen();
        Recall(sales);
        Assert.That(sales.CustomerPhone, Is.EqualTo(MemberA), "The member is kept with the held order, also after a restart");
        SellCash(sales, 200000);
        Assert.That(Store.FindCustomer(MemberA)!.Stamps, Is.EqualTo(2));
    }

    [Test]
    public void ST05_GoiLaiDonGiuCuaKhachDaXoa()
    {
        var sales = StartSelling();
        sales.AddItem(Line(Menu(Coffee), "M", 1));
        sales.SetCustomer(MemberA);
        sales.HoldCurrentOrder();
        LoginAdmin();
        Store.DeleteCustomer(MemberA);
        LoginStaff();
        Recall(sales);
        Assert.That(sales.CustomerPhone, Is.Empty, "A deleted member is dropped so the order can still be paid");
        Assert.That(SellCash(sales, 55000).TotalAmount, Is.EqualTo(55000));
    }

    [Test]
    public void ST05_XoaGioThiBoThanhVien()
    {
        var sales = StartSelling();
        sales.AddItem(Line(Menu(Coffee), "M", 1));
        sales.SetCustomer(MemberA);
        sales.ClearCart();
        Assert.That(sales.CustomerPhone, Is.Empty);
    }

    [Test]
    public void ST06_GiuDonGrabFoodXongKhachTaiQuayDungGia()
    {
        var sales = StartSelling();
        sales.SetChannel("GrabFood");
        sales.AddItem(Line(Menu(Coffee), "M", 1));
        decimal appPrice = sales.PayableTotal;
        Assert.That(appPrice, Is.GreaterThan(55000), "The app channel adds its markup");
        sales.HoldCurrentOrder();

        sales.AddItem(Line(Menu(Coffee), "M", 1));
        Assert.That(sales.Channel, Is.EqualTo(StoreSettings.Counter));
        Assert.That(sales.PayableTotal, Is.EqualTo(55000), "A counter customer pays the counter price");
        SellCash(sales, 55000);
        sales.StartNewOrder();

        Recall(sales);
        Assert.That(sales.Channel, Is.EqualTo("GrabFood"), "The recalled order keeps its channel");
        Assert.That(sales.PayableTotal, Is.EqualTo(appPrice));
    }

    [Test]
    public void ST07_GoiLaiDonTaiChoKhongTruBaoBi()
    {
        var sales = StartSelling();
        sales.SetServiceType(MainViewModel.DineIn);
        sales.AddItem(Line(Menu(Coffee), "M", 1));
        sales.HoldCurrentOrder();
        Assert.That(sales.IsTakeAway, Is.True, "The next order starts as take-away");
        sales.AddItem(Line(Menu(Coffee), "M", 1));
        SellCash(sales, 55000);
        sales.StartNewOrder();

        int cups = Packaging(CupM).StockQuantity;
        Recall(sales);
        var order = SellCash(sales, 55000);
        Assert.That(order.ServiceType, Is.EqualTo(MainViewModel.DineIn));
        Assert.That(Packaging(CupM).StockQuantity, Is.EqualTo(cups), "Dine-in uses the shop's own cups");
    }

    [Test]
    public void TS04_04_DonGiuChuaTruKhoChuaVaoDoanhThu()
    {
        var sales = StartSelling();
        int cups = Packaging(CupM).StockQuantity;
        sales.AddItem(Line(Menu(Coffee), "M", 2));
        sales.HoldCurrentOrder();
        Assert.That(Packaging(CupM).StockQuantity, Is.EqualTo(cups));
        Assert.That(Store.CompletedOrders, Is.Empty);
        Recall(sales);
        Assert.That(sales.Subtotal, Is.EqualTo(110000));
    }

    [Test]
    public void TS05_02_TachHaiTrongBaDong()
    {
        var sales = StartSelling();
        sales.AddItem(Line(Menu(Coffee), "M", 1));
        sales.AddItem(Line(Menu("Americano Classic"), "M", 1));
        sales.AddItem(Line(Menu(Coffee), "M", 2));
        Assert.That(sales.SplitBill(sales.CartItems.Take(2).ToList()), Is.Null);
        Assert.That(sales.CartItems, Has.Count.EqualTo(1));
        Assert.That(TestHost.Holds.HeldOrders[0].Items, Has.Count.EqualTo(2));
    }

    [Test]
    public void TS05_02_DonGiuDaXoaKhongMoLaiDuoc()
    {
        var sales = StartSelling();
        sales.AddItem(Line(Menu(Coffee), "M", 1));
        sales.HoldCurrentOrder();
        string id = TestHost.Holds.HeldOrders[0].Id;
        Assert.That(TestHost.Holds.DiscardOrder(id), Is.True);
        Assert.That(TestHost.Holds.RecallOrder(id), Is.Null);
    }
}
