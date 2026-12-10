using Microsoft.Data.Sqlite;

// Scenarios share TestHost, so they run one at a time.
/// <summary>
/// Each test runs the real services over its own temporary database. "Restart" builds a fresh container
/// over the same directory, so persistence is checked exactly as the next app launch would see it.
/// </summary>
[TestFixture, FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class RegressionTests
{
    private readonly string _dataDirectory = Path.Combine(Path.GetTempPath(), "thecafepos-tests", Guid.NewGuid().ToString("N"));

    private void Start() => TestHost.Start(_dataDirectory);

    [TearDown]
    public void TearDown()
    {
        TestHost.Stop();
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(_dataDirectory, true); }
        catch (IOException) { } // a leftover temp folder must not fail the run
    }

    [Test]
    public void Core_sales_and_finance_survive_restarts()
    {
        Start(); CoreRegression.Run(reload: false);
        Start(); CoreRegression.Run(reload: true);
        Start(); FinanceRegression.Run(false);
        Start(); FinanceRegression.Run(true);
    }

    [Test]
    public void Saved_login_survives_restart_until_revoked()
    {
        Start(); SessionRegression.Run(false);
        Start(); SessionRegression.Run(true);
    }

    [Test]
    public void Checkout_validates_before_taking_payment() { Start(); CheckoutFlowRegression.Run(); }

    [Test]
    public void Cart_view_model_follows_pos_rules() { Start(); CartViewModelRegression.Run(); }

    [Test]
    public void Every_dialog_resolves_from_the_container() { Start(); DialogWiringRegression.Run(); }

    [Test]
    public void Americano_menu_and_labels() { Start(); AmericanoRegression.Run(); }

    [Test]
    public void Management_catalog_staff_and_inventory() { Start(); ManagementRegression.Run(); }

    [Test]
    public void Menu_options_price_and_validate() { Start(); MenuOptionsRegression.Run(); }

    [Test]
    public void Report_dashboard_totals() { Start(); ReportDashboardRegression.Run(); }
}
