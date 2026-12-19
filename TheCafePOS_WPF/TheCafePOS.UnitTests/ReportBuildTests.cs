using TheCafePOS_WPF.Core;
using TheCafePOS_WPF.Services;

/// <summary>Retest of BUG-06 (NFR-06): ReportService.Build checks the role in the service layer, not only in the report window.</summary>
[TestFixture]
public class ReportBuildTests
{
    private TestHost _host = null!;
    private AuthService Auth => _host.Auth;

    // Precondition: owner signed in (TestHost), staff / staff123 is a Nhân viên account.
    [SetUp]
    public void SetUp()
    {
        _host = new TestHost();
        Auth.CreateAccount("staff", "staff123", "Cashier");
    }

    [TearDown]
    public void TearDown() => _host.Dispose();

    [Test(Description = "Chủ quán lập được báo cáo"), Property("BUG", "BUG-06")]
    public void BUG06_01_Owner_gets_report()
    {
        var report = ReportService.Build(Auth, _host.Store.CompletedOrders, CafeClock.Today, CafeClock.Today);
        Assert.That(report.Orders, Is.Empty);
    }

    [Test(Description = "Nhân viên gọi thẳng lớp dịch vụ cũng bị chặn"), Property("BUG", "BUG-06")]
    public void BUG06_02_Staff_is_rejected()
    {
        Auth.Logout();
        Auth.Login("staff", "staff123");
        var error = Assert.Throws<InvalidOperationException>(() =>
            ReportService.Build(Auth, _host.Store.CompletedOrders, CafeClock.Today, CafeClock.Today));
        Assert.That(error!.Message, Is.EqualTo("Chức năng chỉ dành cho chủ quán."));
    }
}
