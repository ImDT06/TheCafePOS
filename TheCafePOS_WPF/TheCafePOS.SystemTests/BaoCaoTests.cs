using TheCafePOS_WPF.Services;

// Sheet BaoCao of Lab1_POS v1.3. Preparation as in the sheet: an empty shop, then staff sells 2 Americano
// Nóng in cash (110.000đ) and 1 by transfer (55.000đ). BC-05, 07 and 08 check the report window, so they
// are run by hand.
[TestFixture, FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class BaoCaoTests : SystemTestBase
{
    [SetUp]
    public void TwoOrdersToday()
    {
        StaffOpensShift();
        var cash = SalesScreen();
        cash.QuickAdd(Menu("Americano Nóng")); cash.QuickAdd(Menu("Americano Nóng"));
        SellCash(cash, 110000);
        var transfer = SalesScreen();
        transfer.QuickAdd(Menu("Americano Nóng"));
        SellTransfer(transfer);
        LoginAdmin();
    }

    private SalesReport Report(DateTime from, DateTime to) =>
        ReportService.Build(Auth, Store.CompletedOrders, from, to, refunds: Store.Refunds, cashEntries: Store.CashEntries);

    [Test]
    public void BC_01_XemBaoCaoHomNay()
    {
        var report = Report(Today, Today);
        Assert.That(report.Revenue, Is.EqualTo(165000), "Doanh thu bán hàng");
        Assert.That(report.Orders, Has.Count.EqualTo(2), "Đơn đã thanh toán");
        Assert.That(report.AverageOrderValue, Is.EqualTo(82500), "Trung bình mỗi đơn");
        Assert.That((report.Cash, report.Transfer), Is.EqualTo((110000m, 55000m)), "Tiền mặt / Chuyển khoản");
        var top = report.Products.First();
        Assert.That((top.ProductName, top.Quantity, top.Revenue), Is.EqualTo(("Americano Nóng", 3, 165000m)), "Top 5 món: 1. Americano Nóng");
    }

    [Test]
    public void BC_02_KhoangNhieuNgayCoChuaHomNay()
    {
        var today = Report(Today, Today);
        var withYesterday = Report(Today.AddDays(-1), Today);
        Assert.That((withYesterday.Revenue, withYesterday.Orders.Count, withYesterday.Cash, withYesterday.Transfer),
            Is.EqualTo((today.Revenue, today.Orders.Count, today.Cash, today.Transfer)));
    }

    [Test]
    public void BC_03_KhoangNgayKhongCoDon()
    {
        var report = Report(Today.AddDays(-1), Today.AddDays(-1));
        Assert.That(report.Orders, Is.Empty, "Shows \"Chưa có giao dịch…\"");
        Assert.That(report.Revenue, Is.EqualTo(0));
    }

    [Test]
    public void BC_04_NgayBatDauSauNgayKetThuc() =>
        Assert.That(ErrorOf(() => Report(Today.AddDays(1), Today)), Is.EqualTo("Ngày bắt đầu phải trước hoặc bằng ngày kết thúc."));

    [Test]
    public void BC_06_DonMoiDuocCongVaoBaoCao()
    {
        LoginStaff();
        var sales = SalesScreen();
        sales.QuickAdd(Menu("Americano Nóng"));
        SellCash(sales, 55000);
        LoginAdmin();
        var report = Report(Today, Today);
        Assert.That((report.Revenue, report.Orders.Count, report.Cash), Is.EqualTo((220000m, 3, 165000m)));
    }
}
