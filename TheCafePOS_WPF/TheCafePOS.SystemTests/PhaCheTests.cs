using TheCafePOS_WPF.Models;

// Sheet PhaChe of Lab1_POS v1.3: the order paid in TT-02 goes through the bar queue. PC-05 (red waiting
// time after 10 minutes) is checked by hand on the bar screen.
[TestFixture, FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class PhaCheTests : SystemTestBase
{
    private Order PaidOrderOfTwoAmericanos()
    {
        StaffOpensShift();
        var sales = SalesScreen();
        sales.QuickAdd(Menu("Americano Nóng"));
        sales.QuickAdd(Menu("Americano Nóng"));
        return SellCash(sales, 200000);
    }

    private Order Current(Order order) => Store.CompletedOrders.Single(o => o.Id == order.Id);

    [Test]
    public void PC_01_DonMoiXuatHienOHangCho()
    {
        var order = PaidOrderOfTwoAmericanos();
        var queued = Store.BarQueue(Today).Single(o => o.Id == order.Id);
        Assert.That(queued.FulfillmentStatus, Is.EqualTo("Chờ làm"));
        Assert.That(queued.Items.Single().ProductName, Is.EqualTo("Americano Nóng"));
        Assert.That(queued.Items.Single().Quantity, Is.EqualTo(2));
    }

    [Test]
    public void PC_02_BatDauLam()
    {
        var order = PaidOrderOfTwoAmericanos();
        Store.UpdateFulfillment(order.Id, "start");
        Assert.That(Current(order).FulfillmentStatus, Is.EqualTo("Đang làm"));
    }

    [Test]
    public void PC_03_DaLamXong()
    {
        var order = PaidOrderOfTwoAmericanos();
        Store.UpdateFulfillment(order.Id, "start");
        Store.UpdateFulfillment(order.Id, "all-ready");
        Assert.That(Current(order).FulfillmentStatus, Is.EqualTo("Chờ giao"));
        Assert.That(Current(order).Items.All(i => i.ReadyQuantity == i.Quantity), Is.True, "Every drink is marked made");
    }

    [Test]
    public void PC_04_DaGiaoKhach()
    {
        var order = PaidOrderOfTwoAmericanos();
        Store.UpdateFulfillment(order.Id, "start");
        Store.UpdateFulfillment(order.Id, "all-ready");
        int before = Store.BarQueue(Today).Count;
        Store.UpdateFulfillment(order.Id, "all-delivered");
        Assert.That(Current(order).FulfillmentStatus, Is.EqualTo("Đã giao"));
        Assert.That(Store.BarQueue(Today).Any(o => o.Id == order.Id), Is.False, "It leaves the queue");
        Assert.That(Store.BarQueue(Today).Count, Is.EqualTo(before - 1));
    }
}
