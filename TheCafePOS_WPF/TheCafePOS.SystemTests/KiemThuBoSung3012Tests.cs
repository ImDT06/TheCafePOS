using TheCafePOS_WPF.Core;
using TheCafePOS_WPF.Models;
using TheCafePOS_WPF.Services;
using TheCafePOS_WPF.ViewModels;

// Extra system tests of 30/12/2026 on areas the earlier rounds covered thinly: member profiles that are
// deleted or renumbered, promotion validity dates and packaging still used by an order. Named after the
// requirement (FR) of the SRS they check.
[TestFixture, FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class KiemThuBoSung3012Tests : SystemTestBase
{
    private const string Coffee = "Americano Nóng", Member = "0901111111", NewNumber = "0903333333";
    private int _slip;

    [TearDown]
    public void RestoreClock() => CafeClock.UtcNow = () => DateTimeOffset.UtcNow;

    private static bool Rejected(Action action)
    {
        try { action(); return false; }
        catch (InvalidOperationException) { return true; }
    }

    private void Refund(Order order, decimal amount)
    {
        string id = "refund-" + ++_slip;
        Auth.Approve("admin", "admin123", DataStoreService.RefundAction(id, order.Id, amount, "Khách trả món", ""));
        Store.RefundOrder(id, order.Id, amount, "Khách trả món", "");
    }

    private Order SellToMember(string id, int cups, string phone) =>
        Store.Checkout(new[] { Line(Menu(Coffee), "M", cups) }, "Cash", 55000m * cups, id, customerPhone: phone);

    // ---- UC12 + UC10: members and refunds ----

    /// <summary>FR-12.03, FR-10.04: a deleted profile loses its stamps; refunding one of its old orders must not
    /// take stamps or spending from a new profile that later registers the same number.</summary>
    [Test]
    public void FR12_03_HoanDonCuSauKhiXoaVaDangKyLaiKhongTruHoSoMoi()
    {
        StaffOpensShift();
        Store.RegisterCustomer(Member, "Khách cũ");
        var oldOrder = SellToMember("old", 3, Member);
        LoginAdmin();
        Store.DeleteCustomer(Member);
        LoginStaff();
        Store.RegisterCustomer(Member, "Khách mới");
        SellToMember("new", 2, Member);
        Assert.That(Store.FindCustomer(Member)!.Stamps, Is.EqualTo(2), "Precondition: the new profile has 2 stamps");

        Refund(oldOrder, oldOrder.TotalAmount);

        var profile = Store.FindCustomer(Member)!;
        Assert.Multiple(() =>
        {
            Assert.That(profile.Stamps, Is.EqualTo(2), "The new profile keeps the stamps it earned itself");
            Assert.That(profile.TotalSpent, Is.EqualTo(110000), "The new profile keeps its own spending");
        });
    }

    /// <summary>FR-12.03: refunding an old order of a deleted member with no new profile still works.</summary>
    [Test]
    public void FR12_03_HoanDonCuaKhachDaXoa()
    {
        StaffOpensShift();
        Store.RegisterCustomer(Member, "Khách A");
        var order = SellToMember("a", 2, Member);
        LoginAdmin();
        Store.DeleteCustomer(Member);
        LoginStaff();
        Assert.That(Rejected(() => Refund(order, order.TotalAmount)), Is.False);
        Assert.That(order.CustomerPhone, Is.EqualTo(Member), "The old order keeps its phone");
    }

    /// <summary>FR-12.03, FR-10.04: after the owner changes the member's number, refunding an earlier order takes
    /// the stamps back from the same profile under its new number.</summary>
    [Test]
    public void FR12_03_DoiSoRoiHoanDonCuThuHoiDungHoSo()
    {
        StaffOpensShift();
        Store.RegisterCustomer(Member, "Khách A");
        var order = SellToMember("a", 4, Member);
        LoginAdmin();
        Store.UpdateCustomer(Member, "Khách A", NewNumber);
        LoginStaff();
        Refund(order, order.TotalAmount);
        Assert.That(Store.FindCustomer(NewNumber)!.Stamps, Is.EqualTo(0));
        Assert.That(Store.FindCustomer(NewNumber)!.TotalSpent, Is.EqualTo(0));
    }

    /// <summary>FR-12.03, UC12 step 3: a held order linked to a member stays linked after the owner changes
    /// that member's number, so the member still collects the stamps when the order is paid.</summary>
    [Test]
    public void FR12_03_DoiSoKhiDangCoDonGiuVanGanKhach()
    {
        StaffOpensShift();
        Store.RegisterCustomer(Member, "Khách A");
        var sales = SalesScreen();
        sales.AddItem(Line(Menu(Coffee), "M", 2));
        sales.SetCustomer(Member);
        sales.HoldCurrentOrder();

        LoginAdmin();
        Store.UpdateCustomer(Member, "Khách A", NewNumber);

        LoginStaff();
        sales = SalesScreen();
        sales.RecallHeldOrder(TestHost.Holds.RecallOrder(TestHost.Holds.HeldOrders[0].Id)!);
        Assert.That(sales.CustomerPhone, Is.EqualTo(NewNumber), "The recalled order is still linked to the member");
        SellCash(sales, 110000);
        Assert.That(Store.FindCustomer(NewNumber)!.Stamps, Is.EqualTo(2), "The member collects the 2 stamps");
    }

    // ---- UC08: promotion validity ----

    /// <summary>FR-08.01: a promotion applies only inside its inclusive date range and on its weekdays.</summary>
    [TestCase(2026, 12, 23, 0)]      // Wednesday, before the range
    [TestCase(2026, 12, 24, 5000)]   // Thursday, first day
    [TestCase(2026, 12, 27, 0)]      // Sunday, inside the range but not a listed weekday
    [TestCase(2026, 12, 31, 5000)]   // Thursday, last day
    [TestCase(2027, 1, 1, 0)]        // Friday, after the range
    public void FR08_01_KhuyenMaiTheoKhoangNgayVaThu(int year, int month, int day, int expected)
    {
        LoginAdmin();
        Store.SavePromotion(new Promotion
        {
            Name = "Giờ vàng cuối năm", Percent = 10, IsActive = true, Start = new(8, 0, 0), End = new(20, 0, 0),
            ValidFrom = new DateTime(2026, 12, 24), ValidTo = new DateTime(2026, 12, 31),
            Days = { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday }
        });
        var at = new DateTime(year, month, day, 10, 0, 0);
        Assert.That(Store.PromotionsFor(new[] { Line(Menu(Coffee), "M", 1) }, at).Amount, Is.EqualTo(expected));
    }

    /// <summary>FR-08.01: an inactive promotion is never applied.</summary>
    [Test]
    public void FR08_01_KhuyenMaiTatKhongApDung()
    {
        LoginAdmin();
        Store.SavePromotion(new Promotion { Name = "Tắt", Percent = 50, IsActive = false, Start = TimeSpan.Zero, End = new(23, 59, 0) });
        Assert.That(Store.PromotionsFor(new[] { Line(Menu(Coffee), "M", 1) }, Today.AddHours(10)).Amount, Is.EqualTo(0));
    }

    // ---- UC13: packaging in use ----

    private (Product Drink, string PackagingId) DrinkInOwnCup()
    {
        LoginAdmin();
        Store.SavePackagingItem(new PackagingItem { Id = "", Name = "Ly giấy 500ml", Unit = "Cái", WarningThreshold = 0 });
        string cup = Store.PackagingInventory.Single(p => p.Name == "Ly giấy 500ml").Id;
        Store.UpdateStock(cup, "Nhập kho", 10, "Nhập ly mới");
        var drink = new Product { Name = "Trà Mùa Đông", CategoryId = Menu(Coffee).CategoryId, BasePrice = 50000, Sizes = new() { new() { Name = "M", PackagingId = cup } } };
        Store.SaveProduct(drink);
        return (drink, cup);
    }

    /// <summary>FR-13.04: packaging that is in a held order cannot be deleted, even once no size uses it.</summary>
    [Test]
    public void FR13_04_KhongXoaBaoBiDangNamTrongDonGiu()
    {
        var (drink, cup) = DrinkInOwnCup();
        Store.OpenShift(0);
        var sales = SalesScreen();
        sales.AddItem(Line(drink, "M", 1));
        sales.HoldCurrentOrder();
        drink.Sizes[0].PackagingId = "pack-1";
        Store.SaveProduct(drink);
        Store.UpdateStock(cup, "Kiểm kê", 0, "Kiểm kê cuối ngày");
        Assert.That(Rejected(() => Store.DeletePackagingItem(cup)), Is.True);
    }

    /// <summary>FR-13.04: packaging that is in the cart being sold cannot be deleted either, and the cart can
    /// still be paid afterwards.</summary>
    [Test]
    public void FR13_04_KhongXoaBaoBiDangNamTrongGioHang()
    {
        var (drink, cup) = DrinkInOwnCup();
        Store.OpenShift(0);
        var sales = SalesScreen();
        sales.AddItem(Line(drink, "M", 1));
        drink.Sizes[0].PackagingId = "pack-1";
        Store.SaveProduct(drink);
        Store.UpdateStock(cup, "Kiểm kê", 0, "Kiểm kê cuối ngày");
        bool deleteRejected = Rejected(() => Store.DeletePackagingItem(cup));
        bool canPay = sales.BeginCheckout();
        Assert.Multiple(() =>
        {
            Assert.That(deleteRejected, Is.True, "The cup is in the cart being sold");
            Assert.That(canPay, Is.True, "The cart can still be paid: " + sales.CheckoutError);
        });
    }
}
