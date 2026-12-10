using Microsoft.Data.Sqlite;
using TheCafePOS_WPF.Services;

/// <summary>
/// Staff take turns at the shared till by tapping their name and typing a 4–6 digit PIN.
/// The owner keeps signing in and approving with the full password.
/// </summary>
[TestFixture, FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class PinLoginTests
{
    private const string Owner = "pin-owner", OwnerPass = "PinOwner!2026", Staff = "pin-staff", StaffPass = "PinStaff!2026";
    private readonly string _dataDirectory = Path.Combine(Path.GetTempPath(), "thecafepos-tests", Guid.NewGuid().ToString("N"));
    private AuthService Auth => TestHost.Auth;

    [SetUp]
    public void SetUp()
    {
        TestHost.Start(_dataDirectory);
        Auth.CreateAccount(Owner, OwnerPass, "Owner");
        Auth.Login(Owner, OwnerPass);
        Auth.CreateAccount(Staff, StaffPass, "Cashier");
    }

    [TearDown]
    public void TearDown()
    {
        TestHost.Stop();
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(_dataDirectory, true); }
        catch (IOException) { }
    }
    [TestCase("1234", true)]
    [TestCase("123456", true)]
    [TestCase("123", false)]
    [TestCase("1234567", false)]
    [TestCase("12a4", false)]
    [TestCase("", false)]
    public void Pin_is_four_to_six_digits(string pin, bool valid) => Assert.That(AuthService.IsValidPin(pin), Is.EqualTo(valid));

    [Test]
    public void Owner_sets_staff_pin_and_staff_signs_in_with_it()
    {
        Auth.SetPin(Staff, "2468");
        Assert.That(Auth.Accounts.Single(a => a.Username == Staff).HasPin, Is.True);

        Auth.LoginWithPin(Staff, "2468");
        Assert.That(Auth.CurrentUser?.Username, Is.EqualTo(Staff));
        Assert.That(Auth.IsManager, Is.False);
    }

    [Test]
    public void Pin_survives_restart_and_is_stored_hashed()
    {
        Auth.SetPin(Staff, "2468");
        var stored = Auth.Accounts.Single(a => a.Username == Staff);
        Assert.That(stored.PinHash, Is.Not.EqualTo("2468"));
        Assert.That(stored.PinSalt, Is.Not.Empty);

        var restarted = TestHost.NewAuth();
        restarted.LoginWithPin(Staff, "2468");
        Assert.That(restarted.CurrentUser?.Username, Is.EqualTo(Staff));
    }

    [Test]
    public void Wrong_pin_is_rejected_and_five_misses_lock_the_account()
    {
        Auth.SetPin(Staff, "2468");
        for (int i = 0; i < 5; i++) Assert.Throws<InvalidOperationException>(() => Auth.LoginWithPin(Staff, "0000"));
        var locked = Assert.Throws<InvalidOperationException>(() => Auth.LoginWithPin(Staff, "2468"));
        Assert.That(locked!.Message, Does.Contain("sai nhiều lần"));
    }

    [Test]
    public void Staff_without_pin_or_locked_staff_cannot_use_pin()
    {
        Assert.Throws<InvalidOperationException>(() => Auth.LoginWithPin(Staff, "2468"));

        Auth.SetPin(Staff, "2468");
        Auth.SetAccountActive(Staff, false);
        Assert.Throws<InvalidOperationException>(() => Auth.LoginWithPin(Staff, "2468"));
    }

    [Test]
    public void Owner_has_no_pin()
    {
        Assert.Throws<InvalidOperationException>(() => Auth.SetPin(Owner, "1357"));
        Assert.Throws<InvalidOperationException>(() => Auth.ChangePin(OwnerPass, "1357"));
        Assert.Throws<InvalidOperationException>(() => Auth.LoginWithPin(Owner, "1357"));
    }

    [Test]
    public void Only_the_owner_sets_pins_and_invalid_pins_change_nothing()
    {
        Assert.Throws<InvalidOperationException>(() => Auth.SetPin(Staff, "12"));
        Assert.That(Auth.Accounts.Single(a => a.Username == Staff).HasPin, Is.False);

        Auth.SetPin(Staff, "2468");
        Auth.LoginWithPin(Staff, "2468");
        Assert.Throws<InvalidOperationException>(() => Auth.SetPin(Staff, "1111"));
    }
    [TestCase("1111", true)]
    [TestCase("000000", true)]
    [TestCase("1234", true)]
    [TestCase("3456", true)]
    [TestCase("9876", true)]
    [TestCase("543210", true)]
    [TestCase("2468", false)]
    [TestCase("1235", false)]
    [TestCase("1121", false)]
    public void Repeated_or_running_digits_are_weak(string pin, bool weak) => Assert.That(AuthService.IsWeakPin(pin), Is.EqualTo(weak));

    [Test]
    public void Weak_pins_cannot_be_set_or_chosen()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Auth.SetPin(Staff, "1234"));
        Assert.That(error!.Message, Does.Contain("dễ đoán"));
        Assert.That(Auth.Accounts.Single(a => a.Username == Staff).HasPin, Is.False);

        Auth.SetPin(Staff, "2468");
        Auth.LoginWithPin(Staff, "2468");
        Assert.Throws<InvalidOperationException>(() => Auth.ChangePin(StaffPass, "9876"));
        Auth.LoginWithPin(Staff, "2468");
    }

    [Test]
    public void Temporary_password_blocks_pin_sign_in()
    {
        Auth.SetPin(Staff, "2468");
        Auth.ResetPassword(Staff, "TempPass!2026");
        var error = Assert.Throws<InvalidOperationException>(() => Auth.LoginWithPin(Staff, "2468"));
        Assert.That(error!.Message, Does.Contain("mật khẩu tạm"));
        Assert.That(Auth.SignInLock(Staff).Failures, Is.EqualTo(0));
    }

    [Test]
    public void Locks_double_on_each_further_miss_up_to_thirty_minutes_and_survive_restart()
    {
        var account = Auth.Accounts.Single(a => a.Username == Staff);
        int[] expected = { 1, 2, 4, 8, 16, 30, 30 };
        for (int i = 0; i < expected.Length; i++)
        {
            for (int miss = 0; miss < (i == 0 ? 5 : 1); miss++) Assert.Throws<InvalidOperationException>(() => Auth.Login(Staff, "wrong-pass"));
            var until = Auth.SignInLock(Staff).LockedUntilUtc;
            Assert.That(until - DateTime.UtcNow, Is.InRange(TimeSpan.FromMinutes(expected[i]) - TimeSpan.FromSeconds(5), TimeSpan.FromMinutes(expected[i])));
            if (i < expected.Length - 1) account.LockedUntilUtc = DateTime.UtcNow.AddSeconds(-1);
        }
        Assert.That(Assert.Throws<InvalidOperationException>(() => TestHost.NewAuth().Login(Staff, StaffPass))!.Message, Does.Contain("30 phút"));
    }

    [Test]
    public void Staff_change_their_own_pin_with_their_password()
    {
        Auth.SetPin(Staff, "2468");
        Auth.LoginWithPin(Staff, "2468");

        Assert.Throws<InvalidOperationException>(() => Auth.ChangePin("wrong-password", "1357"));
        Auth.ChangePin(StaffPass, "1357");

        Assert.Throws<InvalidOperationException>(() => Auth.LoginWithPin(Staff, "2468"));
        Auth.LoginWithPin(Staff, "1357");
        Assert.That(Auth.CurrentUser?.Username, Is.EqualTo(Staff));
    }
}
