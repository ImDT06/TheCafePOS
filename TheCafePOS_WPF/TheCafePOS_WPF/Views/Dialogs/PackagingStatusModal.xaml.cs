using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using TheCafePOS_WPF.Core;
using TheCafePOS_WPF.Models;
using TheCafePOS_WPF.Services;
using TheCafePOS_WPF.Services.Interfaces;

namespace TheCafePOS_WPF.Views.Dialogs;

// Packaging stock: one list; receiving and counting are a button on each row, rarer actions sit under ⋯.
public partial class PackagingStatusModal : Window
{
    private readonly IInventoryService _inventory;
    private readonly IAuthService _auth;
    public PackagingStatusModal(IInventoryService inventory, IAuthService auth)
    {
        _inventory = inventory;
        _auth = auth;
        InitializeComponent();
        // Cashiers may look at stock and its history; only the owner changes it.
        if (!_auth.IsManager) { BtnNew.Visibility = Visibility.Collapsed; ActionsColumn.Visibility = Visibility.Collapsed; Status.Text = "Chủ quán mới được nhập kho, kiểm kê hoặc sửa bao bì."; }
        Refresh();
        Loaded += (_, _) => Refresh(); // checkouts may have used cups while this sat in a tab
    }

    private Window Host => Embedded.HostOf(this);

    private void Refresh()
    {
        DgPackaging.ItemsSource = _inventory.PackagingInventory.ToList();
        int low = _inventory.PackagingInventory.Count(p => p.IsLowStock);
        Summary.Text = $"{_inventory.PackagingInventory.Count} loại bao bì" + (low > 0 ? $" • {low} loại sắp hết (tô vàng)" : " • đủ hàng");
    }

    private static PackagingItem Row(object sender) => (PackagingItem)((FrameworkElement)sender).DataContext;

    private void Receive_Click(object sender, RoutedEventArgs e) => ChangeStock(Row(sender), "Nhập kho");
    private void Count_Click(object sender, RoutedEventArgs e) => ChangeStock(Row(sender), "Kiểm kê");

    private void More_Click(object sender, RoutedEventArgs e)
    {
        var item = Row(sender);
        var menu = new ContextMenu { PlacementTarget = (UIElement)sender, Placement = PlacementMode.Bottom };
        void Add(string text, Action action) { var mi = new MenuItem { Header = text }; mi.Click += (_, _) => action(); menu.Items.Add(mi); }
        Add("Báo hao hụt (hỏng, mất)…", () => ChangeStock(item, DataStoreService.WasteMovement));
        Add("Điều chỉnh tăng / giảm…", () => ChangeStock(item, "Điều chỉnh"));
        menu.Items.Add(new Separator());
        Add("Xem lịch sử", () => ShowHistory(item));
        Add("Sửa tên, đơn vị, ngưỡng…", () => EditPack(item));
        Add("Xóa bao bì", () => DeletePack(item));
        menu.IsOpen = true;
    }

    // One small dialog per action, worded for what the owner is doing; the stock rules stay in UpdateStock.
    private void ChangeStock(PackagingItem item, string operation)
    {
        var (title, label, reasonDefault, allowNegative) = operation switch
        {
            "Nhập kho" => ("Nhập thêm", "Số lượng nhập thêm", "Nhập hàng", false),
            "Kiểm kê" => ("Kiểm kê", "Số đếm được thực tế", "Kiểm kê định kỳ", false),
            "Điều chỉnh" => ("Điều chỉnh", "Số tăng (+) hoặc giảm (−)", "", true),
            _ => ("Báo hao hụt", "Số bị hỏng / mất", "", false)
        };
        var w = PosUi.Dialog(Host, $"{title}: {item.Name}", 420);
        var qty = new TextBox { FontSize = 22, Padding = new Thickness(8), Margin = new Thickness(0, 4, 0, 6) };
        TouchInput.SetNumeric(qty, true); TouchInput.SetAllowNegative(qty, allowNegative); TouchInput.SetUnit(qty, item.Unit); TouchInput.SetLabel(qty, label);
        var preview = PosUi.Text($"Đang có: {item.StockQuantity:N0} {item.Unit}", 14, true, PosUi.Muted);
        var reason = new TextBox { Text = reasonDefault, Padding = new Thickness(6), Margin = new Thickness(0, 4, 0, 6), MaxLength = 300 };
        var error = PosUi.Text("", 13, color: PosUi.Danger);
        qty.TextChanged += (_, _) =>
        {
            if (!int.TryParse(qty.Text, out var n)) { preview.Text = $"Đang có: {item.StockQuantity:N0} {item.Unit}"; return; }
            long after = operation switch { "Kiểm kê" => n, "Hao hụt" => (long)item.StockQuantity - n, _ => (long)item.StockQuantity + n };
            preview.Text = $"Tồn: {item.StockQuantity:N0} → {after:N0} {item.Unit}";
        };
        var ok = PosUi.Button("Lưu", (_, _) =>
        {
            try
            {
                if (!int.TryParse(qty.Text, out var n)) throw FieldError.Mark(qty, "Nhập số nguyên.");
                _inventory.UpdateStock(item.Id, operation, n, reason.Text);
                w.DialogResult = true;
            }
            catch (InvalidOperationException ex) { error.Text = ex.Message; }
        }, "PrimaryButton");
        ok.IsDefault = true;
        var actions = new UniformGrid { Columns = 2, Margin = new Thickness(-4, 10, -4, 0), Children = { PosUi.Button("Hủy", (_, _) => w.DialogResult = false), ok } };
        w.Content = new StackPanel { Margin = new Thickness(20), Children = { PosUi.Text($"{title}: {item.Name}", 20, true), new Border { Height = 8 }, PosUi.Text(label), qty, preview, new Border { Height = 8 }, PosUi.Text("Ghi chú (bắt buộc)"), reason, error, actions } };
        w.Loaded += (_, _) => qty.Focus();
        if (w.ShowDialog() != true) return;
        Refresh();
        Toast.Show(Host, $"Đã lưu: {item.Name}.");
    }

