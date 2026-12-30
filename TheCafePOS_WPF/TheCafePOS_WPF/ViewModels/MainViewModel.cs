using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using TheCafePOS_WPF.Core;
using TheCafePOS_WPF.Models;
using TheCafePOS_WPF.Services;
using TheCafePOS_WPF.Services.Interfaces;

namespace TheCafePOS_WPF.ViewModels
{
    /// <summary>A notification for the cashier; the view decides how to show it (toast, snackbar).</summary>
    public record PosMessage(string Text, bool IsError = false, string? ActionLabel = null, Action? Action = null);

    /// <summary>
    /// State and business rules of the order being rung up at the POS: cart lines, pricing adjustments,
    /// sales channel and checkout. Contains no WPF controls so it can be exercised from regression tests.
    /// </summary>
    public class MainViewModel : ViewModelBase
    {
        public const string AllCategories = "ALL";
        public const string Deals = "DEALS";
        private const int BestSellerCount = 12;
        private List<string> _bestSellerIds = new();
        private Dictionary<string, string> _dealLabels = new();
        public const string DefaultServiceType = "Mang đi";
        public const string DineIn = "Tại chỗ";
        public const int MaxLineQuantity = 999;
        private static readonly decimal[] CashNotes = { 10000m, 20000m, 50000m, 100000m, 200000m, 500000m };

        private readonly ICatalogService _catalog;
        private readonly IOrderService _orders;
        private readonly IShiftService _shifts;
        private readonly ICustomerService _customers;
        private readonly IPromotionService _promotions;
        private readonly IStoreSettingsService _settings;
        private readonly IAuthService _auth;
        private readonly IHoldOrderService _holds;
        private readonly IStickerPrinterService _stickers;
        private IReadOnlyList<string> _channelOptions = Array.Empty<string>();
        private string _channel = StoreSettings.Counter;

        public MainViewModel(ICatalogService catalog, IOrderService orders, IShiftService shifts, ICustomerService customers,
            IPromotionService promotions, IStoreSettingsService settings, IAuthService auth, IHoldOrderService holds, IStickerPrinterService stickers)
        {
            _catalog = catalog;
            _orders = orders;
            _shifts = shifts;
            _customers = customers;
            _promotions = promotions;
            _settings = settings;
            _auth = auth;
            _holds = holds;
            _stickers = stickers;
            // Packaging used by this cart cannot be deleted from the management window meanwhile (FR-13.04).
            if (orders is DataStoreService store) store.OpenCart = () => CartItems;
            ReloadSettings();
            CartItems.CollectionChanged += (_, _) =>
            {
                if (CartItems.Count == 0) CartStartedAt = null;
                else CartStartedAt ??= CafeClock.Now;
                Changed();
            };
            IncreaseQuantityCommand = new RelayCommand(p => { if (p is OrderItem item) IncreaseQuantity(item); });
            DecreaseQuantityCommand = new RelayCommand(p => { if (p is OrderItem item) DecreaseQuantity(item); });
            RemoveItemCommand = new RelayCommand(p => { if (p is OrderItem item) RemoveItemWithUndo(item); });
            SetServiceTypeCommand = new RelayCommand(p => { if (p is string type) SetServiceType(type); });
        }

        /// <summary>Raised when the cashier should be told something, e.g. a removed line that can be undone.</summary>
        public event EventHandler<PosMessage>? MessageRaised;

        public ObservableCollection<OrderItem> CartItems { get; } = new();
        public ObservableCollection<PrintedStickerInfo> RecentStickers => _stickers.RecentPrintedStickers;

        public ICommand IncreaseQuantityCommand { get; }
        public ICommand DecreaseQuantityCommand { get; }
        public ICommand RemoveItemCommand { get; }
        public ICommand SetServiceTypeCommand { get; }

        public int CurrentDailyOrderNumber { get; private set; } = 1;
        public string CheckoutId { get; private set; } = Guid.NewGuid().ToString();
        public DateTime? CartStartedAt { get; private set; }
        public bool CheckoutInProgress { get; private set; }
        public string? CheckoutError { get; private set; }

