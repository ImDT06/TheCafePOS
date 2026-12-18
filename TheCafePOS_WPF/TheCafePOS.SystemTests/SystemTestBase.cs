using System.Globalization;
using TheCafePOS_WPF.Models;
using TheCafePOS_WPF.Services;
using TheCafePOS_WPF.ViewModels;

/// <summary>
/// Each Lab4 system test case runs the app's real services over a fresh shop, prepared like the test data
/// in Lab1_POS v1.3: owner admin / admin123, cashier staff / staff123 with PIN 2468, the seeded menu.
/// Test names start with the Lab1 case ID (DN-03 → DN_03_...), so results map straight back to the sheet.
/// </summary>
public abstract class SystemTestBase
{
    private string _dataDirectory = "";
    protected DataStoreService Store => TestHost.Store;
    protected AuthService Auth => TestHost.Auth;
    protected static DateTime Today => DataStoreService.CafeNow.Date;

    [SetUp]
    public void StartShop()
    {
        // The app sets vi-VN at startup (55.000đ); tests read the same text.
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("vi-VN");
        _dataDirectory = Path.Combine(Path.GetTempPath(), "thecafepos-system-" + Guid.NewGuid().ToString("N"));
        TestHost.Start(_dataDirectory);
        Auth.CreateAccount("admin", "admin123", "Owner");
        Auth.Login("admin", "admin123");
        Auth.CreateAccount("staff", "staff123", "Cashier");
        Auth.SetPin("staff", "2468");
        Auth.Logout();
    }

    [TearDown]
    public void StopShop()
    {
        TestHost.Stop();
        try { Directory.Delete(_dataDirectory, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    /// <summary>Closes and opens the app on the same data, so a test can check what was saved.</summary>
    protected void ReopenApp() => TestHost.Start(_dataDirectory);

    protected void LoginAdmin() { Auth.Logout(); Auth.Login("admin", "admin123"); }
    protected void LoginStaff() { Auth.Logout(); Auth.Login("staff", "staff123"); }
    /// <summary>Staff signs in and opens the shift (opening cash 0), as the Lab1 payment preconditions require.</summary>
    protected void StaffOpensShift() { LoginStaff(); Store.OpenShift(0); }

    /// <summary>The sales screen's view model, as MainWindow creates it.</summary>
    protected MainViewModel SalesScreen()
    {
        var vm = new MainViewModel(Store, Store, Store, Store, Store, Store, Auth, TestHost.Holds, TestHost.Stickers);
        vm.ReloadMenu();
        vm.LoadNextOrderNumber();
        return vm;
    }

    protected Product Menu(string name) => Store.Products.Single(p => p.Name == name);
    protected Category CategoryNamed(string name) => Store.Categories.First(c => c.Name == name);
    protected PackagingItem Packaging(string id) => Store.PackagingInventory.Single(p => p.Id == id);

    /// <summary>[QM-01]: the owner adds Cà Phê Muối, 45.000đ, in Cà Phê Phin (new drinks get M / L +5.000đ / XL +10.000đ).</summary>
    protected Product AddCaPheMuoi()
    {
        LoginAdmin();
        var product = new Product { Name = "Cà Phê Muối", CategoryId = CategoryNamed("Cà Phê Phin").Id, BasePrice = 45000 };
        Store.SaveProduct(product);
        return product;
    }

    protected OrderItem Line(Product product, string size, int quantity, params (string Name, int Count)[] toppings) =>
        OrderConfigurationService.Create(product, size, product.DefaultSugar, product.DefaultIce, quantity,
            toppings.Select(t => (Menu(t.Name).Id, t.Count)), "", Store.Products);

    /// <summary>Sells the lines as the signed-in cashier and returns the order, like pressing "Xác nhận đã thu".</summary>
    protected Order SellCash(MainViewModel vm, decimal cashGiven)
    {
        Assert.That(vm.BeginCheckout(), Is.True, vm.CheckoutError);
        try { return vm.CompleteCheckout("Cash", cashGiven); }
        finally { vm.EndCheckout(); }
    }

    /// <summary>Transfer paid and confirmed by the cashier after checking the bill ([TT-12]).</summary>
    protected Order SellTransfer(MainViewModel vm)
    {
        Assert.That(vm.BeginCheckout(), Is.True, vm.CheckoutError);
        try
        {
            Auth.ConfirmTransferByStaff(AuthService.PaymentApprovalAction(vm.CheckoutId, vm.PayableTotal));
            return vm.CompleteCheckout("VietQR", 0, qrApproved: true);
        }
        finally { vm.EndCheckout(); }
    }

    protected static string ErrorOf(TestDelegate action) => Assert.Throws<InvalidOperationException>(action)!.Message;
}
