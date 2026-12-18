using TheCafePOS_WPF.Models;
using TheCafePOS_WPF.Services;
using TheCafePOS_WPF.ViewModels;

// UC07 Hủy đơn hàng, Test Specification TS-POS-1.3 mục 4.7 (TS07-01 → TS07-04). Lab1_POS v1.3 has no sheet for
// this use case yet, so the tests are named after the TS they check. Staff sells and asks for the cancel;
// the owner approves it, as the cancel dialog does with the owner's password.
[TestFixture, FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class HuyDonTests : SystemTestBase
{
    private const string CupM = "pack-1", Lid = "pack-3", Straw = "pack-5";
    private static readonly string[] Packs = { CupM, Lid, Straw };
    private const string Reason = "Khách đổi ý";

    private int Stock(string id) => Packaging(id).StockQuantity;
    private Dictionary<string, int> StockNow() => Packs.ToDictionary(id => id, Stock);

    /// <summary>Staff opens the shift and sells 2 Americano Nóng (110.000đ), paid in cash.</summary>
    private Order SellTwoAmericanos(string serviceType)
    {
        StaffOpensShift();
        var sales = SalesScreen();
        sales.SetServiceType(serviceType);
        sales.QuickAdd(Menu("Americano Nóng"));
        sales.QuickAdd(Menu("Americano Nóng"));
        return SellCash(sales, 200000);
    }

    private void OwnerApproves(string refundId, Order order, string reason = Reason, string reference = "") =>
        Auth.Approve("admin", "admin123", DataStoreService.RefundAction(refundId, order.Id, order.TotalAmount, DataStoreService.CancelReason(reason), reference));

    private void Cancel(string refundId, Order order, string reason = Reason, string reference = "")
    {
        OwnerApproves(refundId, order, reason, reference);
        Store.CancelOrder(refundId, order.Id, reason, reference);
    }

    private void AssertNotCancelled(Order order, Dictionary<string, int> stock)
    {
        Assert.That(order.IsCancelled, Is.False, "Order is not cancelled");
        Assert.That(order.RefundedAmount, Is.EqualTo(0), "Nothing refunded");
        Assert.That(StockNow(), Is.EqualTo(stock), "Packaging unchanged");
        Assert.That(Store.StockMovements.Any(m => m.OrderId == order.Id && m.Type == "Hủy đơn"), Is.False, "No cancel stock line");
    }

    [Test]
    public void TS07_03_HuyDonMangDiCongLaiBaoBi()
    {
        var beforeSale = StockNow();
        var order = SellTwoAmericanos(MainViewModel.DefaultServiceType);
        Assert.That(StockNow(), Is.EqualTo(Packs.ToDictionary(id => id, id => beforeSale[id] - 2)), "The sale took 2 of each");

        Cancel("cancel-1", order);

        Assert.That(StockNow(), Is.EqualTo(beforeSale), "2 cups M, 2 lids, 2 straws are put back");
        var moves = Store.StockMovements.Where(m => m.OrderId == order.Id && m.Type == "Hủy đơn").ToList();
        Assert.That(moves.Select(m => m.PackagingId), Is.EquivalentTo(Packs), "One \"Hủy đơn\" stock line per packaging");
        Assert.That(moves.All(m => m.Change == 2), Is.True, "Each line adds 2");
        Assert.That(order.IsCancelled, Is.True);
        Assert.That(order.FulfillmentStatus, Is.EqualTo("Dừng phục vụ"));
        Assert.That(order.RefundedAmount, Is.EqualTo(110000), "Refunded in full");
    }

    [Test]
    public void TS07_03_HuyDonTaiChoKhongCongBaoBi()
    {
        var beforeSale = StockNow();
        var order = SellTwoAmericanos(MainViewModel.DineIn);
        Cancel("cancel-1", order);
        Assert.That(StockNow(), Is.EqualTo(beforeSale), "Dine-in took no packaging and gets none back");
        Assert.That(Store.StockMovements.Any(m => m.OrderId == order.Id), Is.False, "No stock line for this order");
        Assert.That(order.IsCancelled, Is.True);
    }

    [Test]
    public void TS07_03_HuyDonVaBaoBiDuocLuuSauKhiMoLai()
    {
        var beforeSale = StockNow();
        var order = SellTwoAmericanos(MainViewModel.DefaultServiceType);
        Cancel("cancel-1", order);
        ReopenApp();
        Assert.That(StockNow(), Is.EqualTo(beforeSale), "Restored stock is saved");
        var saved = Store.CompletedOrders.Single(o => o.Id == order.Id);
        Assert.That(saved.IsCancelled, Is.True, "Cancel is saved");
        Assert.That(Store.StockMovements.Count(m => m.OrderId == order.Id && m.Type == "Hủy đơn"), Is.EqualTo(3));
    }

    [TestCase("start", TestName = "TS07_01_KhongHuyDonDangLam")]
    [TestCase("all-ready", TestName = "TS07_01_KhongHuyDonChoGiao")]
    public void Order_the_bar_has_started_cannot_be_cancelled(string step)
    {
        var order = SellTwoAmericanos(MainViewModel.DefaultServiceType);
        Store.UpdateFulfillment(order.Id, step);
        var stock = StockNow();
        OwnerApproves("cancel-1", order);
        Assert.That(ErrorOf(() => Store.CancelOrder("cancel-1", order.Id, Reason, "")),
            Is.EqualTo("Chỉ hủy được đơn chưa bắt đầu pha chế. Đơn đã làm hãy dùng hoàn tiền."));
        AssertNotCancelled(order, stock);
    }

    [Test]
    public void TS07_01_KhongHuyDonDaHoanMotPhan()
    {
        var order = SellTwoAmericanos(MainViewModel.DefaultServiceType);
        Auth.Approve("admin", "admin123", DataStoreService.RefundAction("refund-1", order.Id, 30000, "Khách trả 1 món", ""));
        Store.RefundOrder("refund-1", order.Id, 30000, "Khách trả 1 món", "");
        var stock = StockNow();
        Assert.That(ErrorOf(() => Store.CancelOrder("cancel-1", order.Id, Reason, "")), Is.EqualTo("Đơn đã hoàn một phần, không thể hủy."));
        Assert.That(order.IsCancelled, Is.False);
        Assert.That(order.RefundedAmount, Is.EqualTo(30000), "Only the earlier refund");
        Assert.That(StockNow(), Is.EqualTo(stock));
    }

    [Test]
    public void TS07_02_BoTrongLyDo()
    {
        var order = SellTwoAmericanos(MainViewModel.DefaultServiceType);
        var stock = StockNow();
        Assert.That(ErrorOf(() => Store.CancelOrder("cancel-1", order.Id, "  ", "")), Is.EqualTo("Nhập lý do hủy đơn."));
        AssertNotCancelled(order, stock);
    }

    [Test]
    public void TS07_02_ChuQuanChuaDuyet()
    {
        var order = SellTwoAmericanos(MainViewModel.DefaultServiceType);
        var stock = StockNow();
        Assert.That(ErrorOf(() => Store.CancelOrder("cancel-1", order.Id, Reason, "")), Is.EqualTo("Cần chủ quán phê duyệt thao tác này."));
        AssertNotCancelled(order, stock);
    }

    [Test]
    public void TS07_02_DonChuyenKhoanThieuMaGiaoDichHoan()
    {
        StaffOpensShift();
        var sales = SalesScreen();
        sales.QuickAdd(Menu("Americano Nóng"));
        var order = SellTransfer(sales);
        var stock = StockNow();
        OwnerApproves("cancel-1", order);
        Assert.That(ErrorOf(() => Store.CancelOrder("cancel-1", order.Id, Reason, "")),
            Is.EqualTo("Nhập mã giao dịch chuyển khoản hoàn tiền đã thực hiện."));
        AssertNotCancelled(order, stock);

        Cancel("cancel-2", order, reference: "FT26121800001");
        Assert.That(order.IsCancelled, Is.True, "With the bank reference the cancel goes through");
        Assert.That(order.RefundedAmount, Is.EqualTo(55000));
    }

    [Test]
    public void TS07_04_KhongHuyLanThuHai()
    {
        var beforeSale = StockNow();
        var order = SellTwoAmericanos(MainViewModel.DefaultServiceType);
        Cancel("cancel-1", order);
        OwnerApproves("cancel-2", order);
        Assert.Throws<InvalidOperationException>(() => Store.CancelOrder("cancel-2", order.Id, Reason, ""), "A second cancel is refused");
        Assert.That(StockNow(), Is.EqualTo(beforeSale), "Packaging is not put back twice");
        Assert.That(order.RefundedAmount, Is.EqualTo(110000), "Not refunded twice");
        Assert.That(Store.Refunds.Count(r => r.OrderId == order.Id), Is.EqualTo(1));
    }
}