        public string SelectedCategoryId { get; private set; } = AllCategories;
        public string ServiceType { get; private set; } = DefaultServiceType;
        public decimal Discount { get; private set; }
        public string DiscountReason { get; private set; } = "";
        public string CustomerPhone { get; private set; } = "";

        /// <summary>Bound two-way to the channel picker; see <see cref="SetChannel"/>.</summary>
        public string Channel
        {
            get => _channel;
            set => SetChannel(value);
        }

        #region Derived values

        public bool HasItems => CartItems.Count > 0;
        public bool IsCartEmpty => !HasItems;
        public bool IsAppOrder => Channel != StoreSettings.Counter;
        public bool IsCounterOrder => !IsAppOrder;
        public bool IsTakeAway => ServiceType == DefaultServiceType;
        public bool IsDineIn => ServiceType == DineIn;
        public bool CanEditCart => !CheckoutInProgress;
        public bool CanPay => HasItems && !CheckoutInProgress;
        public int TotalCups => CartItems.Sum(i => i.Quantity);
        public int HeldOrderCount => _holds.HeldOrders.Count;
        public string StoreName => _settings.Settings.DisplayName;
        public Customer? Member => _customers.FindCustomer(CustomerPhone);
        public Customer? FindCustomer(string phone) => _customers.FindCustomer(phone);

        public decimal Subtotal => CartItems.Sum(i => i.TotalPrice);
        public (decimal Amount, string Names) Promotions => IsAppOrder ? (0m, "") : _promotions.PromotionsFor(CartItems, DataStoreService.CafeNow);
        public decimal PromoAmount => Promotions.Amount;
        /// <summary>Applied by itself when the member has enough drinks stamped; never more than what is left to pay.</summary>
        public bool UseReward => IsCounterOrder && _customers.CanUseReward(Member);
        public decimal RewardAmount => UseReward ? _customers.RewardFor(Subtotal + ChannelSurcharge - Discount - PromoAmount) : 0;
        public decimal ChannelSurcharge => IsAppOrder && _settings.Settings.Channels.FirstOrDefault(c => c.Name == Channel) is { } ch
            ? Math.Ceiling(Subtotal * ch.MarkupPercent / 100m / 1000m) * 1000m : 0;
        /// <summary>Amount after every reduction, before VAT is added on top.</summary>
        public decimal NetTotal => Subtotal + ChannelSurcharge - Discount - PromoAmount - RewardAmount;
        public int VatPercent => _settings.Settings.VatPercent;
        public bool VatIncluded => _settings.Settings.PricesIncludeVat;
        public decimal VatAmount => DataStoreService.VatFor(NetTotal, VatPercent, VatIncluded);
        public decimal PayableTotal => VatIncluded ? NetTotal : NetTotal + VatAmount;

        /// <summary>Same instance until <see cref="ReloadSettings"/>, so a bound picker keeps its selection.</summary>
        public IReadOnlyList<string> ChannelOptions => _channelOptions;

        // Groups with nothing to sell (e.g. a deal section whose bundle items were retired) are left out.
        public IReadOnlyList<(string Id, string Name)> CategoryOptions =>
            new[] { (AllCategories, "Tất cả") }
                .Concat(DealLabels().Count > 0 ? new[] { (Deals, "Ưu đãi") } : Array.Empty<(string, string)>())
                .Concat(_catalog.Categories.Where(c => c.IsActive && _catalog.Products.Any(p => IsSellable(p) && (p.CategoryId == c.Id || p.FeaturedCategoryIds.Contains(c.Id))))
                    .OrderBy(c => c.DisplayOrder).Select(c => (c.Id, c.Name)))
                .ToList();

        public bool ShiftOpen => _shifts.CurrentShift.Status == "Open";

