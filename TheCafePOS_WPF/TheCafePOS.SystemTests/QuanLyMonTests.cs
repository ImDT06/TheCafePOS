using TheCafePOS_WPF.ViewModels;

// Sheet QuanLyMon of Lab1_POS v1.3. QM-02 → QM-11, 15, 16 and 18 check the product form, its messages and
// dialogs, so they are run by hand; these cases check what the owner's changes do to the menu.
[TestFixture, FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class QuanLyMonTests : SystemTestBase
{
    [Test]
    public void QM_01_ThemMonHopLe()
    {
        var product = AddCaPheMuoi();
        Assert.That(Store.Products.Any(p => p.Id == product.Id && p.Name == "Cà Phê Muối"), Is.True, "The product is in Thực đơn");
        LoginStaff();
        var sales = SalesScreen();
        sales.SelectCategory(CategoryNamed("Cà Phê Phin").Id);
        var shown = sales.FilterProducts("").SingleOrDefault(p => p.Id == product.Id);
        Assert.That(shown, Is.Not.Null, "The sales screen lists Cà Phê Muối under Cà Phê Phin");
        Assert.That(shown!.FormattedPrice, Is.EqualTo("45.000đ"));
    }

    [Test]
    public void QM_12_SuaGiaMon()
    {
        var product = AddCaPheMuoi();
        product.BasePrice = 50000;
        Store.SaveProduct(product);
        Assert.That(Menu("Cà Phê Muối").FormattedPrice, Is.EqualTo("50.000đ"));
        LoginStaff();
        var sales = SalesScreen();
        var line = Line(Menu("Cà Phê Muối"), "M", 1);
        sales.AddItem(line);
        Assert.That(line.TotalPrice, Is.EqualTo(50000), "The cart line uses the new price");
    }

    [Test]
    public void QM_13_NgungBanMon()
    {
        var product = AddCaPheMuoi();
        product.IsActive = false;
        Store.SaveProduct(product);
        LoginStaff();
        Assert.That(SalesScreen().FilterProducts("cà phê muối"), Is.Empty, "Searching finds nothing on the sales screen");
        Assert.That(Store.Products.Any(p => p.Id == product.Id), Is.True, "The product stays in Thực đơn");
    }

    [Test]
    public void QM_14_BanLaiMonDaNgung()
    {
        var product = AddCaPheMuoi();
        product.IsActive = false; Store.SaveProduct(product);
        product.IsActive = true; Store.SaveProduct(product);
        LoginStaff();
        Assert.That(SalesScreen().FilterProducts("cà phê muối").Select(p => p.Id), Does.Contain(product.Id));
    }

    [Test]
    public void QM_17_XoaMon()
    {
        LoginAdmin();
        var product = new TheCafePOS_WPF.Models.Product { Name = "Trà Vải", CategoryId = CategoryNamed("Trà Trái Cây").Id, BasePrice = 30000 };
        Store.SaveProduct(product);
        Store.DeleteProduct(product.Id);
        Assert.That(Store.Products.Any(p => p.Id == product.Id), Is.False, "Gone from Thực đơn");
        LoginStaff();
        var sales = SalesScreen();
        sales.SelectCategory(MainViewModel.AllCategories);
        Assert.That(sales.FilterProducts("Trà Vải"), Is.Empty, "Gone from the sales screen");
    }
}
