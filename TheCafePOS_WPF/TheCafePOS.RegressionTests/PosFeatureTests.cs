using Microsoft.Data.Sqlite;
using TheCafePOS_WPF.Models;
using TheCafePOS_WPF.Services;
using TheCafePOS_WPF.ViewModels;
using Xunit;

/// <summary>
/// VAT, loyalty stamps, mixed payment, bill splitting, receipts, purchasing, stock alerts and shrinkage.
/// Boundary values are listed as theory rows so each partition shows up as its own test case.
/// </summary>
public sealed class PosFeatureTests : IDisposable
{
    private const string Owner = "feature-owner", OwnerPass = "FeaturePass!2026";
    private readonly string _dataDirectory = Path.Combine(Path.GetTempPath(), "thecafepos-tests", Guid.NewGuid().ToString("N"));
    private Product _product = null!;

    private DataStoreService Store => TestHost.Store;
    private AuthService Auth => TestHost.Auth;
    private static DateTime Today => DataStoreService.CafeNow.Date;

    public PosFeatureTests()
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

    public void Dispose()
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

    [Theory]
    [InlineData(100000, 8, false, 8000)]
    [InlineData(100000, 8, true, 7407)]   // 100.000 × 8/108 = 7.407,4
    [InlineData(54000, 10, true, 4909)]
    [InlineData(12345, 8, false, 988)]    // 987,6 rounds up
    [InlineData(5, 10, false, 1)]         // 0,5 rounds away from zero
    [InlineData(4, 10, false, 0)]         // 0,4 rounds down
    [InlineData(0, 8, false, 0)]
    [InlineData(100000, 0, false, 0)]
    public void Vat_is_rounded_to_whole_dong(decimal net, int percent, bool included, decimal expected) =>
        Assert.Equal(expected, DataStoreService.VatFor(net, percent, included));

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(10, true)]
    [InlineData(11, false)]
    public void Vat_setting_accepts_zero_to_ten_percent(int percent, bool accepted)
    {
        if (accepted) { SetVat(percent, true); Assert.Equal(percent, Store.Settings.VatPercent); }
        else Assert.Throws<InvalidOperationException>(() => SetVat(percent, true));
    }

    [Fact]
    public void Vat_on_top_is_added_to_the_total_and_collected()
    {
        SetVat(8, included: false);
        Assert.Throws<InvalidOperationException>(() => Store.Checkout(Cart(2), "Cash", 100000, "vat-short", serviceType: "Tại chỗ"));
        var order = Store.Checkout(Cart(2), "Cash", 108000, "vat-ok", serviceType: "Tại chỗ");
        Assert.Equal(8000, order.VatAmount);
        Assert.Equal(108000, order.TotalAmount);
        Assert.False(order.VatIncluded);
        Assert.Equal(0, order.ChangeReturned);
    }

    [Fact]
    public void Vat_included_is_shown_but_does_not_change_the_total()
    {
        SetVat(8, included: true);
        var order = Store.Checkout(Cart(2), "Cash", 100000, "vat-in", serviceType: "Tại chỗ");
        Assert.Equal(100000, order.TotalAmount);
        Assert.Equal(7407, order.VatAmount);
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

    [Fact]
    public void Only_drinks_are_stamped()
    {
        var member = MemberWith(0);
        var order = Store.Checkout(new[] { Item(3), Food() }, "Cash", 200000, "stamp-drinks", serviceType: "Tại chỗ", customerPhone: member.Phone);
        Assert.Equal(3, order.StampsEarned);
        Assert.Equal(3, member.Stamps);
        Assert.Equal(0, DataStoreService.StampsFor(new[] { Food() }));
    }

    [Theory]
    [InlineData(9, false)]   // one cup short
    [InlineData(10, true)]   // exactly enough
    [InlineData(11, true)]
    public void Reward_needs_enough_stamps(int stamps, bool allowed)
    {
        var member = MemberWith(stamps);
        Assert.Equal(allowed, Store.CanUseReward(member));
        void Pay() => Store.Checkout(Cart(1), "Cash", 50000, "reward-boundary", serviceType: "Tại chỗ", customerPhone: member.Phone, useReward: true);
        if (allowed) Pay(); else Assert.Throws<InvalidOperationException>(Pay);
    }

    [Fact]
    public void Reward_takes_the_set_amount_and_spends_the_stamps()
    {
        var member = MemberWith(12);
        var order = Store.Checkout(Cart(2), "Cash", 100000, "reward-use", serviceType: "Tại chỗ", customerPhone: member.Phone, useReward: true);
        Assert.Equal(20000, order.RewardAmount);
        Assert.Equal(80000, order.TotalAmount);
        Assert.Equal(10, order.StampsRedeemed);
        Assert.Equal(4, member.Stamps);   // 12 − 10 used + 2 new cups
    }

    [Fact]
    public void Reward_bigger_than_the_order_makes_it_free_and_cash_only()
    {
        SetStamps(10, 100000);
        var member = MemberWith(20);
        Assert.Throws<InvalidOperationException>(() => Store.Checkout(Cart(1), "VietQR", 0, "free-qr", qrApproved: true, serviceType: "Tại chỗ", customerPhone: member.Phone, useReward: true));
        var order = Store.Checkout(Cart(1), "Cash", 0, "free-cash", serviceType: "Tại chỗ", customerPhone: member.Phone, useReward: true);
        Assert.Equal(50000, order.RewardAmount);   // never more than the order
        Assert.Equal(0, order.TotalAmount);
    }

    [Fact]
    public void Reward_needs_a_member_and_a_counter_order()
    {
        Assert.Throws<InvalidOperationException>(() => Store.Checkout(Cart(1), "Cash", 50000, "no-member", serviceType: "Tại chỗ", useReward: true));
        var member = MemberWith(10);
        Assert.Throws<InvalidOperationException>(() => Store.Checkout(Cart(1), "Platform", 0, "app-reward", channel: "GrabFood", customerPhone: member.Phone, useReward: true));
    }

    [Fact]
    public void Full_refund_takes_back_new_stamps_and_returns_the_used_ones()
    {
        var member = MemberWith(10);
        var order = Store.Checkout(Cart(1), "Cash", 50000, "reward-refund", serviceType: "Tại chỗ", customerPhone: member.Phone, useReward: true);
        Assert.Equal(1, member.Stamps);
        Approve(DataStoreService.RefundAction("refund-stamps", order.Id, order.TotalAmount, "Khách trả món", ""));
        Store.RefundOrder("refund-stamps", order.Id, order.TotalAmount, "Khách trả món", "");
        Assert.Equal(10, member.Stamps);
    }

    [Theory]
    [InlineData(0, 20000)]
    [InlineData(51, 20000)]
    [InlineData(10, 999)]
    [InlineData(10, 1000001)]
    [InlineData(10, 1500.5)]
    public void Invalid_stamp_settings_are_refused(int count, decimal amount) =>
        Assert.Throws<InvalidOperationException>(() => SetStamps(count, amount));

    [Fact]
    public void View_model_applies_the_reward_by_itself_and_matches_checkout()
    {
        SetVat(10, included: false);
        var member = MemberWith(10);
        var vm = new MainViewModel(Store, Store, Store, Store, Store, Store, Auth, TestHost.Holds, TestHost.Stickers);
        vm.AddItem(Item(2));
        vm.SetCustomer(member.Phone);
        Assert.True(vm.UseReward);
        Assert.Equal(20000, vm.RewardAmount);
        Assert.Equal(88000, vm.PayableTotal);              // 80.000 + 10% VAT
        Assert.Contains("10/10 ly", vm.CustomerLine);
        vm.SetCustomer("");
        Assert.Equal(0, vm.RewardAmount);
        vm.SetCustomer(member.Phone);
        var order = vm.CompleteCheckout("Cash", 100000);
        Assert.Equal(88000, order.TotalAmount);
    }

    [Fact]
    public void Cancelled_order_cannot_be_reopened()
    {
        var order = Store.Checkout(Cart(1), "Cash", 50000, "reopen-cancelled", serviceType: "Tại chỗ");
        Approve(DataStoreService.RefundAction("reopen-cancel", order.Id, order.TotalAmount, DataStoreService.CancelReason("Khách đổi ý"), ""));
        Store.CancelOrder("reopen-cancel", order.Id, "Khách đổi ý", "");

        Assert.Throws<InvalidOperationException>(() => Store.UpdateFulfillment(order.Id, "reopen", reason: "Thử mở lại"));
        Assert.Equal("Dừng phục vụ", Store.CompletedOrders.Single(o => o.Id == order.Id).FulfillmentStatus);
    }

    [Fact]
    public void Barista_reprints_only_the_chosen_cups_of_an_order()
    {
        var order = new Order { DailyOrderNumber = 42, Items = { new OrderItem { ProductName = "Latte", Quantity = 3, IsBeverage = true } } };
        int logsBefore = Store.StickerLogs.Count;
        var cups = TestHost.Stickers.StickersForOrder(order);
        Assert.Equal(new[] { 1, 2, 3 }, cups.Select(c => c.Index));
        Assert.Equal(logsBefore, Store.StickerLogs.Count); // listing the cups prints nothing

        TestHost.Stickers.ReprintSticker(cups[1], "Làm đổ ly / Pha lại", "barista");
        var log = Store.StickerLogs.Skip(logsBefore).Single();
        Assert.Equal((42, 2, 3), (log.DailyOrderNumber, log.StickerIndex, log.TotalStickers));
        Assert.StartsWith("Reprint", log.Reason);
    }

    #endregion

    #region Transfer confirmed by the cashier

    [Fact]
    public void Cashier_confirmation_completes_a_transfer_for_that_amount_only()
    {
        Auth.ConfirmTransferByStaff(AuthService.PaymentApprovalAction("staff-qr", 50000));
        Assert.Throws<InvalidOperationException>(() => Store.Checkout(Cart(2), "VietQR", 0, "staff-qr", qrApproved: true));
        var order = Store.Checkout(Cart(1), "VietQR", 0, "staff-qr", qrApproved: true);
        Assert.Equal("VietQR", order.PaymentMethod);
        Assert.Equal(50000, order.TotalAmount);
    }

    #endregion

    #region Mixed payment

    [Fact]
    public void Mixed_payment_keeps_cash_in_the_drawer_and_transfer_out_of_it()
    {
        decimal drawer = Store.ExpectedCash;
        Approve(AuthService.PaymentApprovalAction("mixed", 30000));
        var order = Store.Checkout(Cart(2), "Mixed", 80000, "mixed", qrApproved: true, serviceType: "Tại chỗ", transferAmount: 30000);
        Assert.Equal(100000, order.TotalAmount);
        Assert.Equal(30000, order.TransferAmount);
        Assert.Equal(70000, order.CashPortion);
        Assert.Equal(10000, order.ChangeReturned);
        Assert.Equal(drawer + 70000, Store.ExpectedCash);

        var report = ReportService.Build(Store.CompletedOrders, Today, Today);
        Assert.Equal(70000, report.Cash);
        Assert.Equal(30000, report.Transfer);
    }

    [Theory]
    [InlineData(0, 100000)]       // no transfer part: use plain cash
    [InlineData(100000, 0)]       // whole total by transfer: use VietQR
    [InlineData(-1000, 101000)]
    [InlineData(30000, 69999)]    // cash 1đ short of its part
    public void Mixed_payment_rejects_invalid_splits(decimal transfer, decimal cash)
    {
        Approve(AuthService.PaymentApprovalAction("bad-mixed", transfer));
        Assert.Throws<InvalidOperationException>(() => Store.Checkout(Cart(2), "Mixed", cash, "bad-mixed", qrApproved: true, serviceType: "Tại chỗ", transferAmount: transfer));
        Assert.Empty(Store.CompletedOrders);
    }

    [Fact]
    public void Mixed_payment_needs_the_transfer_confirmed_for_that_amount()
    {
        Approve(AuthService.PaymentApprovalAction("mixed-approval", 20000));
        Assert.Throws<InvalidOperationException>(() => Store.Checkout(Cart(2), "Mixed", 70000, "mixed-approval", qrApproved: true, serviceType: "Tại chỗ", transferAmount: 30000));
        Assert.Throws<InvalidOperationException>(() => Store.Checkout(Cart(2), "Cash", 100000, "cash-with-transfer", serviceType: "Tại chỗ", transferAmount: 30000));
    }

    [Fact]
    public void Mixed_refunds_give_cash_back_first_and_need_a_reference_for_the_rest()
    {
        Approve(AuthService.PaymentApprovalAction("mixed-refund", 30000));
        var order = Store.Checkout(Cart(2), "Mixed", 70000, "mixed-refund", qrApproved: true, serviceType: "Tại chỗ", transferAmount: 30000);
        decimal drawer = Store.ExpectedCash;

        Approve(DataStoreService.RefundAction("r1", order.Id, 50000, "Món lỗi", ""));
        var first = Store.RefundOrder("r1", order.Id, 50000, "Món lỗi", "");
        Assert.Equal(50000, first.DrawerAmount);
        Assert.Equal(drawer - 50000, Store.ExpectedCash);

        // 20.000 cash is left, so 30.000 needs 10.000 by transfer and therefore a reference.
        Approve(DataStoreService.RefundAction("r2", order.Id, 30000, "Món lỗi", ""));
        Assert.Throws<InvalidOperationException>(() => Store.RefundOrder("r2", order.Id, 30000, "Món lỗi", ""));
        Approve(DataStoreService.RefundAction("r3", order.Id, 30000, "Món lỗi", "FT123"));
        var second = Store.RefundOrder("r3", order.Id, 30000, "Món lỗi", "FT123");
        Assert.Equal(20000, second.DrawerAmount);
        Assert.Equal(drawer - 70000, Store.ExpectedCash);
    }

    [Fact]
    public void Report_splits_a_mixed_refund_into_cash_and_transfer()
    {
        Approve(AuthService.PaymentApprovalAction("mixed-report", 30000));
        var order = Store.Checkout(Cart(1), "Mixed", 20000, "mixed-report", qrApproved: true, serviceType: "Tại chỗ", transferAmount: 30000);
        Approve(DataStoreService.RefundAction("mr", order.Id, 50000, "Món lỗi", "FT1"));
        Store.RefundOrder("mr", order.Id, 50000, "Món lỗi", "FT1");

        var report = ReportService.Build(Store.CompletedOrders, Today, Today, refunds: Store.Refunds);
        Assert.Equal(20000, report.CashRefunded);
        Assert.Equal(30000, report.TransferRefunded);
    }

    [Fact]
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
        Assert.Empty(Store.Refunds);
        Assert.Equal(0, Store.CompletedOrders.Single(o => o.Id == order.Id).RefundedAmount);

        Sql("DROP TRIGGER block_cancel");
        Cancel();
        Assert.True(Store.CompletedOrders.Single(o => o.Id == order.Id).IsCancelled);
        Assert.Single(Store.Refunds);
    }

    #endregion

    #region Split bill

    [Fact]
    public void Split_bill_moves_chosen_lines_to_a_new_held_order()
    {
        var vm = new MainViewModel(Store, Store, Store, Store, Store, Store, Auth, TestHost.Holds, TestHost.Stickers);
        var a = Item(1); var b = Item(2); var c = Item(3);
        vm.AddItem(a); vm.AddItem(b); vm.AddItem(c);
        int held = TestHost.Holds.HeldOrders.Count;

        Assert.NotNull(vm.SplitBill(Array.Empty<OrderItem>()));
        Assert.NotNull(vm.SplitBill(new[] { a, b, c }));
        Assert.Equal(3, vm.CartItems.Count);

        Assert.Null(vm.SplitBill(new[] { b, c }));
        Assert.Equal(new[] { a }, vm.CartItems);
        Assert.Equal(50000, vm.Subtotal);
        Assert.Equal(held + 1, TestHost.Holds.HeldOrders.Count);
        var split = TestHost.Holds.HeldOrders[0];
        Assert.Equal(5, split.Items.Sum(i => i.Quantity));
        Assert.Equal(250000, split.TotalAmount);
        Assert.StartsWith("Tách từ đơn", split.Note);
    }

    [Fact]
    public void Quick_add_uses_defaults_and_stacks_on_the_same_default_line()
    {
        var vm = new MainViewModel(Store, Store, Store, Store, Store, Store, Auth, TestHost.Holds, TestHost.Stickers);
        var first = vm.QuickAdd(_product);
        Assert.Same(first, vm.QuickAdd(_product));
        Assert.Single(vm.CartItems);
        Assert.Equal(2, first.Quantity);
        Assert.Equal(_product.DefaultSize, first.Size);

        // A customised line (note, toppings, other options) is never merged into.
        first.Note = "Đá để riêng";
        var second = vm.QuickAdd(_product);
        Assert.NotSame(first, second);
        Assert.Equal(2, vm.CartItems.Count);
        Assert.Equal(100000 + 50000, vm.Subtotal);
    }

    [Fact]
    public void Quick_add_refuses_products_that_cannot_be_sold()
    {
        var vm = new MainViewModel(Store, Store, Store, Store, Store, Store, Auth, TestHost.Holds, TestHost.Stickers);
        _product.IsActive = false;
        Store.SaveProduct(_product);
        Assert.Throws<InvalidOperationException>(() => vm.QuickAdd(_product));
        Assert.Empty(vm.CartItems);
    }

    [Theory]
    [InlineData("", "", "")]
    [InlineData("Đá để riêng", "Đá để riêng", "")]
    [InlineData("Không ống hút, ghi tên An", "Không ống hút", "ghi tên An")]
    [InlineData("Túi riêng, Đá để riêng", "Đá để riêng|Túi riêng", "")]
    public void Quick_notes_round_trip_through_the_saved_note(string note, string chips, string freeText)
    {
        var (picked, rest) = TheCafePOS_WPF.Views.Dialogs.OptionCustomModal.SplitNote(note);
        Assert.Equal(chips.Split('|', StringSplitOptions.RemoveEmptyEntries).OrderBy(c => c), picked.OrderBy(c => c));
        Assert.Equal(freeText, rest);
        // Saving again lists chips in their on-screen order, then the free text.
        string saved = TheCafePOS_WPF.Views.Dialogs.OptionCustomModal.JoinNote(picked, rest);
        Assert.Equal(TheCafePOS_WPF.Views.Dialogs.OptionCustomModal.SplitNote(saved), (picked, rest), new NoteComparer());
    }

    private sealed class NoteComparer : IEqualityComparer<(HashSet<string> Picked, string FreeText)>
    {
        public bool Equals((HashSet<string> Picked, string FreeText) a, (HashSet<string> Picked, string FreeText) b) => a.Picked.SetEquals(b.Picked) && a.FreeText == b.FreeText;
        public int GetHashCode((HashSet<string> Picked, string FreeText) obj) => obj.FreeText.GetHashCode();
    }

    #endregion

    #region Receipt

    [Fact]
    public void Receipt_fits_80mm_paper_and_lists_every_adjustment()
    {
        SetVat(8, included: true);
        var member = Store.RegisterCustomer("0901234567", "Khách Hóa Đơn Có Tên Rất Dài Để Kiểm Tra Cắt Dòng");
        member.Stamps = 10;
        Approve(AuthService.PaymentApprovalAction("receipt", 20000));
        var order = Store.Checkout(new[] { Item(1), Item(2) }, "Mixed", 200000, "receipt", qrApproved: true, serviceType: "Tại chỗ", customerPhone: member.Phone, useReward: true, transferAmount: 20000);
        var lines = ReceiptService.Lines(order, Store.Settings, Store.FindCustomer(member.Phone));
        string text = string.Join("\n", lines);

        Assert.All(lines, l => Assert.True(l.Length <= ReceiptService.Width, $"Line too wide ({l.Length}): {l}"));
        Assert.Contains("FEATURE CAFE", text);
        Assert.Contains($"#{order.DailyOrderNumber:D2}", text);
        Assert.Contains("Ưu đãi đủ 10 ly", text);
        Assert.Contains("3/10 ly", text);
        Assert.Contains("Đã gồm VAT 8%", text);
        Assert.Contains($"{order.TotalAmount:N0}đ", text);
        Assert.Contains("Chuyển khoản", text);
        Assert.Contains("*******567", text);
        Assert.DoesNotContain("0901234567", text);
        Assert.Contains("Hẹn gặp lại", text);
        Assert.Contains("(IN LẠI)", ReceiptService.Text(order, Store.Settings, reprint: true));
    }

    #endregion

    #region Bar queue: first paid, first made

    private Order Paid(string id) => Store.Checkout(Cart(1), "Cash", 50000, id, serviceType: "Tại chỗ");

    [Fact]
    public void Bar_queue_lists_orders_first_paid_first_and_points_at_the_oldest_to_make()
    {
        var a = Paid("q-a"); var b = Paid("q-b"); var c = Paid("q-c");
        var today = DataStoreService.CafeNow;
        Assert.Equal(new[] { a.Id, b.Id, c.Id }, Store.BarQueue(today).Select(o => o.Id));
        Assert.Equal(a.Id, Store.NextToMake(today)!.Id);

        Store.UpdateFulfillment(a.Id, "all-ready");
        Assert.Equal(b.Id, Store.NextToMake(today)!.Id);              // a is made, b is next
        Assert.Contains(Store.BarQueue(today), o => o.Id == a.Id);     // still waiting to be handed over

        Store.UpdateFulfillment(a.Id, "all-delivered");
        Assert.DoesNotContain(Store.BarQueue(today), o => o.Id == a.Id);
    }

    [Fact]
    public void Making_an_order_out_of_turn_is_allowed_but_names_the_older_one()
    {
        var a = Paid("t-a"); var b = Paid("t-b"); var c = Paid("t-c");
        Assert.Equal(a.Id, Store.OlderStillMaking(c.Id)!.Id);
        Assert.Null(Store.OlderStillMaking(a.Id));                     // the oldest has nobody ahead

        Store.UpdateFulfillment(c.Id, "all-ready");                    // out of turn: not blocked
        Assert.Equal("Chờ giao", Store.CompletedOrders.Single(o => o.Id == c.Id).FulfillmentStatus);

        Store.UpdateFulfillment(a.Id, "all-ready");
        Assert.Equal(b.Id, Store.OlderStillMaking(c.Id)!.Id);
        Store.UpdateFulfillment(b.Id, "all-ready");
        Assert.Null(Store.OlderStillMaking(c.Id));
        Assert.Null(Store.NextToMake(DataStoreService.CafeNow));       // everything made
    }

    [Fact]
    public void Cancelled_orders_leave_the_bar_queue()
    {
        var a = Paid("x-a"); var b = Paid("x-b");
        Approve(DataStoreService.RefundAction("x-cancel", a.Id, a.TotalAmount, DataStoreService.CancelReason("Khách đổi ý"), ""));
        Store.CancelOrder("x-cancel", a.Id, "Khách đổi ý", "");
        Assert.Equal(new[] { b.Id }, Store.BarQueue(DataStoreService.CafeNow).Select(o => o.Id));
        Assert.Equal(b.Id, Store.NextToMake(DataStoreService.CafeNow)!.Id);
    }

    #endregion

    #region Menu order and best sellers

    private MainViewModel Vm()
    {
        var vm = new MainViewModel(Store, Store, Store, Store, Store, Store, Auth, TestHost.Holds, TestHost.Stickers);
        vm.ReloadMenu();
        return vm;
    }

    [Fact]
    public void Items_in_a_category_are_listed_a_to_z_and_editing_keeps_the_place()
    {
        var cat = new Category { Name = "Thứ tự test" };
        Store.SaveCategory(cat);
        foreach (var n in new[] { "Trà Đào", "Bạc Xỉu", "Americano" }) Store.SaveProduct(new Product { Name = n, CategoryId = cat.Id, BasePrice = 30000 });
        var vm = Vm();
        vm.SelectCategory(cat.Id);
        Assert.Equal(new[] { "Americano", "Bạc Xỉu", "Trà Đào" }, vm.MenuItems.Select(t => t.Product.Name));

        int before = Store.Products.FindIndex(p => p.Name == "Bạc Xỉu");
        var edited = Store.Products[before]; edited.BasePrice = 35000;
        Store.SaveProduct(edited);
        Assert.Equal(before, Store.Products.FindIndex(p => p.Name == "Bạc Xỉu"));   // not moved to the end
    }

    private Product AddDrink(string name)
    {
        var p = new Product { Name = name, CategoryId = _product.CategoryId, BasePrice = 30000 };
        Store.SaveProduct(p);
        return p;
    }

    private void Sell(Product p, int cups, string id) =>
        Store.Checkout(new[] { OrderConfigurationService.Create(p, "M", 100, 100, cups, Array.Empty<(string, int)>(), "", Store.Products) }, "Cash", 1000000, id, serviceType: "Tại chỗ");

    [Fact]
    public void Best_sellers_lead_the_all_list_with_a_mark()
    {
        var zebra = AddDrink("Zebra Latte");                     // last by name
        Sell(zebra, 3, "best-1");
        var vm = Vm();
        Assert.Equal(zebra.Id, vm.MenuItems[0].Product.Id);       // first despite its name
        Assert.True(vm.MenuItems[0].IsBestSeller);
        Assert.DoesNotContain(vm.CategoryList, c => c.Name == "Bán chạy");   // no separate section any more
        Assert.All(vm.MenuItems.Skip(1).Where(t => t.Product.Id != _product.Id), t => Assert.False(t.IsBestSeller));
    }

    [Fact]
    public void Plain_order_setting_turns_best_sellers_first_off()
    {
        var zebra = AddDrink("Zebra Latte");
        Sell(zebra, 3, "plain-1");
        var settings = Store.Settings; settings.BestSellersFirst = false; Store.SaveSettings(settings);
        var vm = Vm();
        Assert.NotEqual(zebra.Id, vm.MenuItems[0].Product.Id);
        Assert.DoesNotContain(vm.MenuItems, t => t.IsBestSeller);
    }

    [Fact]
    public void Cancelled_orders_do_not_count_as_best_sellers()
    {
        var zebra = AddDrink("Zebra Latte");
        var order = Store.Checkout(new[] { OrderConfigurationService.Create(zebra, "M", 100, 100, 3, Array.Empty<(string, int)>(), "", Store.Products) }, "Cash", 1000000, "best-cancel", serviceType: "Tại chỗ");
        Approve(DataStoreService.RefundAction("best-cancel-r", order.Id, order.TotalAmount, DataStoreService.CancelReason("Khách đổi ý"), ""));
        Store.CancelOrder("best-cancel-r", order.Id, "Khách đổi ý", "");
        Assert.DoesNotContain(Vm().MenuItems, t => t.IsBestSeller);
    }

    #endregion

    #region Shift status in the header

    [Theory]
    [InlineData(6, 0, "Ca sáng")]
    [InlineData(10, 59, "Ca sáng")]
    [InlineData(11, 0, "Ca chiều")]
    [InlineData(16, 59, "Ca chiều")]
    [InlineData(17, 0, "Ca tối")]
    [InlineData(23, 30, "Ca tối")]
    public void Shift_is_named_by_its_start_time(int hour, int minute, string expected) =>
        Assert.Equal(expected, MainViewModel.ShiftName(new DateTime(2026, 12, 2, hour, minute, 0)));

    [Fact]
    public void Header_shows_the_shift_since_when_and_for_how_long()
    {
        var vm = Vm();
        var start = Store.CurrentShift.StartTime;
        var (title, detail) = vm.ShiftHeader(start.AddHours(3).AddMinutes(12));
        Assert.Equal(MainViewModel.ShiftName(start), title);
        Assert.Equal($"{start:HH:mm} → nay · 3 giờ 12 phút", detail);
        Assert.Equal($"{start:HH:mm} → nay · 5 phút", vm.ShiftHeader(start.AddMinutes(5)).Detail);

        Store.CloseShift(Store.ExpectedCash);
        Assert.Equal("Chưa mở ca", vm.ShiftHeader(DateTime.Now).Title);
    }

    #endregion

    #region Featured menu sections

    [Fact]
    public void Item_can_also_show_in_a_featured_section_like_new_items()
    {
        var featured = new Category { Name = "Món Mới Phải Thử test" };
        Store.SaveCategory(featured);
        // Duplicates, the main category and unknown ids are dropped when saving.
        _product.FeaturedCategoryIds = new() { featured.Id, _product.CategoryId, "missing", featured.Id };
        Store.SaveProduct(_product);
        Assert.Equal(new[] { featured.Id }, Store.Products.Single(p => p.Id == _product.Id).FeaturedCategoryIds);

        var vm = new MainViewModel(Store, Store, Store, Store, Store, Store, Auth, TestHost.Holds, TestHost.Stickers);
        vm.ReloadMenu();
        vm.SelectCategory(featured.Id);
        Assert.Contains(vm.MenuItems, t => t.Product.Id == _product.Id);

        _product.FeaturedCategoryIds = new();
        Store.SaveProduct(_product);
        vm.ReloadMenu();
        vm.SelectCategory(featured.Id);
        Assert.DoesNotContain(vm.MenuItems, t => t.Product.Id == _product.Id);
    }

    #endregion

    #region Packaging low stock and waste

    private PackagingItem Cup => Store.PackagingInventory.Single(p => p.Id == "pack-1");

    [Theory]
    [InlineData(1, false)]   // one above the threshold
    [InlineData(0, true)]    // at the threshold counts as low
    public void Packaging_is_low_at_or_below_its_threshold(int aboveThreshold, bool low)
    {
        Store.UpdateStock("pack-1", "Kiểm kê", Cup.WarningThreshold + aboveThreshold, "Đếm cuối ngày");
        Assert.Equal(low, Cup.IsLowStock);
    }

    [Fact]
    public void Packaging_waste_needs_a_positive_amount_within_stock()
    {
        int before = Cup.StockQuantity;
        Assert.Throws<InvalidOperationException>(() => Store.UpdateStock("pack-1", DataStoreService.WasteMovement, 0, "Rơi vỡ"));
        Assert.Throws<InvalidOperationException>(() => Store.UpdateStock("pack-1", DataStoreService.WasteMovement, before + 1, "Rơi vỡ"));
        Store.UpdateStock("pack-1", DataStoreService.WasteMovement, 5, "Rơi vỡ");
        Assert.Equal(before - 5, Cup.StockQuantity);
        Assert.Contains(Store.StockMovements, m => m.Type == DataStoreService.WasteMovement && m.Change == -5);
    }

    #endregion
}