        /// <summary>Shift name by its start: before 11:00 morning, before 17:00 afternoon, otherwise evening.</summary>
        public static string ShiftName(DateTime start) => start.Hour < 11 ? "Ca sáng" : start.Hour < 17 ? "Ca chiều" : "Ca tối";

        /// <summary>Header line for the open shift, e.g. ("Ca sáng", "07:02 → nay · 3 giờ 12 phút"); "Chưa mở ca" when closed.
        /// Who works which shift is arranged outside the till; the shift owner is still recorded for the cash count.</summary>
        public (string Title, string Detail) ShiftHeader(DateTime now)
        {
            var shift = _shifts.CurrentShift;
            if (shift.Status != "Open") return ("Chưa mở ca", "Mở ca để bắt đầu bán");
            var span = now - shift.StartTime;
            if (span < TimeSpan.Zero) span = TimeSpan.Zero;
            string length = span.TotalHours >= 1 ? $"{(int)span.TotalHours} giờ {span.Minutes} phút" : $"{span.Minutes} phút";
            string from = shift.StartTime.Date == now.Date ? $"{shift.StartTime:HH:mm}" : $"{shift.StartTime:HH:mm dd/MM}";
            return (ShiftName(shift.StartTime), $"{from} → nay · {length}");
        }
        public bool ShowOpenShiftHint => !ShiftOpen;

        /// <summary>Payment error if any, otherwise a hint about the shift state; empty when checkout is possible.</summary>
        public string CheckoutNotice
        {
            get
            {
                var shift = _shifts.CurrentShift;
                string? shiftHint = shift.Status != "Open" ? "Chưa mở ca. Bạn có thể chọn món; hãy mở ca trước khi thanh toán."
                    : shift.CashierName != _auth.CurrentUser?.Username ? $"Ca đang thuộc về {shift.CashierName}. Đổi về đúng nhân viên để thanh toán." : null;
                return CheckoutError ?? shiftHint ?? "";
            }
        }
        public bool HasCheckoutNotice => CheckoutNotice.Length > 0;

        #endregion

        #region Display text

        public string CartTitle => CartStartedAt is null ? "Đơn mới" : $"Đơn #{CurrentDailyOrderNumber:D2}";
        public string CartTimeText
        {
            get
            {
                // The order "exists" only once the first item is added; until then show guidance instead of a time.
                if (CartStartedAt is not DateTime started) return ""; // the empty cart already says what to do
                int minutes = (int)(CafeClock.Now - started).TotalMinutes;
                return $"{started:HH:mm} · {(minutes < 1 ? "vừa xong" : $"{minutes} phút")}";
            }
        }
        public string HeldOrdersText => $"Đơn giữ: {HeldOrderCount} (F9)";
        public string ItemCountText => $"Tổng cộng ({TotalCups} món)";
        public string GrandTotalText => $"{PayableTotal:N0}đ";
        public string CashButtonText => IsAppOrder ? $"Ghi nhận đơn {Channel}" : "Tiền mặt";
        public string CustomerButtonText => Member is null ? "Thành viên" : "Đổi khách";
        public string DiscountButtonText => Discount > 0 ? "Sửa giảm giá" : "Giảm giá";

        public string CustomerLine => Member is { } m ? $"{m.Name}: đã tích {m.Stamps}/{_settings.Settings.StampsForReward} ly" : "";
        public bool ShowCustomerLine => Member is not null;
        public string SubtotalLine => $"Tạm tính {Subtotal:N0}đ";
        // Subtotal is only worth a line when something changes it.
        public bool ShowSubtotalLine => Subtotal != PayableTotal;
        public string ChannelLine => $"Giá kênh {Channel}: +{ChannelSurcharge:N0}đ (khách trả qua ứng dụng)";
        public string PromoLine
        {
            get
            {
                var (amount, names) = Promotions;
                return $"Khuyến mãi ({names}): −{amount:N0}đ";
            }
        }
        public bool ShowPromoLine => PromoAmount > 0;
        public string LoyaltyLine => $"Ưu đãi đủ {_settings.Settings.StampsForReward} ly −{RewardAmount:N0}đ";
        public bool ShowLoyaltyLine => RewardAmount > 0;
        public string DiscountLine => $"Giảm giá −{Discount:N0}đ ({DiscountReason})";
        public bool ShowDiscountLine => Discount > 0;
        public string VatLine => VatIncluded ? $"Đã gồm VAT {VatPercent}%: {VatAmount:N0}đ" : $"Thuế VAT {VatPercent}%: +{VatAmount:N0}đ";
        public bool ShowVatLine => VatPercent > 0 && HasItems;

