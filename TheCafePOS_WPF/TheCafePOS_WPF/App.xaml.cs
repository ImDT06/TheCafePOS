using System;
using System.Windows;
using TheCafePOS_WPF.Services;
using TheCafePOS_WPF.Views.Dialogs;
using System.Threading;
using Microsoft.Extensions.DependencyInjection;
using TheCafePOS_WPF.Services.Interfaces;

namespace TheCafePOS_WPF
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        private Mutex? _instanceMutex;
        // All sizes of the .ico, so Windows picks a sharp one for the title bar and the taskbar.
        private static readonly Lazy<System.Windows.Media.ImageSource> AppIcon = new(() =>
            System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/Assets/App/app.ico")));

        /// <summary>Composition root: mọi service và window chính được đăng ký tại đây.</summary>
        public static IServiceProvider Services { get; private set; } = null!;

        /// <summary>Builds the application's service container; tests and the UI smoke harness use the same wiring.</summary>
        /// <param name="dataDirectory">Folder for the shop database; null uses THECAFEPOS_DATA_DIR or the user's app data folder.</param>
        public static IServiceProvider BuildServices(string? dataDirectory = null)
        {
            var services = new ServiceCollection();
            services.AddSingleton(_ => new LocalDatabase(dataDirectory is null ? null : System.IO.Path.Combine(dataDirectory, "cafe.db")));
            // Auth reads the current shift only when an account change needs it, which breaks the auth <-> store cycle.
            services.AddSingleton(sp => new AuthService(sp.GetRequiredService<LocalDatabase>(), () => sp.GetRequiredService<IShiftService>().CurrentShift,
                username => sp.GetRequiredService<DataStoreService>().HasStaffHistory(username)));
            services.AddSingleton<IAuthService>(sp => sp.GetRequiredService<AuthService>());
            services.AddSingleton<DataStoreService>();
            services.AddSingleton<IDataStoreService>(sp => sp.GetRequiredService<DataStoreService>());
            // Each focused view resolves to the same store, so all of them see one consistent snapshot.
            services.AddSingleton<ICatalogService>(sp => sp.GetRequiredService<IDataStoreService>());
            services.AddSingleton<IInventoryService>(sp => sp.GetRequiredService<IDataStoreService>());
            services.AddSingleton<IShiftService>(sp => sp.GetRequiredService<IDataStoreService>());
            services.AddSingleton<IFinanceService>(sp => sp.GetRequiredService<IDataStoreService>());
            services.AddSingleton<ICustomerService>(sp => sp.GetRequiredService<IDataStoreService>());
            services.AddSingleton<IPromotionService>(sp => sp.GetRequiredService<IDataStoreService>());
            services.AddSingleton<IStoreSettingsService>(sp => sp.GetRequiredService<IDataStoreService>());
            services.AddSingleton<IOrderService>(sp => sp.GetRequiredService<IDataStoreService>());
            services.AddSingleton<HoldOrderService>();
            services.AddSingleton<IHoldOrderService>(sp => sp.GetRequiredService<HoldOrderService>());
            services.AddSingleton<StickerPrinterService>();
            services.AddSingleton<IStickerPrinterService>(sp => sp.GetRequiredService<StickerPrinterService>());
            services.AddSingleton<IVietQRService, VietQRService>();
            services.AddSingleton<ISePayService, SePayService>();
            services.AddSingleton<ICloudBackupClient>(_ => new SupabaseStorageClient(new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(60) }, SupabaseOptions.FromEnvironment()));
            services.AddSingleton<IBackupService, BackupService>();
            services.AddSingleton<Views.IDialogFactory, Views.DialogFactory>();
            services.AddTransient<ViewModels.MainViewModel>();
            services.AddTransient<MainWindow>();
            return services.BuildServiceProvider();
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            // Money and dates always read the Vietnamese way (55.000đ, 10/12/2026), whatever region Windows is set to.
            var vietnamese = System.Globalization.CultureInfo.GetCultureInfo("vi-VN");
            System.Globalization.CultureInfo.DefaultThreadCurrentCulture = System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = vietnamese;
            System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.CurrentUICulture = vietnamese;
            FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement), new FrameworkPropertyMetadata(System.Windows.Markup.XmlLanguage.GetLanguage(vietnamese.IetfLanguageTag)));
            base.OnStartup(e);
            // Esc closes any dialog; the main POS window is never closed by keyboard.
            EventManager.RegisterClassHandler(typeof(Window), UIElement.PreviewKeyDownEvent, new System.Windows.Input.KeyEventHandler((s, k) =>
            {
                if (k.Key == System.Windows.Input.Key.Escape && s is Window w && w is not TheCafePOS_WPF.MainWindow && w.Owner is not null) { k.Handled = true; w.Close(); }
            }));
            EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler((sender, _) =>
            {
                if (sender is not Window window) return;
                var area = SystemParameters.WorkArea;
                window.MinWidth = Math.Min(window.MinWidth, area.Width);
                window.MinHeight = Math.Min(window.MinHeight, area.Height);
                window.MaxWidth = area.Width; window.MaxHeight = area.Height;
                window.UseLayoutRounding = true;
                if (window.ReadLocalValue(Window.FontSizeProperty) == DependencyProperty.UnsetValue) window.FontSize = 14;
                // ApplicationIcon only marks the .exe; the title bar and taskbar take each window's own Icon.
                window.Icon ??= AppIcon.Value;
            }));
            try
            {
                _instanceMutex = new Mutex(true, "Local\\TheCafePOS_WPF_SingleInstance", out bool created);
                if (!created) { MessageBox.Show("TheCafePOS đang chạy. Vui lòng sử dụng cửa sổ hiện có."); Shutdown(); return; }
                Services = BuildServices();
                System.Threading.Tasks.Task.Run(Services.GetRequiredService<IBackupService>().BackupDailyQuietlyAsync);
                _ = Services.GetRequiredService<IDataStoreService>();
                if (!Services.GetRequiredService<IAuthService>().TryRestoreSession() && Services.GetRequiredService<Views.IDialogFactory>().Create<LoginWindow>(null).ShowDialog() != true) { Shutdown(); return; }
                MainWindow = Services.GetRequiredService<MainWindow>();
                ShutdownMode = ShutdownMode.OnMainWindowClose;
                MainWindow.Show();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Không thể khởi động ứng dụng: {ex.Message}", "TheCafePOS");
                Shutdown();
            }
        }
    }
}

