using System.Collections.ObjectModel;
using Microsoft.Data.Sqlite;
using TheCafePOS_WPF.Core;
using TheCafePOS_WPF.Models;
using TheCafePOS_WPF.Services;
using TheCafePOS_WPF.ViewModels;

/// <summary>
/// One clock for the whole shop. The clock is pinned to 00:30 on 11/03/2025 in Vietnam (17:30 UTC the day before),
/// a moment no machine clock is at when the tests run: anything still dated from the machine's clock lands on
/// another day and fails here, the way it would on a till whose Windows time zone is set wrong.
/// </summary>
[TestFixture, FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class CafeClockTests
{
    private const string Owner = "clock-owner", OwnerPass = "ClockPass!2026";
    private static readonly DateTimeOffset PinnedUtc = new(2025, 3, 10, 17, 30, 0, TimeSpan.Zero);
    private static readonly DateTime ShopDay = new(2025, 3, 11);
    private readonly string _dataDirectory = Path.Combine(Path.GetTempPath(), "thecafepos-tests", Guid.NewGuid().ToString("N"));
    private Product _product = null!;

    private DataStoreService Store => TestHost.Store;
    private AuthService Auth => TestHost.Auth;

    [SetUp]
    public void SetUp()
    {
        CafeClock.UtcNow = () => PinnedUtc;
        TestHost.Start(_dataDirectory);
        Auth.CreateAccount(Owner, OwnerPass, "Owner");
        Auth.Login(Owner, OwnerPass);
        var category = new Category { Name = "Clock test" };
        Store.SaveCategory(category);
        _product = new Product { Name = "Clock coffee", CategoryId = category.Id, BasePrice = 50000 };
        Store.SaveProduct(_product);
        Store.OpenShift(100000);
    }

    [TearDown]
    public void TearDown()
    {
        CafeClock.UtcNow = () => DateTimeOffset.UtcNow;
        TestHost.Stop();
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(_dataDirectory, true); }
        catch (IOException) { }
    }

    private OrderItem Item() => OrderConfigurationService.Create(_product, "M", 100, 100, 1, Array.Empty<(string, int)>(), "", Store.Products);
    private void Approve(string action) => Auth.Approve(Owner, OwnerPass, action);

    [Test]
    public void Clock_reads_Vietnam_time_whatever_the_machine_time_zone()
    {
        Assert.That(CafeClock.Now, Is.EqualTo(new DateTime(2025, 3, 11, 0, 30, 0)));
        Assert.That(CafeClock.Today, Is.EqualTo(ShopDay));
        Assert.That(DataStoreService.CafeNow, Is.EqualTo(CafeClock.Now));
    }

    [Test]
    public void Shift_sale_refund_cash_entry_and_hold_fall_on_the_shop_day()
    {
        var order = Store.Checkout(new[] { Item() }, "Cash", 50000, "clock-order");
        Approve(DataStoreService.RefundAction("clock-refund", order.Id, 10000, "Wrong drink", ""));
        Store.RefundOrder("clock-refund", order.Id, 10000, "Wrong drink", "");
        Approve(DataStoreService.CashAction("clock-cash", "In", 20000, "Add change"));
        Store.RecordCash("clock-cash", "In", 20000, "Add change");
        TestHost.Holds.HoldOrder(new ObservableCollection<OrderItem> { Item() }, 50000);

        Assert.Multiple(() =>
        {
            Assert.That(Store.CurrentShift.StartTime.Date, Is.EqualTo(ShopDay), "Shift start");
            Assert.That(MainViewModel.ShiftName(Store.CurrentShift.StartTime), Is.EqualTo("Ca sáng"), "00:30 opens the morning shift");
            Assert.That(order.CreatedAt.Date, Is.EqualTo(ShopDay), "Order");
            Assert.That(Store.Refunds.Single().CreatedAt.Date, Is.EqualTo(ShopDay), "Refund");
            Assert.That(Store.CashEntries.Single().CreatedAt.Date, Is.EqualTo(ShopDay), "Cash entry");
            Assert.That(TestHost.Holds.HeldOrders.Single().HeldTime.Date, Is.EqualTo(ShopDay), "Held order");
        });
    }

    [Test]
    public void Report_for_the_shop_day_holds_its_sales_refunds_and_cash_entries()
    {
        var order = Store.Checkout(new[] { Item() }, "Cash", 50000, "clock-order");
        Approve(DataStoreService.RefundAction("clock-refund", order.Id, 10000, "Wrong drink", ""));
        Store.RefundOrder("clock-refund", order.Id, 10000, "Wrong drink", "");
        Approve(DataStoreService.CashAction("clock-cash", "In", 20000, "Add change"));
        Store.RecordCash("clock-cash", "In", 20000, "Add change");

        var report = ReportService.Calculate(Store.CompletedOrders, CafeClock.Today, CafeClock.Today, null, Store.Refunds, Store.CashEntries);

        Assert.Multiple(() =>
        {
            Assert.That(report.Revenue, Is.EqualTo(50000));
            Assert.That(report.Refunded, Is.EqualTo(10000));
            Assert.That(report.NetRevenue, Is.EqualTo(40000));
            Assert.That(report.CashIn, Is.EqualTo(20000));
        });
    }

    [Test]
    public void Closing_the_shift_dates_it_on_the_shop_day()
    {
        Store.CloseShift(100000);
        Assert.That(Store.Shifts.Last().EndTime?.Date, Is.EqualTo(ShopDay));
    }
}