        #endregion

        #region Notifications

        /// <summary>
        /// Re-evaluates the order after any change: drops adjustments that no longer fit, then refreshes every binding.
        /// </summary>
        private void Changed(bool clearCheckoutError = true)
        {
            if (clearCheckoutError) CheckoutError = null;
            if (DropInvalidAdjustments()) Raise(new PosMessage("Đã bỏ giảm giá vì vượt quá tạm tính.", true));
            OnPropertyChanged(string.Empty);
        }

        /// <summary>For state that changes outside this view model: shift, signed-in user, held orders, clock.</summary>
        public void Refresh() => OnPropertyChanged(string.Empty);

        private void Raise(PosMessage message) => MessageRaised?.Invoke(this, message);

        #endregion

        #region Menu

        public int AutoLockMinutes => _settings.Settings.AutoLockMinutes;
        public void ReloadSettings()
        {
            _channelOptions = new[] { StoreSettings.Counter }.Concat(_settings.Settings.Channels.Where(c => c.IsActive).Select(c => c.Name)).ToList();
            if (!_channelOptions.Contains(_channel)) _channel = StoreSettings.Counter;
            Changed();
        }

        public ObservableCollection<MenuTile> MenuItems { get; } = new();

        /// <summary>Rebuilt only by <see cref="ReloadMenu"/>; selection changes flip <see cref="CategoryOption.IsSelected"/> in place.</summary>
        public IReadOnlyList<CategoryOption> CategoryList { get; private set; } = Array.Empty<CategoryOption>();

        public string MenuCountText => $"{MenuItems.Count} món";
        public bool HasNoProducts => MenuItems.Count == 0;

        /// <summary>Bound to the search box; every keystroke refilters the menu.</summary>
        public string SearchText
        {
            get => _searchText;
            set { if (SetProperty(ref _searchText, value ?? "")) RefreshMenu(); }
        }
        private string _searchText = "";

        /// <summary>Reloads categories from the store (after catalog edits) and shows the whole menu.</summary>
        public void ReloadMenu()
        {
            BuildCategoryList();
            SelectCategory(AllCategories);
        }

        // The rail changes with sales too ("Bán chạy" appears after the first sale), so it is rebuilt after each order.
        private void BuildCategoryList()
        {
            // Featured sections: the seeded new-items, deals and seasonal-combo sections, plus any placed before the regular groups.
            var featured = _catalog.Categories.Where(c => c.DisplayOrder < 0).Select(c => c.Id)
                .Concat(new[] { DataStoreService.NewCategoryId, DataStoreService.DealCategoryId, DataStoreService.SeasonalComboCategoryId }).ToHashSet();
            string Highlight(string id) => id == Deals || featured.Contains(id) ? "featured" : "";
            var options = CategoryOptions;
            int firstRegular = options.Select((c, i) => (c.Id, i)).FirstOrDefault(x => x.Id != AllCategories && Highlight(x.Id) == "", (Id: "", i: -1)).i;
            bool anyHighlight = options.Any(c => Highlight(c.Id) != "");
            // Each regular group shows its most-sold item of the last 30 days, falling back to the first item with a photo.
            var sold = SoldSince(DataStoreService.CafeNow.AddDays(-30));
            string Photo(string id) => _catalog.Products
                .Where(p => p.CategoryId == id && p.IsActive && !string.IsNullOrWhiteSpace(p.ImageUrl))
                .OrderByDescending(p => sold.GetValueOrDefault(p.Id)).Select(p => p.ImageUrl).FirstOrDefault() ?? "";
            CategoryList = options.Select((c, i) => new CategoryOption(c.Id, c.Name, Highlight(c.Id), anyHighlight && i == firstRegular,
                c.Id == AllCategories || Highlight(c.Id) != "" ? "" : Photo(c.Id))).ToList();
            OnPropertyChanged(nameof(CategoryList));
        }

