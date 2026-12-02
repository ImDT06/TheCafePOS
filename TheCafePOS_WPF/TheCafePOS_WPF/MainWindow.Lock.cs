using System.Runtime.InteropServices;
using System.Windows;
using TheCafePOS_WPF.Views.Dialogs;
namespace TheCafePOS_WPF;
// Screen lock: F12, the Khóa máy button, or no input for the owner's configured minutes (0 turns it off).
public partial class MainWindow
{
    private readonly System.Windows.Threading.DispatcherTimer _idleCheck = new() { Interval = TimeSpan.FromSeconds(15) };
    private bool _locked;

    [StructLayout(LayoutKind.Sequential)] private struct LastInputInfo { public uint Size; public uint Time; }
    [DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref LastInputInfo info);
    // Time since the last key, click or touch anywhere on the machine.
    private static TimeSpan IdleTime()
    {
        var info = new LastInputInfo { Size = (uint)Marshal.SizeOf<LastInputInfo>() };
        return GetLastInputInfo(ref info) ? TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - info.Time)) : TimeSpan.Zero;
    }

    private void StartIdleLock()
    {
        _idleCheck.Tick += (_, _) =>
        {
            int minutes = _vm.AutoLockMinutes;
            // A payment or other dialog in progress is left alone; the lock waits until it closes.
            if (minutes <= 0 || _locked || !IsVisible || OwnedWindows.Cast<Window>().Any(w => w.IsVisible)) return;
            if (IdleTime() >= TimeSpan.FromMinutes(minutes)) LockScreen();
        };
        _idleCheck.Start();
        Closed += (_, _) => _idleCheck.Stop();
    }

    private void LockScreen_Click(object sender, RoutedEventArgs e) => LockScreen();

    // The cart stays as it is for whoever comes back; if someone else signs in, it is parked as a held order for them to find.
    private void LockScreen()
    {
        if (_locked || _auth.CurrentUser is not { } user) return;
        UtilitiesPopup.IsOpen = false;
        try { _auth.Logout(); }
        catch (Exception ex) { MessageBox.Show(this, "Không thể khóa máy: " + ex.Message); return; }
        _locked = true;
        Hide();
        try
        {
            if (_dialogs.Create<LoginWindow>(null).ShowDialog() != true) { Close(); return; }
            if (_vm.HasItems && !string.Equals(_auth.CurrentUser?.Username, user.Username, StringComparison.OrdinalIgnoreCase))
            {
                try { _vm.HoldCurrentOrder($"Giỏ của {user.Username} khi khóa máy"); }
                catch (Exception ex) { MessageBox.Show(this, "Không thể chuyển giỏ của người trước thành đơn giữ: " + ex.Message); }
            }
            RefreshSession(); Show(); Activate();
        }
        finally { _locked = false; }
    }
}
