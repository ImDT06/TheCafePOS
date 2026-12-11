// Sheet DangNhap of Lab1_POS v1.3. DN-01, 02, 05–07, 10, 11, 15–17 check what the login window and the
// sales screen show, so they are run by hand on the app.
[TestFixture, FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class DangNhapTests : SystemTestBase
{
    private const string WrongLogin = "Tên đăng nhập hoặc mật khẩu không đúng.";

    [Test]
    public void DN_03_SaiMatKhau()
    {
        Assert.That(ErrorOf(() => Auth.Login("admin", "sai12345")), Is.EqualTo(WrongLogin));
        Assert.That(Auth.CurrentUser, Is.Null);
    }

    [Test]
    public void DN_04_TenDangNhapKhongTonTai()
    {
        Assert.That(ErrorOf(() => Auth.Login("khongco", "abc12345")), Is.EqualTo(WrongLogin), "Same message as a wrong password");
        Assert.That(Auth.CurrentUser, Is.Null);
    }

    [Test]
    public void DN_08_MatKhauPhanBietHoaThuong()
    {
        Assert.That(ErrorOf(() => Auth.Login("admin", "ADMIN123")), Is.EqualTo(WrongLogin));
        Assert.That(Auth.CurrentUser, Is.Null);
    }

    [Test]
    public void DN_09_TenDangNhapKhongPhanBietHoaThuongVaBoKhoangTrang()
    {
        Auth.Login("  ADMIN  ", "admin123");
        Assert.That(Auth.CurrentUser?.Username, Is.EqualTo("admin"));
        Assert.That(Auth.IsManager, Is.True, "Signed in with the owner's rights, as in DN-01");
    }

    [Test]
    public void DN_12_ChuoiKieuSqlInjection()
    {
        Assert.That(ErrorOf(() => Auth.Login("admin' OR '1'='1", "' OR '1'='1")), Is.EqualTo(WrongLogin));
        Assert.That(Auth.CurrentUser, Is.Null);
    }

    [Test]
    public void DN_13_Sai4LanRoiNhapDung()
    {
        for (int i = 0; i < 4; i++) Assert.That(ErrorOf(() => Auth.Login("staff", "sai12345")), Is.EqualTo(WrongLogin));
        Auth.Login("staff", "staff123");
        Assert.That(Auth.CurrentUser?.Username, Is.EqualTo("staff"), "The fifth attempt with the right password signs in");
    }

    [Test]
    public void DN_14_Sai5LanThiBiKhoa1Phut()
    {
        for (int i = 0; i < 5; i++) Assert.Throws<InvalidOperationException>(() => Auth.Login("staff", "sai12345"));
        Assert.That(ErrorOf(() => Auth.Login("staff", "staff123")), Is.EqualTo("Đăng nhập sai nhiều lần. Thử lại sau 1 phút."));
        Thread.Sleep(TimeSpan.FromSeconds(61));
        Auth.Login("staff", "staff123");
        Assert.That(Auth.CurrentUser?.Username, Is.EqualTo("staff"), "After more than a minute the right password signs in");
    }

    [Test]
    public void DN_18_MoLaiUngDungSauKhiDangXuat()
    {
        Auth.Login("staff", "staff123");
        Auth.RememberCurrentSession(true);   // "Giữ đăng nhập 30 ngày"
        Auth.Logout();
        var nextLaunch = TestHost.NewAuth();
        Assert.That(nextLaunch.TryRestoreSession(), Is.False, "The app asks to sign in again");
        Assert.That(nextLaunch.CurrentUser, Is.Null);
    }
}