        public void SelectCategory(string categoryId)
        {
            SelectedCategoryId = categoryId;
            _bestSellerIds = BestSellerIds();
            if (categoryId == Deals) _dealLabels = DealLabels();
            foreach (var option in CategoryList) option.IsSelected = option.Id == categoryId;
            RefreshMenu();
        }

        public void ResetMenuFilter()
        {
            _searchText = "";
            OnPropertyChanged(nameof(SearchText));
            SelectCategory(AllCategories);
        }

        public void RefreshMenu()
        {
            MenuItems.Clear();
            foreach (var product in FilterProducts(SearchText))
                MenuItems.Add(new MenuTile(product, SelectedCategoryId == Deals ? _dealLabels.GetValueOrDefault(product.Id) : null, SelectedCategoryId == AllCategories && IsBestSeller(product.Id)));
            OnPropertyChanged(nameof(MenuCountText));
            OnPropertyChanged(nameof(HasNoProducts));
        }

        /// <summary>Sellable products of the selected category matching the keyword, grouped in chip order; sold-out items stay visible, last.</summary>
        public IReadOnlyList<Product> FilterProducts(string? keyword)
        {
            string search = keyword?.Trim().ToLower() ?? "";
            var categoryOrder = _catalog.Categories.GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First().DisplayOrder);
            return _catalog.Products.Where(p =>
            {
                bool matchCat = SelectedCategoryId == AllCategories
                    || SelectedCategoryId == Deals && _dealLabels.ContainsKey(p.Id) || p.CategoryId == SelectedCategoryId || p.FeaturedCategoryIds.Contains(SelectedCategoryId);
                bool matchSearch = search.Length == 0 || p.Name.ToLower().Contains(search);
                return IsSellable(p) && matchCat && matchSearch;
            }).OrderBy(p => p.IsSoldOut).ThenBy(p => SelectedCategoryId == AllCategories && _bestSellerIds.IndexOf(p.Id) is >= 0 and var rank ? rank : int.MaxValue)
                .ThenBy(p => categoryOrder.GetValueOrDefault(p.CategoryId)).ThenBy(p => p.Name, StringComparer.Create(System.Globalization.CultureInfo.GetCultureInfo("vi-VN"), true)).ToList();
        }

        private bool IsSellable(Product p) => (!p.IsTopping || p.SoldSeparately) && p.IsActive && _catalog.Categories.Any(c => c.Id == p.CategoryId && c.IsActive);

        /// <summary>
        /// Items taking part in a promotion running today (any hour), with the deal to show on their tile.
        /// Happy hour covers the whole order and "buy X get Y" without a list covers every drink, so neither lists items.
        /// </summary>
        private Dictionary<string, string> DealLabels()
        {
            var labels = new Dictionary<string, string>();
            foreach (var promo in _promotions.Promotions.Where(p => p.RunsOn(DataStoreService.CafeNow) && p.Type != "Giờ vàng"))
            {
                string label = promo.Type == "Combo" ? $"{promo.Name} · {promo.ComboPrice:N0}đ" : promo.Name;
                foreach (var product in _catalog.Products.Where(p => promo.Slots.Count > 0 ? promo.Slots.Any(s => s.Accepts(p)) : promo.ProductIds.Contains(p.Id)))
                    labels.TryAdd(product.Id, label);
            }
            return labels;
        }

