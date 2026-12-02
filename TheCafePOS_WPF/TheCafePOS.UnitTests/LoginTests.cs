using TheCafePOS_WPF.Services;

/// <summary>Lab2 sheet Login: AuthService.Login(string username, string password).</summary>
[TestFixture]
public class LoginTests
{
    private const string WrongLogin = "Tên đăng nhập hoặc mật khẩu không đúng.";
    private TestHost _host = null!;
    private AuthService Auth => _host.Auth;

    // Precondition: staff / staff123 active, lan locked by the owner.
    [SetUp]
    public void SetUp()
    {
        _host = new TestHost();
        Auth.CreateAccount("staff", "staff123", "Cashier");
        Auth.CreateAccount("lan", "staff123", "Cashier");
        Auth.SetAccountActive("lan", false);
    }

    [TearDown]
    public void TearDown() => _host.Dispose();

    private StaffAccount Staff => Auth.Accounts.Single(a => a.Username == "staff");

    private void FailTimes(int times)
    {
        for (int i = 0; i < times; i++) Assert.Throws<InvalidOperationException>(() => Auth.Login("staff", "sai12345"));
    }

    private static void AssertLockedFor(DateTime until, int minutes) =>
        Assert.That(until, Is.EqualTo(DateTime.UtcNow.AddMinutes(minutes)).Within(TimeSpan.FromSeconds(5)));

    [TestCase("staff", TestName = "UTCID01")]
    [TestCase("  STAFF  ", TestName = "UTCID02")]
    public void Correct_password_signs_in(string username)
    {
        Auth.Login(username, "staff123");
        Assert.That(Auth.CurrentUser!.Username, Is.EqualTo("staff"));
        Assert.That(Auth.SignInLock("staff").Failures, Is.EqualTo(0));
    }

    [TestCase("staff", "sai12345", TestName = "UTCID03")]
    [TestCase("staff", "STAFF123", TestName = "UTCID04")]
    [TestCase("khongco", "sai12345", TestName = "UTCID05")]
    [TestCase("lan", "staff123", TestName = "UTCID06")]
    [TestCase("", "staff123", TestName = "UTCID07")]
    [TestCase("staff", "", TestName = "UTCID08")]
    public void Wrong_credentials_are_refused_and_counted(string username, string password)
    {
        var before = Auth.CurrentUser;
        var ex = Assert.Throws<InvalidOperationException>(() => Auth.Login(username, password));
        Assert.That(ex!.Message, Is.EqualTo(WrongLogin));
        Assert.That(Auth.CurrentUser, Is.SameAs(before));
        Assert.That(Auth.SignInLock(username).Failures, Is.EqualTo(1));
    }

    [TestCase(TestName = "UTCID09")]
    public void Fifth_try_correct_after_four_failures_signs_in()
    {
        FailTimes(4);
        Auth.Login("staff", "staff123");
        Assert.That(Auth.CurrentUser!.Username, Is.EqualTo("staff"));
        Assert.That(Auth.SignInLock("staff").Failures, Is.EqualTo(0));
    }

    [TestCase(TestName = "UTCID10")]
    public void Fifth_failure_locks_for_one_minute()
    {
        FailTimes(4);
        var ex = Assert.Throws<InvalidOperationException>(() => Auth.Login("staff", "sai12345"));
        Assert.That(ex!.Message, Is.EqualTo(WrongLogin));
        Assert.That(Auth.SignInLock("staff").Failures, Is.EqualTo(0));
        AssertLockedFor(Auth.SignInLock("staff").LockedUntilUtc, 1);
    }

    [TestCase(TestName = "UTCID11")]
    public void Locked_account_refuses_even_the_right_password()
    {
        FailTimes(5);
        var before = Auth.CurrentUser;
        var ex = Assert.Throws<InvalidOperationException>(() => Auth.Login("staff", "staff123"));
        Assert.That(ex!.Message, Is.EqualTo("Đăng nhập sai nhiều lần. Thử lại sau 1 phút."));
        Assert.That(Auth.CurrentUser, Is.SameAs(before));
    }

