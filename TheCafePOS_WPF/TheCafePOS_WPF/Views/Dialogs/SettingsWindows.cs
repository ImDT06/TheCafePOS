using System.Collections.ObjectModel;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using TheCafePOS_WPF.Core;
using TheCafePOS_WPF.Models;
using TheCafePOS_WPF.Services;
using TheCafePOS_WPF.Services.Interfaces;

namespace TheCafePOS_WPF.Views.Dialogs;

// Shop information, cashier discount limit and delivery-app channels.
public sealed class StoreSettingsWindow : Window
{
    private readonly IStoreSettingsService _settings;
    private readonly IAuthService _auth;
    public StoreSettingsWindow(IStoreSettingsService settings, IAuthService auth)
    {
        _settings = settings;
        _auth = auth;
        _auth.RequireManager();
        var s = JsonSerializer.Deserialize<StoreSettings>(JsonSerializer.Serialize(_settings.Settings))!;
        Title = "Cài đặt cửa hàng"; Width = 760; Height = 720; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        if (Application.Current.TryFindResource("PosWindow") is Style style) Style = style;
        TextBox Field(string value) => new() { Text = value, Padding = new Thickness(6), Margin = new Thickness(0, 4, 0, 8) };
        var name = Field(s.ShopName); var address = Field(s.Address); var phone = Field(s.Phone); var hours = Field(s.OpeningHours);
        var limit = Field(s.CashierDiscountLimitPercent.ToString()); TouchInput.SetNumeric(limit, true);
        var vat = Field(s.VatPercent.ToString()); TouchInput.SetNumeric(vat, true);
        var vatIncluded = new CheckBox { Content = "Giá trên thực đơn đã gồm VAT (hóa đơn chỉ hiển thị phần thuế)", IsChecked = s.PricesIncludeVat, Margin = new Thickness(0, 0, 0, 8) };
        var footer = Field(s.ReceiptFooter);
        var bestFirst = new CheckBox { Content = "Món bán chạy lên đầu danh sách \"Tất cả\" (bỏ chọn: theo danh mục, A→Z)", IsChecked = s.BestSellersFirst, Margin = new Thickness(0, 4, 0, 8) };
        var autoLock = Field(s.AutoLockMinutes.ToString()); TouchInput.SetNumeric(autoLock, true);
        var stamps = Field(s.StampsForReward.ToString()); TouchInput.SetNumeric(stamps, true);
        var reward = Field(s.StampRewardAmount.ToString("0")); TouchInput.SetNumeric(reward, true);
        var channels = new ObservableCollection<SalesChannel>(s.Channels);
        var grid = new DataGrid { ItemsSource = channels, AutoGenerateColumns = false, CanUserAddRows = false, Height = 180 };
        EmptyState.SetText(grid, "Chưa có kênh — bấm + Thêm kênh");
        grid.Columns.Add(new DataGridTextColumn { Header = "Tên kênh", Binding = new Binding("Name"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        grid.Columns.Add(new DataGridTextColumn { Header = "Phụ thu giá (%)", Binding = new Binding("MarkupPercent"), Width = 130 });
        grid.Columns.Add(new DataGridCheckBoxColumn { Header = "Đang dùng", Binding = new Binding("IsActive"), Width = 90, ElementStyle = (Style)Application.Current.FindResource("MaterialDesignDataGridCheckBoxColumnStyle"), EditingElementStyle = (Style)Application.Current.FindResource("MaterialDesignDataGridCheckBoxColumnEditingStyle") });
        var add = PosUi.Button("+ Thêm kênh", (_, _) => channels.Add(new SalesChannel { Name = "Kênh mới", MarkupPercent = 20 }), minHeight: 40);
        var remove = PosUi.Button("Xóa kênh đang chọn", (_, _) => { if (grid.SelectedItem is SalesChannel c) channels.Remove(c); }, "DangerButton", 40);
        var save = PosUi.Button("Lưu cài đặt", (_, _) =>
        {
            grid.CommitEdit(DataGridEditingUnit.Row, true);
            try
            {
                if (!int.TryParse(limit.Text, out var l) || l is < 0 or > 100) throw FieldError.Mark(limit, "Nhập từ 0 đến 100.");
                if (!int.TryParse(vat.Text, out var v) || v is < 0 or > 10) throw FieldError.Mark(vat, "Nhập VAT từ 0 đến 10%.");
                if (!int.TryParse(autoLock.Text, out var lockMinutes) || lockMinutes is < 0 or > 120) throw FieldError.Mark(autoLock, "Nhập từ 0 đến 120 phút.");
                if (!int.TryParse(stamps.Text, out var stampCount) || stampCount is < 1 or > 50) throw FieldError.Mark(stamps, "Nhập từ 1 đến 50 ly.");
                if (!decimal.TryParse(reward.Text, out var rewardAmount) || rewardAmount < 1000 || rewardAmount > 1_000_000 || rewardAmount != decimal.Truncate(rewardAmount)) throw FieldError.Mark(reward, "Nhập số nguyên từ 1.000 đến 1.000.000đ.");
                _settings.SaveSettings(new StoreSettings { ShopName = name.Text.Trim(), Address = address.Text.Trim(), Phone = phone.Text.Trim(), OpeningHours = hours.Text.Trim(), CashierDiscountLimitPercent = l, VatPercent = v, PricesIncludeVat = vatIncluded.IsChecked == true, ReceiptFooter = footer.Text.Trim(), AutoLockMinutes = lockMinutes, BestSellersFirst = bestFirst.IsChecked == true, StampsForReward = stampCount, StampRewardAmount = rewardAmount, Channels = channels.Select(c => new SalesChannel { Name = c.Name.Trim(), MarkupPercent = c.MarkupPercent, IsActive = c.IsActive }).ToList() });
                if (Embedded.IsEmbedded(this)) Toast.Show(Embedded.HostOf(this), "Đã lưu cài đặt cửa hàng.");
                else DialogResult = true;
            }
            catch (InvalidOperationException ex) { Toast.Show(Embedded.HostOf(this), ex.Message, true); }
        }, "PrimaryButton", 48);
        save.IsDefault = true;
        // Short groups that fold away, so the page is not one long scroll; the shop details start open.
        Expander Group(string title, string hint, bool open, params UIElement[] fields)
        {
            var body = new StackPanel { Margin = new Thickness(0, 4, 0, 8) };
            if (hint.Length > 0) body.Children.Add(PosUi.Text(hint, 13, color: PosUi.Muted));
            foreach (var f in fields) body.Children.Add(f);
            return new Expander { Header = PosUi.Text(title, 16, true), IsExpanded = open, Content = body, Margin = new Thickness(0, 0, 0, 8) };
        }
        UIElement Pair(string l, UIElement left, string r, UIElement right) => new UniformGrid { Columns = 2, Children = { new StackPanel { Margin = new Thickness(0, 0, 6, 0), Children = { PosUi.Text(l), left } }, new StackPanel { Margin = new Thickness(6, 0, 0, 0), Children = { PosUi.Text(r), right } } } };
        var form = new StackPanel
        {
            Children =
            {
                Group("Thông tin cửa hàng", "", true,
                    PosUi.Text("Tên quán"), name, PosUi.Text("Địa chỉ"), address, Pair("Số điện thoại", phone, "Giờ mở cửa", hours), PosUi.Text("Lời chào cuối hóa đơn"), footer, bestFirst),
                Group("Tích ly & giảm giá", "", false,
                    Pair("Số ly cần tích", stamps, "Số tiền giảm (đ)", reward), PosUi.Text("Hạn mức giảm giá tay của nhân viên (%)"), limit),
                Group("Thuế VAT", "", false,
                    PosUi.Text("Thuế VAT (%)"), vat, vatIncluded),
                Group("Khóa máy", "", false,
                    PosUi.Text("Tự khóa sau (phút)"), autoLock),
                Group("Kênh bán (app giao hàng)", "", false,
                    grid, new UniformGrid { Columns = 2, Margin = new Thickness(-4, 6, -4, 0), Children = { add, remove } })
            }
        };
        var root = new DockPanel { Margin = new Thickness(18) };
        DockPanel.SetDock(save, Dock.Bottom);
        root.Children.Add(save);
        root.Children.Add(new ScrollViewer { Content = form, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Content = root;
    }
}

// List of promotions; each can be a time-window %, buy X get Y, or a fixed-price combo of slots
// ("1 pizza bất kỳ + 1 nước"), optionally limited to a date range.
public sealed class PromotionsWindow : Window
{
    private readonly ICatalogService _catalog;
    private readonly IPromotionService _promotions;
    private readonly IAuthService _auth;
    private readonly ListBox _list = new() { DisplayMemberPath = "Name", MinWidth = 240 };
    private readonly ComboBox _type = new() { ItemsSource = new[] { "Giờ vàng", "Mua X tặng Y", "Combo" }, Margin = new Thickness(0, 4, 0, 8), MinHeight = 36 };
    private readonly TextBox _name = Box(), _percent = Box(true), _buy = Box(true), _free = Box(true), _comboPrice = Box(true), _start = Box(), _end = Box();
    private readonly CheckBox _active = new() { Content = "Đang bật", Margin = new Thickness(0, 0, 0, 8) };
    private readonly ListBox _products = new() { SelectionMode = SelectionMode.Multiple, Height = 150, DisplayMemberPath = "Name" };
    private readonly WrapPanel _days = new();
    private readonly StackPanel _percentRow, _bxgyRow, _comboRow, _productRow;
    private readonly TextBlock _productHint = PosUi.Text("", 12, color: PosUi.Muted);
    private readonly DatePicker _validFrom = new() { Margin = new Thickness(0, 4, 0, 8) }, _validTo = new() { Margin = new Thickness(0, 4, 0, 8) };
    // Combo slots being edited: the list on the left, the selected slot's categories and items on the right.
    private readonly List<ComboSlot> _slots = new();
    private readonly ListBox _slotList = new() { Height = 120 };
    private readonly ListBox _slotCategories = new() { SelectionMode = SelectionMode.Multiple, Height = 150, DisplayMemberPath = "Name" };
    private readonly ListBox _slotProducts = new() { SelectionMode = SelectionMode.Multiple, Height = 150, DisplayMemberPath = "Name" };
    private bool _loadingSlot;
    private string? _id;

    private static TextBox Box(bool numeric = false) { var b = new TextBox { Padding = new Thickness(6), Margin = new Thickness(0, 4, 0, 8) }; if (numeric) TouchInput.SetNumeric(b, true); return b; }
    private static readonly (DayOfWeek Day, string Label)[] Days = { (DayOfWeek.Monday, "T2"), (DayOfWeek.Tuesday, "T3"), (DayOfWeek.Wednesday, "T4"), (DayOfWeek.Thursday, "T5"), (DayOfWeek.Friday, "T6"), (DayOfWeek.Saturday, "T7"), (DayOfWeek.Sunday, "CN") };

    public PromotionsWindow(ICatalogService catalog, IPromotionService promotions, IAuthService auth)
    {
        _catalog = catalog;
        _promotions = promotions;
        _auth = auth;
        _auth.RequireManager();
        Title = "Chương trình khuyến mãi"; Width = 980; Height = 760; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        if (Application.Current.TryFindResource("PosWindow") is Style style) Style = style;
        EmptyState.SetText(_list, "Chưa có chương trình");
        _products.ItemsSource = _catalog.Products.Where(p => !p.IsTopping || p.SoldSeparately).OrderBy(p => p.Name).ToList();
        foreach (var (day, label) in Days) _days.Children.Add(new CheckBox { Content = label, Tag = day, Margin = new Thickness(0, 0, 12, 6) });
        _percentRow = new StackPanel { Children = { PosUi.Text("Mức giảm (%)"), _percent } };
        _bxgyRow = new StackPanel { Children = { new UniformGrid { Columns = 2, Children = { new StackPanel { Margin = new Thickness(0, 0, 6, 0), Children = { PosUi.Text("Mua (X)"), _buy } }, new StackPanel { Margin = new Thickness(6, 0, 0, 0), Children = { PosUi.Text("Tặng (Y) — món rẻ nhất"), _free } } } } } };
        _slotCategories.ItemsSource = _catalog.Categories.Where(c => c.IsActive).OrderBy(c => c.DisplayOrder).ToList();
        _slotProducts.ItemsSource = _products.ItemsSource;
        _slotList.SelectionChanged += (_, _) => ShowSlot();
        _slotCategories.SelectionChanged += (_, _) => StoreSlot();
        _slotProducts.SelectionChanged += (_, _) => StoreSlot();
        var addSlot = PosUi.Button("+ Thêm suất", (_, _) => { _slots.Add(new ComboSlot()); RefreshSlots(_slots.Count - 1); }, minHeight: 36);
        var removeSlot = PosUi.Button("Xóa suất", (_, _) => { if (_slotList.SelectedIndex >= 0) { _slots.RemoveAt(_slotList.SelectedIndex); RefreshSlots(Math.Max(0, _slotList.SelectedIndex - 1)); } }, "DangerButton", 36);
        _comboRow = new StackPanel
        {
            Children =
            {
                PosUi.Text("Giá combo (đồng)"), _comboPrice,
                PosUi.Text("Các suất trong combo"),
                PosUi.Text("Mỗi suất lấy 1 món bất kỳ thuộc danh mục hoặc món đã chọn. Size lớn và topping vẫn tính thêm.", 12, color: PosUi.Muted),
                _slotList,
                new UniformGrid { Columns = 2, Margin = new Thickness(0, 6, 0, 8), Children = { addSlot, removeSlot } },
                new UniformGrid { Columns = 2, Children =
                {
                    new StackPanel { Margin = new Thickness(0, 0, 6, 0), Children = { PosUi.Text("Danh mục của suất"), _slotCategories } },
                    new StackPanel { Margin = new Thickness(6, 0, 0, 0), Children = { PosUi.Text("Hoặc món cụ thể"), _slotProducts } }
                } }
            }
        };
        _productRow = new StackPanel { Children = { PosUi.Text("Món áp dụng"), _productHint, _products } };
        _type.SelectionChanged += (_, _) => UpdateTypeRows();
        _list.SelectionChanged += (_, _) => { if (_list.SelectedItem is Promotion p) Load(p); };

        var save = PosUi.Button("Lưu chương trình", (_, _) => Save(), "PrimaryButton", 46);
        var del = PosUi.Button("Xóa chương trình", (_, _) => Delete(), "DangerButton", 40);
        var form = new StackPanel
        {
            Children =
            {
                PosUi.Text("Loại chương trình"), _type, _active, PosUi.Text("Tên hiển thị"), _name, _percentRow, _bxgyRow, _comboRow, _productRow,
                new UniformGrid { Columns = 2, Margin = new Thickness(0, 8, 0, 0), Children = { new StackPanel { Margin = new Thickness(0, 0, 6, 0), Children = { PosUi.Text("Từ ngày (trống = ngay)"), _validFrom } }, new StackPanel { Margin = new Thickness(6, 0, 0, 0), Children = { PosUi.Text("Đến hết ngày (trống = không hạn)"), _validTo } } } },
                new UniformGrid { Columns = 2, Margin = new Thickness(0, 8, 0, 0), Children = { new StackPanel { Margin = new Thickness(0, 0, 6, 0), Children = { PosUi.Text("Từ (giờ:phút)"), _start } }, new StackPanel { Margin = new Thickness(6, 0, 0, 0), Children = { PosUi.Text("Đến (giờ:phút)"), _end } } } },
                PosUi.Text("Ngày áp dụng (không chọn = mọi ngày)"), _days, save, new Border { Height = 10 }, del
            }
        };
        var newBtn = PosUi.Button("+ Chương trình mới", (_, _) => { _list.SelectedItem = null; Load(new Promotion { IsActive = true, Start = TimeSpan.Zero, End = new TimeSpan(23, 59, 0) }); _id = null; }, minHeight: 44);
        var left = new DockPanel { Margin = new Thickness(0, 0, 14, 0) };
        DockPanel.SetDock(newBtn, Dock.Bottom);
        left.Children.Add(newBtn); left.Children.Add(_list);
        var side = new Border { Padding = new Thickness(14), Background = System.Windows.Media.Brushes.White, CornerRadius = new CornerRadius(8), Child = new ScrollViewer { Content = form, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } };
        var head = new StackPanel { Margin = new Thickness(0, 0, 0, 10), Children = { PosUi.Text("Chương trình khuyến mãi", 24, true) } };
        var root = new DockPanel { Margin = new Thickness(18) };
        DockPanel.SetDock(head, Dock.Top); DockPanel.SetDock(left, Dock.Left);
        root.Children.Add(head); root.Children.Add(left); root.Children.Add(side);
        Content = root;
        Loaded += (_, _) => { Refresh(); Load(_promotions.Promotions.FirstOrDefault() ?? new Promotion { IsActive = true }); };
    }

    private void UpdateTypeRows()
    {
        string type = _type.SelectedItem as string ?? "Giờ vàng";
        _percentRow.Visibility = type == "Giờ vàng" ? Visibility.Visible : Visibility.Collapsed;
        _bxgyRow.Visibility = type == "Mua X tặng Y" ? Visibility.Visible : Visibility.Collapsed;
        _comboRow.Visibility = type == "Combo" ? Visibility.Visible : Visibility.Collapsed;
        _productRow.Visibility = type == "Mua X tặng Y" ? Visibility.Visible : Visibility.Collapsed;
        _productHint.Text = "Không chọn = mọi đồ uống.";
    }

    private void Refresh() { _list.ItemsSource = null; _list.ItemsSource = _promotions.Promotions.ToList(); _list.SelectedItem = _promotions.Promotions.FirstOrDefault(p => p.Id == _id); }

    private void Load(Promotion p)
    {
        _id = p.Id; _type.SelectedItem = p.Type; _active.IsChecked = p.IsActive; _name.Text = p.Name;
        _percent.Text = p.Percent.ToString(); _buy.Text = p.BuyQuantity.ToString(); _free.Text = p.FreeQuantity.ToString(); _comboPrice.Text = p.ComboPrice.ToString("0");
        _start.Text = p.Start.ToString(@"hh\:mm"); _end.Text = p.End.ToString(@"hh\:mm");
        foreach (CheckBox c in _days.Children) c.IsChecked = p.Days.Contains((DayOfWeek)c.Tag);
        _products.SelectedItems.Clear();
        foreach (var product in ((List<Product>)_products.ItemsSource).Where(x => p.ProductIds.Contains(x.Id))) _products.SelectedItems.Add(product);
        _validFrom.SelectedDate = p.ValidFrom; _validTo.SelectedDate = p.ValidTo;
        // Older combos listed one product per slot; they open as slots so they can be widened.
        _slots.Clear();
        _slots.AddRange(p.Slots.Count > 0
            ? p.Slots.Select(s => new ComboSlot { CategoryIds = s.CategoryIds.ToList(), ProductIds = s.ProductIds.ToList() })
            : p.Type == "Combo" ? p.ProductIds.Select(id => new ComboSlot { ProductIds = new() { id } }) : Enumerable.Empty<ComboSlot>());
        if (_slots.Count == 0) { _slots.Add(new ComboSlot()); _slots.Add(new ComboSlot()); }
        RefreshSlots(0);
        UpdateTypeRows();
    }

    private void Save()
    {
        try
        {
            string type = _type.SelectedItem as string ?? "Giờ vàng";
            if (string.IsNullOrWhiteSpace(_name.Text)) throw FieldError.Mark(_name, "Nhập tên chương trình.");
            int.TryParse(_percent.Text, out var percent); int.TryParse(_buy.Text, out var buy); int.TryParse(_free.Text, out var free); decimal.TryParse(_comboPrice.Text, out var combo);
            if (!TimeSpan.TryParse(_start.Text, out var start)) throw FieldError.Mark(_start, "Nhập giờ dạng 07:00.");
            if (!TimeSpan.TryParse(_end.Text, out var end)) throw FieldError.Mark(_end, "Nhập giờ dạng 22:00.");
            var promo = new Promotion
            {
                Id = _id ?? Guid.NewGuid().ToString(), Type = type, Name = _name.Text.Trim(), IsActive = _active.IsChecked == true, Percent = percent, BuyQuantity = buy, FreeQuantity = free, ComboPrice = combo, Start = start, End = end,
                Days = _days.Children.OfType<CheckBox>().Where(c => c.IsChecked == true).Select(c => (DayOfWeek)c.Tag).ToList(),
                ProductIds = type == "Mua X tặng Y" ? _products.SelectedItems.Cast<Product>().Select(x => x.Id).ToList() : new(),
                Slots = type == "Combo" ? _slots.Select(s => new ComboSlot { CategoryIds = s.CategoryIds.ToList(), ProductIds = s.ProductIds.ToList() }).ToList() : new(),
                ValidFrom = _validFrom.SelectedDate?.Date, ValidTo = _validTo.SelectedDate?.Date
            };
            _promotions.SavePromotion(promo);
            _id = promo.Id; Refresh(); Toast.Show(Embedded.HostOf(this), "Đã lưu chương trình.");
        }
        catch (InvalidOperationException ex) { Toast.Show(Embedded.HostOf(this), ex.Message, true); }
    }

    private string SlotLabel(ComboSlot slot, int index)
    {
        var names = _catalog.Categories.Where(c => slot.CategoryIds.Contains(c.Id)).Select(c => c.Name)
            .Concat(_catalog.Products.Where(p => slot.ProductIds.Contains(p.Id)).Select(p => p.Name)).ToList();
        return $"Suất {index + 1}: " + (names.Count == 0 ? "chưa chọn" : string.Join(", ", names));
    }

    private void RefreshSlots(int select)
    {
        _loadingSlot = true;
        _slotList.ItemsSource = _slots.Select(SlotLabel).ToList();
        _loadingSlot = false;
        _slotList.SelectedIndex = _slots.Count == 0 ? -1 : Math.Min(select, _slots.Count - 1);
        ShowSlot();
    }

    private void ShowSlot()
    {
        if (_loadingSlot) return;
        _loadingSlot = true;
        _slotCategories.SelectedItems.Clear(); _slotProducts.SelectedItems.Clear();
        if (_slotList.SelectedIndex >= 0 && _slotList.SelectedIndex < _slots.Count)
        {
            var slot = _slots[_slotList.SelectedIndex];
            foreach (var c in ((List<Category>)_slotCategories.ItemsSource).Where(c => slot.CategoryIds.Contains(c.Id))) _slotCategories.SelectedItems.Add(c);
            foreach (var p in ((List<Product>)_slotProducts.ItemsSource).Where(p => slot.ProductIds.Contains(p.Id))) _slotProducts.SelectedItems.Add(p);
        }
        _slotCategories.IsEnabled = _slotProducts.IsEnabled = _slotList.SelectedIndex >= 0;
        _loadingSlot = false;
    }

    private void StoreSlot()
    {
        if (_loadingSlot || _slotList.SelectedIndex < 0 || _slotList.SelectedIndex >= _slots.Count) return;
        int index = _slotList.SelectedIndex;
        _slots[index].CategoryIds = _slotCategories.SelectedItems.Cast<Category>().Select(c => c.Id).ToList();
        _slots[index].ProductIds = _slotProducts.SelectedItems.Cast<Product>().Select(p => p.Id).ToList();
        RefreshSlots(index);
    }

    private void Delete()
    {
        if (_id is null || _promotions.Promotions.All(p => p.Id != _id)) { Toast.Show(Embedded.HostOf(this), "Chọn chương trình trước.", true); return; }
        if (MessageBox.Show(Embedded.HostOf(this), $"Xóa chương trình {_name.Text}?", "Xóa khuyến mãi", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        _promotions.DeletePromotion(_id); _id = null; Refresh(); Load(_promotions.Promotions.FirstOrDefault() ?? new Promotion { IsActive = true });
    }
}