        /// <summary>
        /// Best sellers that lead "Tất cả": the 7 days before today, so the order stays put all day and the cashier
        /// learns where things are; a shop with no earlier sales uses today's. Empty when the owner chose plain order.
        /// </summary>
        private List<string> BestSellerIds()
        {
            if (!_settings.Settings.BestSellersFirst) return new();
            var today = DataStoreService.CafeNow.Date;
            var sold = SoldBetween(today.AddDays(-7), today);
            if (sold.Count == 0) sold = SoldBetween(today, DateTime.MaxValue);
            return sold.OrderByDescending(s => s.Value).Select(s => s.Key).Take(BestSellerCount).ToList();
        }

        private Dictionary<string, int> SoldBetween(DateTime from, DateTime to) =>
            _orders.CompletedOrders.Where(o => o.PaymentStatus == "Completed" && !o.IsCancelled && o.RefundedAmount < o.TotalAmount && o.CreatedAt >= from && o.CreatedAt < to)
                .SelectMany(o => o.Items).GroupBy(i => i.ProductId).ToDictionary(g => g.Key, g => g.Sum(i => i.Quantity));

        public bool IsBestSeller(string productId) => _bestSellerIds.Contains(productId);

        /// <summary>Cups/portions sold per product in paid orders since the given time.</summary>
        private Dictionary<string, int> SoldSince(DateTime since) =>
            // Cancelled or fully refunded orders were not really sold.
            _orders.CompletedOrders.Where(o => o.PaymentStatus == "Completed" && !o.IsCancelled && o.RefundedAmount < o.TotalAmount && o.CreatedAt >= since)
                .SelectMany(o => o.Items).GroupBy(i => i.ProductId).ToDictionary(g => g.Key, g => g.Sum(i => i.Quantity));

        public Product? FindActiveProduct(string productId) => _catalog.Products.FirstOrDefault(p => p.Id == productId && p.IsActive);

        public void ToggleSoldOut(Product product)
        {
            try
            {
                _catalog.SetProductSoldOut(product.Id, !product.IsSoldOut);
                RefreshMenu();
            }
            catch (Exception ex) { Raise(new PosMessage(ex.Message, true)); }
        }

        #endregion

        #region Cart lines

        public void LoadNextOrderNumber()
        {
            CurrentDailyOrderNumber = _orders.GetNextDailyOrderNumber();
            Changed();
        }

        public void AddItem(OrderItem item) => CartItems.Add(item);

        /// <summary>
        /// One tap on the menu: adds one unit with the product's default options. Tapping the same product again
        /// adds to that default line instead of starting a new one, so "3 ly" is three taps.
        /// </summary>
        /// <exception cref="InvalidOperationException">The defaults do not form a valid item; open the options dialog instead.</exception>
        public OrderItem QuickAdd(Product product)
        {
            string size = product.Sizes.FirstOrDefault(s => s.Name == product.DefaultSize)?.Name ?? product.Sizes.FirstOrDefault()?.Name ?? "";
            var item = OrderConfigurationService.Create(product, size, product.DefaultSugar, product.DefaultIce, 1, Array.Empty<(string, int)>(), "", _catalog.Products);
            var same = CartItems.FirstOrDefault(i => i.ProductId == item.ProductId && i.Size == item.Size && i.UnitPrice == item.UnitPrice
                && i.SugarPercent == item.SugarPercent && i.IcePercent == item.IcePercent && i.SugarChoice == item.SugarChoice && i.IceChoice == item.IceChoice
                && i.SelectedToppings.Count == 0 && string.IsNullOrWhiteSpace(i.Note));
            if (same is not null && same.Quantity < MaxLineQuantity) { IncreaseQuantity(same); return same; }
            AddItem(item);
            return item;
        }

        /// <returns>false when the line is already at <see cref="MaxLineQuantity"/>; the cashier is told why.</returns>
        public bool IncreaseQuantity(OrderItem item)
        {
            if (item.Quantity >= MaxLineQuantity)
            {
                Raise(new PosMessage($"Tối đa {MaxLineQuantity} sản phẩm trên một dòng.", true));
                return false;
            }
            item.Quantity++;
            Changed();
            return true;
        }

