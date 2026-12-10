using TheCafePOS_WPF.Models;
using TheCafePOS_WPF.Services;
using TheCafePOS_WPF.ViewModels;

// Sheet ThanhToan of Lab1_POS v1.3, staff signed in with the shift open. The cash and transfer dialogs
// (TT-04 → TT-15), the success screen (TT-16, TT-20) are run by hand; cash parsing is in the unit tests.
[TestFixture, FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class ThanhToanTests : SystemTestBase
{
    private MainViewModel CartWith(int cups)
    {
        StaffOpensShift();
        var sales = SalesScreen();
        for (int i = 0; i < cups; i++) sales.QuickAdd(Menu("Americano Nóng"));
        return sales;
    }

    private static string Receipt(Order order, DataStoreService store) => string.Join("\n", ReceiptService.Lines(order, store.Settings));

    [Test]
    public void TT_01_GioTrong()
    {
        var sales = CartWith(0);
        Assert.That(sales.CanPay, Is.False, "Payment buttons are hidden / disabled");
        Assert.That(sales.BeginCheckout(), Is.False);
    }

    [Test]
    public void TT_02_KhachDuaNhieuHonTongTien()
    {
        var sales = CartWith(2);
        var order = SellCash(sales, 200000);
        sales.StartNewOrder();
        Assert.That(order.ChangeReturned, Is.EqualTo(90000), "Tiền thối: 90.000đ");
        Assert.That(order.PaymentMethod, Is.EqualTo("Cash"));
        Assert.That(sales.CartItems, Is.Empty, "The cart is emptied");
        Assert.That(Store.BarQueue(Today).Select(o => o.Id), Does.Contain(order.Id), "The order reaches the bar queue");
    }

    [Test]
    public void TT_03_KhachDuaDungBangTongTien()
    {
        var sales = CartWith(2);
        var order = SellCash(sales, 110000);
        Assert.That(order.ChangeReturned, Is.EqualTo(0), "Tiền thối: 0đ");
        Assert.That(Store.CompletedOrders.Select(o => o.Id), Does.Contain(order.Id), "The order is saved");
    }

    [Test]
    public void TT_17_HoaDonTienMatDungNoiDung()
    {
        var sales = CartWith(2);
        var receipt = Receipt(SellCash(sales, 200000), Store);
        Assert.That(receipt, Does.Contain("HÓA ĐƠN BÁN HÀNG"));
        Assert.That(receipt, Does.Contain("Mang đi"), "Loại đơn: Mang đi");
        Assert.That(receipt, Does.Contain("Americano Nóng (M)"));
        Assert.That(receipt, Does.Contain("2 x 55.000"));
        Assert.That(receipt, Does.Match(@"Tạm tính\s+110\.000"));
        Assert.That(receipt, Does.Match(@"TỔNG CỘNG\s+110\.000đ"));
        Assert.That(receipt, Does.Match(@"Thanh toán\s+Tiền mặt"));
        Assert.That(receipt, Does.Match(@"Khách đưa\s+200\.000"));
        Assert.That(receipt, Does.Match(@"Tiền thối\s+90\.000"));
    }

    [Test]
    public void TT_18_HoaDonChuyenKhoan()
    {
        var sales = CartWith(1);
        var receipt = Receipt(SellTransfer(sales), Store);
        Assert.That(receipt, Does.Match(@"Thanh toán\s+Chuyển khoản"));
        Assert.That(receipt, Does.Match(@"TỔNG CỘNG\s+55\.000đ"));
        Assert.That(receipt, Does.Not.Contain("Khách đưa"));
        Assert.That(receipt, Does.Not.Contain("Tiền thối"));
    }

    [Test]
    public void TT_19_HoaDonCoTopping()
    {
        StaffOpensShift();
        var sales = SalesScreen();
        sales.AddItem(Line(Menu("Americano Nóng"), "M", 1, ("Shot Espresso", 1)));
        var receipt = Receipt(SellCash(sales, 65000), Store);
        Assert.That(receipt, Does.Contain("+1 × Shot Espresso"));
        Assert.That(receipt, Does.Contain("1 x 65.000"));
        Assert.That(receipt, Does.Match(@"TỔNG CỘNG\s+65\.000đ"));
    }
}