    [TestCase(TestName = "UTCID12")]
    public void Lock_expires_after_one_minute()
    {
        FailTimes(5);
        Staff.LockedUntilUtc = DateTime.UtcNow.AddSeconds(-1); // stands in for waiting out the minute
        Auth.Login("staff", "staff123");
        Assert.That(Auth.CurrentUser!.Username, Is.EqualTo("staff"));
        Assert.That(Auth.SignInLock("staff").Failures, Is.EqualTo(0));
    }

    [TestCase(TestName = "UTCID13")]
    public void Wrong_again_after_a_lock_doubles_it()
    {
        FailTimes(5);
        Staff.LockedUntilUtc = DateTime.UtcNow.AddSeconds(-1);
        var ex = Assert.Throws<InvalidOperationException>(() => Auth.Login("staff", "sai12345"));
        Assert.That(ex!.Message, Is.EqualTo(WrongLogin));
        Assert.That(Auth.SignInLock("staff").Failures, Is.EqualTo(0));
        AssertLockedFor(Auth.SignInLock("staff").LockedUntilUtc, 2);
    }

    [TestCase(TestName = "UTCID14")]
    public void Lock_survives_an_app_restart()
    {
        FailTimes(5);
        var restarted = _host.Restart();
        var ex = Assert.Throws<InvalidOperationException>(() => restarted.Login("staff", "staff123"));
        Assert.That(ex!.Message, Is.EqualTo("Đăng nhập sai nhiều lần. Thử lại sau 1 phút."));
    }

    [TestCase(TestName = "UTCID15")]
    public void Successful_sign_in_resets_the_lock_level()
    {
        FailTimes(5);
        Staff.LockedUntilUtc = DateTime.UtcNow.AddSeconds(-1);
        Auth.Login("staff", "staff123");
        FailTimes(4);
        Assert.That(Auth.SignInLock("staff").LockedUntilUtc, Is.LessThan(DateTime.UtcNow));
        FailTimes(1);
        AssertLockedFor(Auth.SignInLock("staff").LockedUntilUtc, 1);
    }

    [TestCase(TestName = "UTCID16")]
    public void Wrong_pins_and_wrong_passwords_share_one_counter()
    {
        Auth.SetPin("staff", "2468");
        FailTimes(3);
        for (int i = 0; i < 2; i++) Assert.Throws<InvalidOperationException>(() => Auth.LoginWithPin("staff", "1357"));
        AssertLockedFor(Auth.SignInLock("staff").LockedUntilUtc, 1);
        Assert.Throws<InvalidOperationException>(() => Auth.LoginWithPin("staff", "2468"));
    }

    [TestCase(TestName = "UTCID17")]
    public void Lock_on_one_account_does_not_affect_another()
    {
        Auth.CreateAccount("minh", "staff123", "Cashier");
        FailTimes(5);
        Auth.Login("minh", "staff123");
        Assert.That(Auth.CurrentUser!.Username, Is.EqualTo("minh"));
    }

    [TestCase(TestName = "UTCID18")]
    public void Unknown_username_is_locked_too()
    {
        for (int i = 0; i < 5; i++) Assert.Throws<InvalidOperationException>(() => Auth.Login("khongco", "sai12345"));
        var ex = Assert.Throws<InvalidOperationException>(() => Auth.Login("khongco", "sai12345"));
        Assert.That(ex!.Message, Is.EqualTo("Đăng nhập sai nhiều lần. Thử lại sau 1 phút."));
    }

    [TestCase(TestName = "UTCID19")]
    public void Owner_password_reset_lifts_the_lock()
    {
        FailTimes(5);
        Auth.ResetPassword("staff", "TempPass!2026");
        Auth.Login("staff", "TempPass!2026");
        Assert.That(Auth.CurrentUser!.Username, Is.EqualTo("staff"));
    }

    [TestCase(TestName = "UTCID20")]
    public void Owner_reactivating_an_account_lifts_the_lock()
    {
        FailTimes(5);
        Auth.SetAccountActive("staff", false);
        Auth.SetAccountActive("staff", true);
        Auth.Login("staff", "staff123");
        Assert.That(Auth.CurrentUser!.Username, Is.EqualTo("staff"));
    }
}