        public bool DecreaseQuantity(OrderItem item)
        {
            if (item.Quantity <= 1) return false;
            item.Quantity--;
            Changed();
            return true;
        }

        /// <summary>Removes a line and returns an undo action, which is ignored once the cart moved on to another order.</summary>
        public Action? RemoveItem(OrderItem item)
        {
            int index = CartItems.IndexOf(item);
            if (index < 0) return null;
            string checkoutId = CheckoutId;
            CartItems.Remove(item);
            return () =>
            {
                if (CheckoutId != checkoutId || CheckoutInProgress) return;
                CartItems.Insert(Math.Min(index, CartItems.Count), item);
            };
        }

        /// <summary>Removes immediately and offers undo instead of asking for confirmation.</summary>
        public void RemoveItemWithUndo(OrderItem item)
        {
            if (RemoveItem(item) is { } undo)
                Raise(new PosMessage($"Đã xóa {item.Quantity}× {item.ProductName}", ActionLabel: "Hoàn tác", Action: undo));
        }

        public void ReplaceItem(OrderItem original, OrderItem edited)
        {
            int index = CartItems.IndexOf(original);
            if (index >= 0) CartItems[index] = edited;
        }

        /// <summary>Moves one unit of <paramref name="original"/> into its own line right below it.</summary>
        public void SplitItem(OrderItem original, OrderItem splitOff)
        {
            int index = CartItems.IndexOf(original);
            if (index < 0 || original.Quantity <= 1) return;
            // Insert before decrementing so the subtotal never dips and drops a discount that still fits.
            CartItems.Insert(index + 1, splitOff);
            original.Quantity--;
            Changed();
        }

        /// <summary>Empties the cart for another customer: member, channel, service type and discount belong to the order that left.</summary>
        public void ClearCart()
        {
            Discount = 0; DiscountReason = ""; ServiceType = DefaultServiceType; CustomerPhone = "";
            _channel = StoreSettings.Counter;
            CheckoutId = Guid.NewGuid().ToString();
            CartItems.Clear();
        }

        #endregion

        #region Adjustments

        public void SetServiceType(string serviceType)
        {
            ServiceType = serviceType;
            Changed();
        }

        /// <summary>App orders are priced by the platform: they drop in-store discounts, membership and dine-in.</summary>
        public void SetChannel(string? channel)
        {
            _channel = channel ?? StoreSettings.Counter;
            if (IsAppOrder)
            {
                ServiceType = DefaultServiceType;
                Discount = 0; DiscountReason = ""; CustomerPhone = "";
            }
            Changed();
        }

        public bool DiscountNeedsApproval(decimal amount) => _settings.DiscountNeedsApproval(Subtotal, amount);

        public string DiscountApprovalAction(decimal amount, string reason) => AuthService.DiscountApprovalAction(CheckoutId, amount, reason);

        public void ApplyDiscount(decimal amount, string reason)
        {
            Discount = amount; DiscountReason = reason;
            Changed();
        }

        public void SetCustomer(string phone)
        {
            CustomerPhone = phone;
            Changed();
        }

        /// <summary>
        /// Drops the manual discount once it no longer fits (empty cart or nothing left to pay before the reward).
        /// </summary>
        /// <returns>true when adjustments on a non-empty cart were dropped, so the cashier should be told.</returns>
        public bool DropInvalidAdjustments()
        {
            if (HasItems && Subtotal + ChannelSurcharge - Discount - PromoAmount > 0) return false;
            bool notify = HasItems && Discount > 0;
            Discount = 0; DiscountReason = "";
            return notify;
        }

        /// <summary>Next notes a customer is likely to hand over, e.g. 47k → 50k, 60k, 100k, 200k.</summary>
        public static IReadOnlyList<decimal> SuggestCashNotes(decimal total, int count = 4) =>
            CashNotes.Select(n => Math.Ceiling(total / n) * n).Where(v => v > total).Distinct().OrderBy(v => v).Take(count).ToList();

        #endregion

        #region Checkout