    private void ShowHistory(PackagingItem? item)
    {
        var w = PosUi.Dialog(Host, item is null ? "Lịch sử nhập / xuất bao bì" : $"Lịch sử: {item.Name}", 900);
        w.SizeToContent = SizeToContent.Manual; w.Height = 560; w.ResizeMode = ResizeMode.CanResize;
        var grid = new DataGrid { IsReadOnly = true, AutoGenerateColumns = false, CanUserAddRows = false, HeadersVisibility = DataGridHeadersVisibility.Column };
        EmptyState.SetText(grid, "Chưa có thay đổi nào");
        foreach (var (header, path, width, format) in new (string, string, double, string?)[]
        {
            ("Thời gian", "CreatedAt", 140, "dd/MM/yyyy HH:mm"), ("Bao bì", "PackagingName", 150, null), ("Loại", "Type", 100, null),
            ("Thay đổi", "Change", 80, "+#,0;-#,0;0"), ("Còn lại", "After", 80, "N0"), ("Người làm", "Operator", 100, null), ("Ghi chú", "Reason", double.NaN, null)
        })
        {
            var binding = new System.Windows.Data.Binding(path) { StringFormat = format };
            grid.Columns.Add(new DataGridTextColumn { Header = header, Binding = binding, Width = double.IsNaN(width) ? new DataGridLength(1, DataGridLengthUnitType.Star) : new DataGridLength(width) });
        }
        grid.ItemsSource = _inventory.StockMovements.Where(m => item is null || m.PackagingId == item.Id).OrderByDescending(m => m.CreatedAt).ToList();
        var close = PosUi.Button("Đóng", (_, _) => w.Close(), minHeight: 40);
        close.HorizontalAlignment = HorizontalAlignment.Right; close.Width = 110;
        var root = new DockPanel { Margin = new Thickness(16) };
        DockPanel.SetDock(close, Dock.Bottom);
        root.Children.Add(close); root.Children.Add(grid);
        w.Content = root;
        w.ShowDialog();
    }

    private void EditPack(PackagingItem? existing)
    {
        var w = PosUi.Dialog(Host, existing is null ? "Thêm bao bì" : $"Sửa bao bì: {existing.Name}", 420);
        TextBox Box(string text) => new() { Text = text, Padding = new Thickness(6), Margin = new Thickness(0, 4, 0, 8) };
        var name = Box(existing?.Name ?? ""); var unit = Box(existing?.Unit ?? "Cái"); var warning = Box(existing?.WarningThreshold.ToString() ?? "50");
        TouchInput.SetNumeric(warning, true);
        var error = PosUi.Text("", 13, color: PosUi.Danger);
        var ok = PosUi.Button(existing is null ? "Thêm" : "Lưu", (_, _) =>
        {
            try
            {
                if (string.IsNullOrWhiteSpace(name.Text)) throw FieldError.Mark(name, "Nhập tên bao bì.");
                if (string.IsNullOrWhiteSpace(unit.Text)) throw FieldError.Mark(unit, "Nhập đơn vị tính.");
                if (!int.TryParse(warning.Text, out var t) || t < 0) throw FieldError.Mark(warning, "Ngưỡng cảnh báo phải là số nguyên không âm.");
                _inventory.SavePackagingItem(new PackagingItem { Id = existing?.Id ?? Guid.NewGuid().ToString(), Name = name.Text, Unit = unit.Text, WarningThreshold = t });
                w.DialogResult = true;
            }
            catch (InvalidOperationException ex) { error.Text = ex.Message; }
        }, "PrimaryButton");
        ok.IsDefault = true;
        var actions = new UniformGrid { Columns = 2, Margin = new Thickness(-4, 10, -4, 0), Children = { PosUi.Button("Hủy", (_, _) => w.DialogResult = false), ok } };
        w.Content = new StackPanel { Margin = new Thickness(20), Children = {
            PosUi.Text(existing is null ? "Thêm bao bì" : "Sửa bao bì", 20, true),
            PosUi.Text(existing is null ? "Thêm xong, bấm Nhập thêm để nhập số lượng ban đầu." : "Số lượng tồn đổi bằng Nhập thêm hoặc Kiểm kê.", 13, color: PosUi.Muted),
            new Border { Height = 8 }, PosUi.Text("Tên bao bì"), name, PosUi.Text("Đơn vị tính"), unit, PosUi.Text("Cảnh báo khi tồn ≤"), warning, error, actions } };
        w.Loaded += (_, _) => name.Focus();
        if (w.ShowDialog() != true) return;
        Refresh();
        Toast.Show(Host, existing is null ? "Đã thêm bao bì. Bấm Nhập thêm để nhập số lượng." : "Đã lưu bao bì.");
    }

    private void DeletePack(PackagingItem item)
    {
        if (MessageBox.Show(Host, $"Xóa bao bì {item.Name}?", "Xóa bao bì", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        try { _inventory.DeletePackagingItem(item.Id); Refresh(); Toast.Show(Host, "Đã xóa bao bì."); }
        catch (InvalidOperationException ex) { Toast.Show(Host, ex.Message, true); }
    }

    private void NewPack_Click(object sender, RoutedEventArgs e) => EditPack(null);
    private void AllHistory_Click(object sender, RoutedEventArgs e) => ShowHistory(null);
    private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();
}
