using TheCafePOS_WPF.Core;
using Microsoft.Data.Sqlite;
using TheCafePOS_WPF.Models;
using TheCafePOS_WPF.Services;
using TheCafePOS_WPF.ViewModels;

/// <summary>
/// VAT, loyalty stamps, mixed payment, bill splitting, receipts, purchasing, stock alerts and shrinkage.
/// Boundary values are listed as [TestCase] rows so each partition shows up as its own test case.
/// </summary>
[TestFixture, FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class PosFeatureTests
{
    private const string Owner = "feature-owner", OwnerPass = "FeaturePass!2026";
    private readonly string _dataDirectory = Path.Combine(Path.GetTempPath(), "thecafepos-tests", Guid.NewGuid().ToString("N"));
    private Product _product = null!;

    private DataStoreService Store => TestHost.Store;
    private AuthService Auth => TestHost.Auth;
    private static DateTime Today => DataStoreService.CafeNow.Date;

    [SetUp]
    public void SetUp()
    {
        TestHost.Start(_dataDirectory);
        Auth.CreateAccount(Owner, OwnerPass, "Owner");
        Auth.Login(Owner, OwnerPass);
        var category = new Category { Name = "Feature test" };
        Store.SaveCategory(category);
        _product = new Product { Name = "Feature coffee", CategoryId = category.Id, BasePrice = 50000 };
        Store.SaveProduct(_product);
        Store.OpenShift(100000);
    }

    [TearDown]
    public void TearDown()
    {
        TestHost.Stop();
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(_dataDirectory, true); }
        catch (IOException) { }
    }

    private OrderItem Item(int quantity = 1) => OrderConfigurationService.Create(_product, "M", 100, 100, quantity, Array.Empty<(string, int)>(), "", Store.Products);
    private OrderItem[] Cart(int cups) => new[] { Item(cups) };
    private void Approve(string action) => Auth.Approve(Owner, OwnerPass, action);
    private void Restart() { TestHost.Start(_dataDirectory); Auth.Login(Owner, OwnerPass); }

    private void SetVat(int percent, bool included)
    {
        var s = Store.Settings;
        Store.SaveSettings(new StoreSettings { ShopName = "Feature Cafe", Address = "1 Test St", Phone = "0281234567", CashierDiscountLimitPercent = s.CashierDiscountLimitPercent, Channels = s.Channels, VatPercent = percent, PricesIncludeVat = included, ReceiptFooter = "Hẹn gặp lại" });
    }

    #region VAT
    [TestCase(100000, 8, false, 8000)]
    [TestCase(100000, 8, true, 7407)]   // 100.000 × 8/108 = 7.407,4
    [TestCase(54000, 10, true, 4909)]
    [TestCase(12345, 8, false, 988)]    // 987,6 rounds up
    [TestCase(5, 10, false, 1)]         // 0,5 rounds away from zero
    [TestCase(4, 10, false, 0)]         // 0,4 rounds down
    [TestCase(0, 8, false, 0)]
    [TestCase(100000, 0, false, 0)]
    public void Vat_is_rounded_to_whole_dong(decimal net, int percent, bool included, decimal expected) =>
        Assert.That(DataStoreService.VatFor(net, percent, included), Is.EqualTo(expected));
    [TestCase(-1, false)]
    [TestCase(0, true)]
    [TestCase(10, true)]
    [TestCase(11, false)]
    public void Vat_setting_accepts_zero_to_ten_percent(int percent, bool accepted)
    {
        if (accepted) { SetVat(percent, true); Assert.That(Store.Settings.VatPercent, Is.EqualTo(percent)); }
        else Assert.Throws<InvalidOperationException>(() => SetVat(percent, true));
    }

    [Test]
    public void Vat_on_top_is_added_to_the_total_and_collected()
    {
        SetVat(8, included: false);
        Assert.Throws<InvalidOperationException>(() => Store.Checkout(Cart(2), "Cash", 100000, "vat-short", serviceType: "Tại chỗ"));
        var order = Store.Checkout(Cart(2), "Cash", 108000, "vat-ok", serviceType: "Tại chỗ");
        Assert.That(order.VatAmount, Is.EqualTo(8000));
        Assert.That(order.TotalAmount, Is.EqualTo(108000));
        Assert.That(order.VatIncluded, Is.False);
        Assert.That(order.ChangeReturned, Is.EqualTo(0));
    }

    [Test]
    public void Vat_included_is_shown_but_does_not_change_the_total()
    {
        SetVat(8, included: true);
        var order = Store.Checkout(Cart(2), "Cash", 100000, "vat-in", serviceType: "Tại chỗ");
        Assert.That(order.TotalAmount, Is.EqualTo(100000));
        Assert.That(order.VatAmount, Is.EqualTo(7407));
    }

    #endregion

    #region Loyalty stamps

    private void SetStamps(int count, decimal amount)
    {
        var s = Store.Settings;
        s.StampsForReward = count; s.StampRewardAmount = amount;
        Store.SaveSettings(s);
    }

    private Customer MemberWith(int stamps)
    {
        var member = Store.RegisterCustomer("0987654321", "Khách tích ly");
        member.Stamps = stamps;
        return member;
    }

    private OrderItem Food()
    {
        var cake = Store.Products.FirstOrDefault(p => p.Name == "Bánh test");
        if (cake is null)
        {
            cake = new Product { Name = "Bánh test", CategoryId = _product.CategoryId, BasePrice = 30000, IsRetailItem = true, Sizes = new() };
            Store.SaveProduct(cake);
        }
        return OrderConfigurationService.Create(cake, "", 100, 100, 1, Array.Empty<(string, int)>(), "", Store.Products);
    }

    [Test]
    public void Only_drinks_are_stamped()
    {
        var member = MemberWith(0);
        var order = Store.Checkout(new[] { Item(3), Food() }, "Cash", 200000, "stamp-drinks", serviceType: "Tại chỗ", customerPhone: member.Phone);
        Assert.That(order.StampsEarned, Is.EqualTo(3));
        Assert.That(member.Stamps, Is.EqualTo(3));
        Assert.That(DataStoreService.StampsFor(new[] { Food() }), Is.EqualTo(0));
    }
    [TestCase(9, false)]   // one cup short
    [TestCase(10, true)]   // exactly enough
    [TestCase(11, true)]
    public void Reward_needs_enough_stamps(int stamps, bool allowed)
    {
        var member = MemberWith(stamps);
        Assert.That(Store.CanUseReward(member), Is.EqualTo(allowed));
        void Pay() => Store.Checkout(Cart(1), "Cash", 50000, "reward-boundary", serviceType: "Tại chỗ", customerPhone: member.Phone, useReward: true);
        if (allowed) Pay(); else Assert.Throws<InvalidOperationException>(Pay);
    }

    [Test]
    public void Reward_takes_the_set_amount_and_spends_the_stamps()
    {
        var member = MemberWith(12);
        var order = Store.Checkout(Cart(2), "Cash", 100000, "reward-use", serviceType: "Tại chỗ", customerPhone: member.Phone, useReward: true);
        Assert.That(order.RewardAmount, Is.EqualTo(20000));
        Assert.That(order.TotalAmount, Is.EqualTo(80000));
        Assert.That(order.StampsRedeemed, Is.EqualTo(10));
        Assert.That(member.Stamps, Is.EqualTo(4));   // 12 − 10 used + 2 new cups
    }

    [Test]
    public void Reward_bigger_than_the_order_makes_it_free_and_cash_only()
    {
        SetStamps(10, 100000);
        var member = MemberWith(20);
        Assert.Throws<InvalidOperationException>(() => Store.Checkout(Cart(1), "VietQR", 0, "free-qr", qrApproved: true, serviceType: "Tại chỗ", customerPhone: member.Phone, useReward: true));
        var order = Store.Checkout(Cart(1), "Cash", 0, "free-cash", serviceType: "Tại chỗ", customerPhone: member.Phone, useReward: true);
        Assert.That(order.RewardAmount, Is.EqualTo(50000));   // never more than the order
        Assert.That(order.TotalAmount, Is.EqualTo(0));
    }

    [Test]
    public void Reward_needs_a_member_and_a_counter_order()
    {
        Assert.Throws<InvalidOperationException>(() => Store.Checkout(Cart(1), "Cash", 50000, "no-member", serviceType: "Tại chỗ", useReward: true));
        var member = MemberWith(10);
        Assert.Throws<InvalidOperationException>(() => Store.Checkout(Cart(1), "Platform", 0, "app-reward", channel: "GrabFood", customerPhone: member.Phone, useReward: true));
    }

    [Test]
    public void Full_refund_takes_back_new_stamps_and_returns_the_used_ones()
    {
        var member = MemberWith(10);
        var order = Store.Checkout(Cart(1), "Cash", 50000, "reward-refund", serviceType: "Tại chỗ", customerPhone: member.Phone, useReward: true);
        Assert.That(member.Stamps, Is.EqualTo(1));
        Approve(DataStoreService.RefundAction("refund-stamps", order.Id, order.TotalAmount, "Khách trả món", ""));
        Store.RefundOrder("refund-stamps", order.Id, order.TotalAmount, "Khách trả món", "");
        Assert.That(member.Stamps, Is.EqualTo(10));
    }
    [TestCase(0, 20000)]
    [TestCase(51, 20000)]
    [TestCase(10, 999)]
    [TestCase(10, 1000001)]
    [TestCase(10, 1500.5)]
    public void Invalid_stamp_settings_are_refused(int count, decimal amount) =>
        Assert.Throws<InvalidOperationException>(() => SetStamps(count, amount));

    [Test]
    public void View_model_applies_the_reward_by_itself_and_matches_checkout()
    {
        SetVat(10, included: false);
        var member = MemberWith(10);
        var vm = new MainViewModel(Store, Store, Store, Store, Store, Store, Auth, TestHost.Holds, TestHost.Stickers);
        vm.AddItem(Item(2));
        vm.SetCustomer(member.Phone);
        Assert.That(vm.UseReward, Is.True);
        Assert.That(vm.RewardAmount, Is.EqualTo(20000));
        Assert.That(vm.PayableTotal, Is.EqualTo(88000));              // 80.000 + 10% VAT
        Assert.That(vm.CustomerLine, Does.Contain("10/10 ly"));
        vm.SetCustomer("");
        Assert.That(vm.RewardAmount, Is.EqualTo(0));
        vm.SetCustomer(member.Phone);
        var order = vm.CompleteCheckout("Cash", 100000);
        Assert.That(order.TotalAmount, Is.EqualTo(88000));
    }

    [Test]
    public void Cancelled_order_cannot_be_reopened()
    {
        var order = Store.Checkout(Cart(1), "Cash", 50000, "reopen-cancelled", serviceType: "Tại chỗ");
        Approve(DataStoreService.RefundAction("reopen-cancel", order.Id, order.TotalAmount, DataStoreService.CancelReason("Khách đổi ý"), ""));
        Store.CancelOrder("reopen-cancel", order.Id, "Khách đổi ý", "");

        Assert.Throws<InvalidOperationException>(() => Store.UpdateFulfillment(order.Id, "reopen", reason: "Thử mở lại"));
        Assert.That(Store.CompletedOrders.Single(o => o.Id == order.Id).FulfillmentStatus, Is.EqualTo("Dừng phục vụ"));
    }

    [Test]
    public void Barista_reprints_only_the_chosen_cups_of_an_order()
    {
        var order = new Order { DailyOrderNumber = 42, Items = { new OrderItem { ProductName = "Latte", Quantity = 3, IsBeverage = true } } };
        int logsBefore = Store.StickerLogs.Count;
        var cups = TestHost.Stickers.StickersForOrder(order);
        Assert.That(cups.Select(c => c.Index), Is.EqualTo(new[] { 1, 2, 3 }));
        Assert.That(Store.StickerLogs.Count, Is.EqualTo(logsBefore)); // listing the cups prints nothing

        TestHost.Stickers.ReprintSticker(cups[1], "Làm đổ ly / Pha lại", "barista");
        var log = Store.StickerLogs.Skip(logsBefore).Single();
        Assert.That((log.DailyOrderNumber, log.StickerIndex, log.TotalStickers), Is.EqualTo((42, 2, 3)));
        Assert.That(log.Reason, Does.StartWith("Reprint"));
    }

    #endregion

    #region Transfer confirmed by the cashier

    [Test]
    public void Cashier_confirmation_completes_a_transfer_for_that_amount_only()
    {
        Auth.ConfirmTransferByStaff(AuthService.PaymentApprovalAction("staff-qr", 50000));
        Assert.Throws<InvalidOperationException>(() => Store.Checkout(Cart(2), "VietQR", 0, "staff-qr", qrApproved: true));
        var order = Store.Checkout(Cart(1), "VietQR", 0, "staff-qr", qrApproved: true);
        Assert.That(order.PaymentMethod, Is.EqualTo("VietQR"));
        Assert.That(order.TotalAmount, Is.EqualTo(50000));
    }

    #endregion

    #region Mixed payment

    [Test]
    public void Mixed_payment_keeps_cash_in_the_drawer_and_transfer_out_of_it()
    {
        decimal drawer = Store.ExpectedCash;
        Approve(AuthService.PaymentApprovalAction("mixed", 30000));
        var order = Store.Checkout(Cart(2), "Mixed", 80000, "mixed", qrApproved: true, serviceType: "Tại chỗ", transferAmount: 30000);
        Assert.That(order.TotalAmount, Is.EqualTo(100000));
        Assert.That(order.TransferAmount, Is.EqualTo(30000));
        Assert.That(order.CashPortion, Is.EqualTo(70000));
        Assert.That(order.ChangeReturned, Is.EqualTo(10000));
        Assert.That(Store.ExpectedCash, Is.EqualTo(drawer + 70000));

        var report = ReportService.Calculate(Store.CompletedOrders, Today, Today);
        Assert.That(report.Cash, Is.EqualTo(70000));
        Assert.That(report.Transfer, Is.EqualTo(30000));
    }
    [TestCase(0, 100000)]       // no transfer part: use plain cash
    [TestCase(100000, 0)]       // whole total by transfer: use VietQR
    [TestCase(-1000, 101000)]
    [TestCase(30000, 69999)]    // cash 1đ short of its part
    public void Mixed_payment_rejects_invalid_splits(decimal transfer, decimal cash)
    {
        Approve(AuthService.PaymentApprovalAction("bad-mixed", transfer));
        Assert.Throws<InvalidOperationException>(() => Store.Checkout(Cart(2), "Mixed", cash, "bad-mixed", qrApproved: true, serviceType: "Tại chỗ", transferAmount: transfer));
        Assert.That(Store.CompletedOrders, Is.Empty);
    }

    [Test]
    public void Mixed_payment_needs_the_transfer_confirmed_for_that_amount()
    {
        Approve(AuthService.PaymentApprovalAction("mixed-approval", 20000));
        Assert.Throws<InvalidOperationException>(() => Store.Checkout(Cart(2), "Mixed", 70000, "mixed-approval", qrApproved: true, serviceType: "Tại chỗ", transferAmount: 30000));
        Assert.Throws<InvalidOperationException>(() => Store.Checkout(Cart(2), "Cash", 100000, "cash-with-transfer", serviceType: "Tại chỗ", transferAmount: 30000));
    }

    [Test]
    public void Mixed_refunds_give_cash_back_first_and_need_a_reference_for_the_rest()
    {
        Approve(AuthService.PaymentApprovalAction("mixed-refund", 30000));
        var order = Store.Checkout(Cart(2), "Mixed", 70000, "mixed-refund", qrApproved: true, serviceType: "Tại chỗ", transferAmount: 30000);
        decimal drawer = Store.ExpectedCash;

        Approve(DataStoreService.RefundAction("r1", order.Id, 50000, "Món lỗi", ""));
        var first = Store.RefundOrder("r1", order.Id, 50000, "Món lỗi", "");
        Assert.That(first.DrawerAmount, Is.EqualTo(50000));
        Assert.That(Store.ExpectedCash, Is.EqualTo(drawer - 50000));

        // 20.000 cash is left, so 30.000 needs 10.000 by transfer and therefore a reference.
        Approve(DataStoreService.RefundAction("r2", order.Id, 30000, "Món lỗi", ""));
        Assert.Throws<InvalidOperationException>(() => Store.RefundOrder("r2", order.Id, 30000, "Món lỗi", ""));
        Approve(DataStoreService.RefundAction("r3", order.Id, 30000, "Món lỗi", "FT123"));
        var second = Store.RefundOrder("r3", order.Id, 30000, "Món lỗi", "FT123");
        Assert.That(second.DrawerAmount, Is.EqualTo(20000));
        Assert.That(Store.ExpectedCash, Is.EqualTo(drawer - 70000));
    }

    [Test]
    public void Report_splits_a_mixed_refund_into_cash_and_transfer()
    {
        Approve(AuthService.PaymentApprovalAction("mixed-report", 30000));
        var order = Store.Checkout(Cart(1), "Mixed", 20000, "mixed-report", qrApproved: true, serviceType: "Tại chỗ", transferAmount: 30000);
        Approve(DataStoreService.RefundAction("mr", order.Id, 50000, "Món lỗi", "FT1"));
        Store.RefundOrder("mr", order.Id, 50000, "Món lỗi", "FT1");

        var report = ReportService.Calculate(Store.CompletedOrders, Today, Today, refunds: Store.Refunds);
        Assert.That(report.CashRefunded, Is.EqualTo(20000));
        Assert.That(report.TransferRefunded, Is.EqualTo(30000));
    }

    [Test]
    public void Failed_cancel_save_changes_nothing_and_can_be_retried()
    {
        var order = Paid("atomic-cancel");
        void Sql(string text)
        {
            using var connection = new SqliteConnection($"Data Source={TestHost.Database.DatabasePath}");
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = text;
            command.ExecuteNonQuery();
        }
        // Refuses any save that contains a cancelled order, as if the app died at that write.
        Sql("""CREATE TRIGGER block_cancel BEFORE UPDATE ON documents WHEN NEW.payload LIKE '%"IsCancelled":true%' BEGIN SELECT RAISE(ABORT, 'blocked'); END""");
        void Cancel()
        {
            Approve(DataStoreService.RefundAction("ac", order.Id, order.TotalAmount, DataStoreService.CancelReason("Khách đổi ý"), ""));
            Store.CancelOrder("ac", order.Id, "Khách đổi ý", "");
        }

        Assert.Throws<SqliteException>(Cancel);
        Assert.That(Store.Refunds, Is.Empty);
        Assert.That(Store.CompletedOrders.Single(o => o.Id == order.Id).RefundedAmount, Is.EqualTo(0));

        Sql("DROP TRIGGER block_cancel");
        Cancel();
        Assert.That(Store.CompletedOrders.Single(o => o.Id == order.Id).IsCancelled, Is.True);
        Assert.That(Store.Refunds, Has.Exactly(1).Items);
    }

    #endregion

    #region Split bill

    [Test]
    public void Split_bill_moves_chosen_lines_to_a_new_held_order()
    {
        var vm = new MainViewModel(Store, Store, Store, Store, Store, Store, Auth, TestHost.Holds, TestHost.Stickers);
        var a = Item(1); var b = Item(2); var c = Item(3);
        vm.AddItem(a); vm.AddItem(b); vm.AddItem(c);
        int held = TestHost.Holds.HeldOrders.Count;

        Assert.That(vm.SplitBill(Array.Empty<OrderItem>()), Is.Not.Null);
        Assert.That(vm.SplitBill(new[] { a, b, c }), Is.Not.Null);
        Assert.That(vm.CartItems.Count, Is.EqualTo(3));

        Assert.That(vm.SplitBill(new[] { b, c }), Is.Null);
        Assert.That(vm.CartItems, Is.EqualTo(new[] { a }));
        Assert.That(vm.Subtotal, Is.EqualTo(50000));
        Assert.That(TestHost.Holds.HeldOrders.Count, Is.EqualTo(held + 1));
        var split = TestHost.Holds.HeldOrders[0];
        Assert.That(split.Items.Sum(i => i.Quantity), Is.EqualTo(5));
        Assert.That(split.TotalAmount, Is.EqualTo(250000));
        Assert.That(split.Note, Does.StartWith("Tách từ đơn"));
    }

    [Test]
    public void Quick_add_uses_defaults_and_stacks_on_the_same_default_line()
    {
        var vm = new MainViewModel(Store, Store, Store, Store, Store, Store, Auth, TestHost.Holds, TestHost.Stickers);
        var first = vm.QuickAdd(_product);
        Assert.That(vm.QuickAdd(_product), Is.SameAs(first));
        Assert.That(vm.CartItems, Has.Exactly(1).Items);
        Assert.That(first.Quantity, Is.EqualTo(2));
        Assert.That(first.Size, Is.EqualTo(_product.DefaultSize));

        // A customised line (note, toppings, other options) is never merged into.
        first.Note = "Đá để riêng";
        var second = vm.QuickAdd(_product);
        Assert.That(second, Is.Not.SameAs(first));
        Assert.That(vm.CartItems.Count, Is.EqualTo(2));
        Assert.That(vm.Subtotal, Is.EqualTo(100000 + 50000));
    }

    [Test]
    public void Quick_add_refuses_products_that_cannot_be_sold()
    {
        var vm = new MainViewModel(Store, Store, Store, Store, Store, Store, Auth, TestHost.Holds, TestHost.Stickers);
        _product.IsActive = false;
        Store.SaveProduct(_product);
        Assert.Throws<InvalidOperationException>(() => vm.QuickAdd(_product));
        Assert.That(vm.CartItems, Is.Empty);
    }
    [TestCase("", "", "")]
    [TestCase("Đá để riêng", "Đá để riêng", "")]
    [TestCase("Không ống hút, ghi tên An", "Không ống hút", "ghi tên An")]
    [TestCase("Túi riêng, Đá để riêng", "Đá để riêng|Túi riêng", "")]
    public void Quick_notes_round_trip_through_the_saved_note(string note, string chips, string freeText)
    {
        var (picked, rest) = TheCafePOS_WPF.Views.Dialogs.OptionCustomModal.SplitNote(note);
        Assert.That(picked.OrderBy(c => c), Is.EqualTo(chips.Split('|', StringSplitOptions.RemoveEmptyEntries).OrderBy(c => c)));
        Assert.That(rest, Is.EqualTo(freeText));
        // Saving again lists chips in their on-screen order, then the free text.
        string saved = TheCafePOS_WPF.Views.Dialogs.OptionCustomModal.JoinNote(picked, rest);
        Assert.That((picked, rest), Is.EqualTo(TheCafePOS_WPF.Views.Dialogs.OptionCustomModal.SplitNote(saved)).Using(new NoteComparer()));
    }

    private sealed class NoteComparer : IEqualityComparer<(HashSet<string> Picked, string FreeText)>
    {
        public bool Equals((HashSet<string> Picked, string FreeText) a, (HashSet<string> Picked, string FreeText) b) => a.Picked.SetEquals(b.Picked) && a.FreeText == b.FreeText;
        public int GetHashCode((HashSet<string> Picked, string FreeText) obj) => obj.FreeText.GetHashCode();
    }

    #endregion

    #region Receipt

    [Test]
    public void Receipt_fits_80mm_paper_and_lists_every_adjustment()
    {
        SetVat(8, included: true);
        var member = Store.RegisterCustomer("0901234567", "Khách Hóa Đơn Có Tên Rất Dài Để Kiểm Tra Cắt Dòng");
        member.Stamps = 10;
        Approve(AuthService.PaymentApprovalAction("receipt", 20000));
        var order = Store.Checkout(new[] { Item(1), Item(2) }, "Mixed", 200000, "receipt", qrApproved: true, serviceType: "Tại chỗ", customerPhone: member.Phone, useReward: true, transferAmount: 20000);
        var lines = ReceiptService.Lines(order, Store.Settings, Store.FindCustomer(member.Phone));
        string text = string.Join("\n", lines);

        foreach (var l in lines) Assert.That(l.Length <= ReceiptService.Width, Is.True, $"Line too wide ({l.Length}): {l}");
        Assert.That(text, Does.Contain("FEATURE CAFE"));
        Assert.That(text, Does.Contain($"#{order.DailyOrderNumber:D2}"));
        Assert.That(text, Does.Contain("Ưu đãi đủ 10 ly"));
        Assert.That(text, Does.Contain("3/10 ly"));
        Assert.That(text, Does.Contain("Đã gồm VAT 8%"));
        Assert.That(text, Does.Contain($"{order.TotalAmount:N0}đ"));
        Assert.That(text, Does.Contain("Chuyển khoản"));
        Assert.That(text, Does.Contain("*******567"));
        Assert.That(text, Does.Not.Contain("0901234567"));
        Assert.That(text, Does.Contain("Hẹn gặp lại"));
        Assert.That(ReceiptService.Text(order, Store.Settings, reprint: true), Does.Contain("(IN LẠI)"));
    }

    #endregion

    #region Bar queue: first paid, first made

    private Order Paid(string id) => Store.Checkout(Cart(1), "Cash", 50000, id, serviceType: "Tại chỗ");

    [Test]
    public void Bar_queue_lists_orders_first_paid_first_and_points_at_the_oldest_to_make()
    {
        var a = Paid("q-a"); var b = Paid("q-b"); var c = Paid("q-c");
        var today = DataStoreService.CafeNow;
        Assert.That(Store.BarQueue(today).Select(o => o.Id), Is.EqualTo(new[] { a.Id, b.Id, c.Id }));
        Assert.That(Store.NextToMake(today)!.Id, Is.EqualTo(a.Id));

        Store.UpdateFulfillment(a.Id, "all-ready");
        Assert.That(Store.NextToMake(today)!.Id, Is.EqualTo(b.Id));              // a is made, b is next
        Assert.That(Store.BarQueue(today).Any(o => o.Id == a.Id), Is.True);     // still waiting to be handed over

        Store.UpdateFulfillment(a.Id, "all-delivered");
        Assert.That(Store.BarQueue(today).Any(o => o.Id == a.Id), Is.False);
    }

    [Test]
    public void Making_an_order_out_of_turn_is_allowed_but_names_the_older_one()
    {
        var a = Paid("t-a"); var b = Paid("t-b"); var c = Paid("t-c");
        Assert.That(Store.OlderStillMaking(c.Id)!.Id, Is.EqualTo(a.Id));
        Assert.That(Store.OlderStillMaking(a.Id), Is.Null);                     // the oldest has nobody ahead

        Store.UpdateFulfillment(c.Id, "all-ready");                    // out of turn: not blocked
        Assert.That(Store.CompletedOrders.Single(o => o.Id == c.Id).FulfillmentStatus, Is.EqualTo("Chờ giao"));

        Store.UpdateFulfillment(a.Id, "all-ready");
        Assert.That(Store.OlderStillMaking(c.Id)!.Id, Is.EqualTo(b.Id));
        Store.UpdateFulfillment(b.Id, "all-ready");
        Assert.That(Store.OlderStillMaking(c.Id), Is.Null);
        Assert.That(Store.NextToMake(DataStoreService.CafeNow), Is.Null);       // everything made
    }

    [Test]
    public void Cancelled_orders_leave_the_bar_queue()
    {
        var a = Paid("x-a"); var b = Paid("x-b");
        Approve(DataStoreService.RefundAction("x-cancel", a.Id, a.TotalAmount, DataStoreService.CancelReason("Khách đổi ý"), ""));
        Store.CancelOrder("x-cancel", a.Id, "Khách đổi ý", "");
        Assert.That(Store.BarQueue(DataStoreService.CafeNow).Select(o => o.Id), Is.EqualTo(new[] { b.Id }));
        Assert.That(Store.NextToMake(DataStoreService.CafeNow)!.Id, Is.EqualTo(b.Id));
    }

    #endregion

    #region Menu order and best sellers

    private MainViewModel Vm()
    {
        var vm = new MainViewModel(Store, Store, Store, Store, Store, Store, Auth, TestHost.Holds, TestHost.Stickers);
        vm.ReloadMenu();
        return vm;
    }

    [Test]
    public void Items_in_a_category_are_listed_a_to_z_and_editing_keeps_the_place()
    {
        var cat = new Category { Name = "Thứ tự test" };
        Store.SaveCategory(cat);
        foreach (var n in new[] { "Trà Đào", "Bạc Xỉu", "Americano" }) Store.SaveProduct(new Product { Name = n, CategoryId = cat.Id, BasePrice = 30000 });
        var vm = Vm();
        vm.SelectCategory(cat.Id);
        Assert.That(vm.MenuItems.Select(t => t.Product.Name), Is.EqualTo(new[] { "Americano", "Bạc Xỉu", "Trà Đào" }));

        int before = Store.Products.FindIndex(p => p.Name == "Bạc Xỉu");
        var edited = Store.Products[before]; edited.BasePrice = 35000;
        Store.SaveProduct(edited);
        Assert.That(Store.Products.FindIndex(p => p.Name == "Bạc Xỉu"), Is.EqualTo(before));   // not moved to the end
    }

    private Product AddDrink(string name)
    {
        var p = new Product { Name = name, CategoryId = _product.CategoryId, BasePrice = 30000 };
        Store.SaveProduct(p);
        return p;
    }

    private void Sell(Product p, int cups, string id) =>
        Store.Checkout(new[] { OrderConfigurationService.Create(p, "M", 100, 100, cups, Array.Empty<(string, int)>(), "", Store.Products) }, "Cash", 1000000, id, serviceType: "Tại chỗ");

    [Test]
    public void Best_sellers_lead_the_all_list_with_a_mark()
    {
        var zebra = AddDrink("Zebra Latte");                     // last by name
        Sell(zebra, 3, "best-1");
        var vm = Vm();
        Assert.That(vm.MenuItems[0].Product.Id, Is.EqualTo(zebra.Id));       // first despite its name
        Assert.That(vm.MenuItems[0].IsBestSeller, Is.True);
        Assert.That(vm.CategoryList.Any(c => c.Name == "Bán chạy"), Is.False);   // no separate section any more
        foreach (var tile in vm.MenuItems.Skip(1).Where(t => t.Product.Id != _product.Id)) Assert.That(tile.IsBestSeller, Is.False);
    }

    [Test]
    public void Plain_order_setting_turns_best_sellers_first_off()
    {
        var zebra = AddDrink("Zebra Latte");
        Sell(zebra, 3, "plain-1");
        var settings = Store.Settings; settings.BestSellersFirst = false; Store.SaveSettings(settings);
        var vm = Vm();
        Assert.That(vm.MenuItems[0].Product.Id, Is.Not.EqualTo(zebra.Id));
        Assert.That(vm.MenuItems.Any(t => t.IsBestSeller), Is.False);
    }

    [Test]
    public void Cancelled_orders_do_not_count_as_best_sellers()
    {
        var zebra = AddDrink("Zebra Latte");
        var order = Store.Checkout(new[] { OrderConfigurationService.Create(zebra, "M", 100, 100, 3, Array.Empty<(string, int)>(), "", Store.Products) }, "Cash", 1000000, "best-cancel", serviceType: "Tại chỗ");
        Approve(DataStoreService.RefundAction("best-cancel-r", order.Id, order.TotalAmount, DataStoreService.CancelReason("Khách đổi ý"), ""));
        Store.CancelOrder("best-cancel-r", order.Id, "Khách đổi ý", "");
        Assert.That(Vm().MenuItems.Any(t => t.IsBestSeller), Is.False);
    }

    #endregion

    #region Shift status in the header
    [TestCase(6, 0, "Ca sáng")]
    [TestCase(10, 59, "Ca sáng")]
    [TestCase(11, 0, "Ca chiều")]
    [TestCase(16, 59, "Ca chiều")]
    [TestCase(17, 0, "Ca tối")]
    [TestCase(23, 30, "Ca tối")]
    public void Shift_is_named_by_its_start_time(int hour, int minute, string expected) =>
        Assert.That(MainViewModel.ShiftName(new DateTime(2026, 12, 2, hour, minute, 0)), Is.EqualTo(expected));

    [Test]
    public void Header_shows_the_shift_since_when_and_for_how_long()
    {
        var vm = Vm();
        var start = Store.CurrentShift.StartTime;
        // The shift opens at the time the test runs, so "now" may fall after midnight; the start then also shows its date.
        string From(DateTime now) => now.Date == start.Date ? $"{start:HH:mm}" : $"{start:HH:mm dd/MM}";
        var later = start.AddHours(3).AddMinutes(12);
        var (title, detail) = vm.ShiftHeader(later);
        Assert.That(title, Is.EqualTo(MainViewModel.ShiftName(start)));
        Assert.That(detail, Is.EqualTo($"{From(later)} → nay · 3 giờ 12 phút"));
        Assert.That(vm.ShiftHeader(start.AddMinutes(5)).Detail, Is.EqualTo($"{From(start.AddMinutes(5))} → nay · 5 phút"));
        // Always past midnight, whatever time the test runs.
        var nextDay = start.Date.AddDays(1).AddHours(1);
        Assert.That(vm.ShiftHeader(nextDay).Detail, Does.StartWith($"{start:HH:mm dd/MM} → nay · "));

        Store.CloseShift(Store.ExpectedCash);
        Assert.That(vm.ShiftHeader(CafeClock.Now).Title, Is.EqualTo("Chưa mở ca"));
    }

    #endregion

    #region Featured menu sections

    [Test]
    public void Item_can_also_show_in_a_featured_section_like_new_items()
    {
        var featured = new Category { Name = "Món Mới Phải Thử test" };
        Store.SaveCategory(featured);
        // Duplicates, the main category and unknown ids are dropped when saving.
        _product.FeaturedCategoryIds = new() { featured.Id, _product.CategoryId, "missing", featured.Id };
        Store.SaveProduct(_product);
        Assert.That(Store.Products.Single(p => p.Id == _product.Id).FeaturedCategoryIds, Is.EqualTo(new[] { featured.Id }));

        var vm = new MainViewModel(Store, Store, Store, Store, Store, Store, Auth, TestHost.Holds, TestHost.Stickers);
        vm.ReloadMenu();
        vm.SelectCategory(featured.Id);
        Assert.That(vm.MenuItems.Any(t => t.Product.Id == _product.Id), Is.True);

        _product.FeaturedCategoryIds = new();
        Store.SaveProduct(_product);
        vm.ReloadMenu();
        vm.SelectCategory(featured.Id);
        Assert.That(vm.MenuItems.Any(t => t.Product.Id == _product.Id), Is.False);
    }

    #endregion

    #region Packaging low stock and waste

    private PackagingItem Cup => Store.PackagingInventory.Single(p => p.Id == "pack-1");
    [TestCase(1, false)]   // one above the threshold
    [TestCase(0, true)]    // at the threshold counts as low
    public void Packaging_is_low_at_or_below_its_threshold(int aboveThreshold, bool low)
    {
        Store.UpdateStock("pack-1", "Kiểm kê", Cup.WarningThreshold + aboveThreshold, "Đếm cuối ngày");
        Assert.That(Cup.IsLowStock, Is.EqualTo(low));
    }

    [Test]
    public void Packaging_waste_needs_a_positive_amount_within_stock()
    {
        int before = Cup.StockQuantity;
        Assert.Throws<InvalidOperationException>(() => Store.UpdateStock("pack-1", DataStoreService.WasteMovement, 0, "Rơi vỡ"));
        Assert.Throws<InvalidOperationException>(() => Store.UpdateStock("pack-1", DataStoreService.WasteMovement, before + 1, "Rơi vỡ"));
        Store.UpdateStock("pack-1", DataStoreService.WasteMovement, 5, "Rơi vỡ");
        Assert.That(Cup.StockQuantity, Is.EqualTo(before - 5));
        Assert.That(Store.StockMovements.Any(m => m.Type == DataStoreService.WasteMovement && m.Change == -5), Is.True);
    }

    #endregion
}