        /// <returns>false when checkout cannot start; <see cref="CheckoutError"/> explains validation failures.</returns>
        public bool BeginCheckout()
        {
            if (CheckoutInProgress || !HasItems) return false;
            try { _orders.ValidateCheckoutCart(CartItems, IsAppOrder ? DefaultServiceType : ServiceType); }
            catch (Exception ex) { SetCheckoutError(ex.Message); return false; }
            CheckoutInProgress = true;
            Changed();
            return true;
        }

        /// <summary>Unlocks the cart; a payment error from the attempt stays visible.</summary>
        public void EndCheckout()
        {
            CheckoutInProgress = false;
            Changed(clearCheckoutError: false);
        }

        public void SetCheckoutError(string? message)
        {
            CheckoutError = message;
            OnPropertyChanged(string.Empty);
        }

        /// <summary>Persists the order. Once this returns the sale is recorded and must not be charged again.</summary>
        public Order CompleteCheckout(string paymentMethod, decimal cashGiven, bool qrApproved = false, decimal transferAmount = 0) =>
            _orders.Checkout(CartItems, paymentMethod, cashGiven, CheckoutId, qrApproved, ServiceType, Discount, DiscountReason, CustomerPhone, UseReward, _channel, transferAmount);

        /// <summary>Resets the cart and all adjustments for the next customer.</summary>
        public void StartNewOrder()
        {
            ClearCart();
            LoadNextOrderNumber();
            // The sale may have changed best sellers; keep the cashier's section unless it disappeared.
            BuildCategoryList();
            SelectCategory(CategoryList.Any(c => c.Id == SelectedCategoryId) ? SelectedCategoryId : AllCategories);
        }

        /// <returns>null on success, otherwise why the sticker data could not be produced.</returns>
        public string? PrintStickers(Order order)
        {
            try
            {
                _stickers.GenerateStickersForOrder(order);
                _orders.Save();
                return null;
            }
            catch (Exception ex) { return ex.Message; }
        }

        #endregion

        #region Held orders

        public void HoldCurrentOrder(string note = "")
        {
            if (!HasItems) return;
            _holds.HoldOrder(CartItems, Subtotal, note, ServiceType, _channel, CustomerPhone);
            ClearCart();
        }

        /// <summary>
        /// Splits the bill: the chosen lines move to a new held order so this customer pays only for the rest.
        /// </summary>
        /// <returns>null on success, otherwise why the split is not possible.</returns>
        public string? SplitBill(IReadOnlyCollection<OrderItem> linesToMove)
        {
            if (CheckoutInProgress) return "Đang thanh toán, không thể tách hóa đơn.";
            var moving = linesToMove.Where(CartItems.Contains).Distinct().ToList();
            if (moving.Count == 0) return "Chọn ít nhất một món để tách sang hóa đơn mới.";
            if (moving.Count == CartItems.Count) return "Phải giữ lại ít nhất một món trên hóa đơn hiện tại.";
            _holds.HoldOrder(new ObservableCollection<OrderItem>(moving), moving.Sum(i => i.TotalPrice), $"Tách từ đơn #{CurrentDailyOrderNumber:D2}", ServiceType, _channel);
            foreach (var item in moving) CartItems.Remove(item);
            return null;
        }

        public void RecallHeldOrder(HeldOrderInfo held)
        {
            ClearCart();
            // The owner may have removed the channel or the member while the order was on hold.
            if (_settings.Settings.Channels.Any(c => c.Name == held.Channel)) _channel = held.Channel;
            if (!IsAppOrder)
            {
                ServiceType = held.ServiceType;
                CustomerPhone = _customers.FindCustomer(held.CustomerPhone) is null ? "" : held.CustomerPhone;
            }
            // The subtotal is worked out again at today's prices (FR-05.03), the same prices checkout charges.
            foreach (var item in held.Items) { OrderConfigurationService.Reprice(item, _catalog.Products); CartItems.Add(item); }
            Changed();
        }

        #endregion
    }
}
