using TheCafePOS_WPF.Models;
using TheCafePOS_WPF.Services;

/// <summary>Lab2 sheet ValidateCheckoutCart: DataStoreService.ValidateCheckoutCart(IEnumerable&lt;OrderItem&gt; cart, string serviceType).</summary>
[TestFixture]
public class ValidateCheckoutCartTests
{
    private const string BadOrder = "Đơn hàng không hợp lệ.";
    private const string Changed = "Loại món hoặc số lượng đã thay đổi. Vui lòng chọn lại món.";
    private const string BadService = "Chọn loại đơn hợp lệ.";
    private const string Discontinued = "Đơn có món đã ngừng bán. Vui lòng cập nhật giỏ hàng.";
    private const string SoldOut = "Đơn có món đang hết hàng. Vui lòng bỏ món đó khỏi giỏ.";
    private const string SizeGone = "Size đã ngừng bán. Vui lòng sửa món.";
    private const string NoShift = "Vui lòng mở ca trước khi thanh toán.";
    private static readonly string[] Packs = { "pack-1", "pack-3", "pack-5" };
    private TestHost _host = null!;
    private Product _coffee = null!;
    private DataStoreService Store => _host.Store;

    // Precondition: owner signed in; Cà phê sữa 25.000đ (M/L/XL) on sale; cup M, lid, straw each hold 10.
    [SetUp]
    public void SetUp()
    {
        _host = new TestHost();
        _coffee = new Product { Id = "cfs", CategoryId = Store.Categories.First(c => c.IsActive).Id, Name = "Cà phê sữa", BasePrice = 25000 };
        Store.Products.Add(_coffee);
        foreach (var id in Packs) Store.PackagingInventory.Single(p => p.Id == id).StockQuantity = 10;
    }

    [TearDown]
    public void TearDown() => _host.Dispose();

    private void OpenShift() => Store.OpenShift(0);

    private OrderItem[] Cart(int quantity, string size = "M") =>
        new[] { new OrderItem { ProductId = _coffee.Id, ProductName = _coffee.Name, Size = size, Quantity = quantity, BasePrice = _coffee.BasePrice } };

    private int[] Stock => Packs.Select(id => Store.PackagingInventory.Single(p => p.Id == id).StockQuantity).ToArray();

    [TestCase(2, "Mang đi", TestName = "UTCID01")]
    [TestCase(2, "Tại chỗ", TestName = "UTCID02")]
    [TestCase(10, "Mang đi", TestName = "UTCID03")]
    [TestCase(11, "Tại chỗ", TestName = "UTCID05")]
    [TestCase(999, "Tại chỗ", TestName = "UTCID08")]
    public void Valid_cart_passes_without_side_effects(int quantity, string serviceType)
    {
        OpenShift();
        int orders = Store.CompletedOrders.Count;
        Assert.DoesNotThrow(() => Store.ValidateCheckoutCart(Cart(quantity), serviceType));
        Assert.That(Store.CompletedOrders.Count, Is.EqualTo(orders));
        Assert.That(Stock, Is.EqualTo(new[] { 10, 10, 10 }));
    }

    [TestCase(11, "Mang đi", "Không đủ Vỏ Ly Size M (500ml): cần 11, còn 10. Giảm số lượng hoặc nhập thêm kho.", TestName = "UTCID04")]
    [TestCase(0, "Mang đi", BadOrder, TestName = "UTCID07")]
    [TestCase(1000, "Tại chỗ", Changed, TestName = "UTCID09")]
    [TestCase(2, "Giao hàng", BadService, TestName = "UTCID10")]
    public void Invalid_cart_is_refused(int quantity, string serviceType, string message)
    {
        OpenShift();
        AssertRefused(Cart(quantity), serviceType, message);
    }

    [TestCase(TestName = "UTCID06")]
    public void Empty_cart_is_refused()
    {
        OpenShift();
        AssertRefused(Array.Empty<OrderItem>(), "Mang đi", BadOrder);
    }

    [TestCase(TestName = "UTCID11")]
    public void Discontinued_item_is_refused()
    {
        OpenShift();
        _coffee.IsActive = false;
        AssertRefused(Cart(2), "Mang đi", Discontinued);
    }

    [TestCase(TestName = "UTCID12")]
    public void Sold_out_item_is_refused()
    {
        OpenShift();
        _coffee.IsSoldOut = true;
        AssertRefused(Cart(2), "Mang đi", SoldOut);
    }

    [TestCase(TestName = "UTCID13")]
    public void Removed_size_is_refused()
    {
        OpenShift();
        _coffee.Sizes.RemoveAll(s => s.Name == "L");
        AssertRefused(Cart(1, "L"), "Tại chỗ", SizeGone);
    }

    [TestCase(TestName = "UTCID14")]
    public void Closed_shift_is_refused() => AssertRefused(Cart(2), "Mang đi", NoShift); // shift starts closed

    [TestCase(TestName = "UTCID15")]
    public void Other_staff_cannot_use_the_owners_shift()
    {
        OpenShift();
        _host.Auth.CreateAccount("staff", "staff123", "Cashier");
        _host.Auth.Login("staff", "staff123");
        AssertRefused(Cart(2), "Mang đi", $"Ca đang thuộc về {TestHost.Owner}. Hãy đăng nhập đúng nhân viên.");
    }

    private void AssertRefused(IEnumerable<OrderItem> cart, string serviceType, string message)
    {
        var ex = Assert.Throws<InvalidOperationException>(() => Store.ValidateCheckoutCart(cart, serviceType));
        Assert.That(ex!.Message, Is.EqualTo(message));
        Assert.That(Stock, Is.EqualTo(new[] { 10, 10, 10 }));
    }
}
