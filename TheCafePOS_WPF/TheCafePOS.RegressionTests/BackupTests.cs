using System.Net;
using System.Net.Http;
using System.Text;
using Microsoft.Data.Sqlite;
using TheCafePOS_WPF.Models;
using TheCafePOS_WPF.Services;

/// <summary>Local backups, the upload queue to Supabase, restore, and the Supabase client itself (no real network).</summary>
[TestFixture, FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class BackupTests
{
    private readonly string _dataDirectory = Path.Combine(Path.GetTempPath(), "thecafepos-tests", Guid.NewGuid().ToString("N"));
    private readonly FakeCloud _cloud = new();

    [SetUp]
    public void SetUp()
    {
        TestHost.Start(_dataDirectory);
        TestHost.Store.Save(); // the store document is what makes a file a TheCafePOS backup
    }

    [TearDown]
    public void TearDown()
    {
        TestHost.Stop();
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(_dataDirectory, true); }
        catch (IOException) { }
    }

    private BackupService Backup() => new(TestHost.Database, _cloud, TestHost.Auth);

    private static void SignInOwner()
    {
        if (TestHost.Auth.NeedsSetup) TestHost.Auth.CreateAccount("backup-owner", "BackupPass!2026", "Owner");
        TestHost.Auth.Login("backup-owner", "BackupPass!2026");
    }

    [Test]
    public void Backup_is_a_complete_database_copy()
    {
        string path = Backup().BackupNow();
        Assert.That(LocalDatabase.IsValidBackup(path), Is.True);
        Assert.That(path, Does.StartWith(Backup().Folder));
    }

    [Test]
    public async Task Backups_stay_queued_until_the_cloud_accepts_them()
    {
        var backup = Backup();
        string path = backup.BackupNow();
        _cloud.Fail = new HttpRequestException("offline");

        await backup.UploadPendingAsync();
        Assert.That(backup.PendingUploads, Is.EqualTo(1));
        Assert.That(backup.CloudStatus.LastError, Does.Contain("mất mạng"));

        _cloud.Fail = null;
        await backup.UploadPendingAsync();
        Assert.That(backup.PendingUploads, Is.EqualTo(0));
        Assert.That(backup.CloudStatus.LastError, Is.EqualTo(""));
        Assert.That(_cloud.Uploads, Has.Exactly(1).Items);
        var (objectPath, content) = _cloud.Uploads.Single();
        Assert.That(objectPath, Does.EndWith("/" + Path.GetFileName(path)));
        Assert.That(content, Is.EqualTo(File.ReadAllBytes(path)));

        await backup.UploadPendingAsync();
        Assert.That(_cloud.Uploads, Has.Exactly(1).Items); // nothing is sent twice
    }

    [Test]
    public async Task Nothing_is_uploaded_when_the_cloud_is_not_configured()
    {
        _cloud.Problem = "Chưa cấu hình";
        var backup = Backup();
        backup.BackupNow();
        await backup.UploadPendingAsync();
        Assert.That(_cloud.Uploads, Is.Empty);
        Assert.That(backup.CloudProblem, Is.EqualTo("Chưa cấu hình"));
    }

    [Test]
    public async Task Closing_a_shift_backs_up_and_uploads()
    {
        await Backup().BackupAfterShiftQuietlyAsync();
        Assert.That(_cloud.Uploads.Any(u => u.Path.EndsWith("-chot-ca.db")), Is.True);
    }

    [Test]
    public void Restore_brings_back_the_backed_up_data_and_keeps_a_safety_copy()
    {
        var backup = Backup();
        Assert.Throws<InvalidOperationException>(() => backup.Restore("missing.db")); // not signed in as manager
        SignInOwner();
        string before = backup.BackupNow();
        TestHost.Store.SaveCategory(new Category { Name = "Thêm sau khi sao lưu" });

        string notABackup = Path.Combine(_dataDirectory, "notes.db");
        File.WriteAllText(notABackup, "not a database");
        Assert.Throws<InvalidOperationException>(() => backup.Restore(notABackup));

        string safetyCopy = backup.Restore(before);
        Assert.That(LocalDatabase.IsValidBackup(safetyCopy), Is.True);

        TestHost.Start(_dataDirectory); // reopening the app
        Assert.That(TestHost.Store.Categories.Any(c => c.Name == "Thêm sau khi sao lưu"), Is.False);
        var restoredFromSafety = new LocalDatabase(Path.Combine(_dataDirectory, "check.db"));
        restoredFromSafety.RestoreFrom(safetyCopy);
        Assert.That(restoredFromSafety.Read<StoreState>("store")!.Categories.Select(c => c.Name), Does.Contain("Thêm sau khi sao lưu"));
    }
    [TestCase("https://abc.supabase.co/rest/v1/", "https://abc.supabase.co")]
    [TestCase(" https://abc.supabase.co/ ", "https://abc.supabase.co")]
    public void Options_accept_the_dashboard_url(string pasted, string expected)
    {
        var options = SupabaseOptions.Create(pasted, "sb_publishable_x", null);
        Assert.That(options.Url, Is.EqualTo(expected));
        Assert.That(options.Bucket, Is.EqualTo("backups"));
        Assert.That(options.Problem, Is.Null);
    }
    [TestCase("sb_secret_abc")]
    [TestCase("eyJhbGciOiJIUzI1NiJ9.eyJyb2xlIjoic2VydmljZV9yb2xlIn0.sig")] // {"role":"service_role"}
    public void Options_refuse_keys_that_could_read_or_delete_backups(string key)
    {
        Assert.That(SupabaseOptions.Create("https://abc.supabase.co", key, null).Problem, Does.Contain("secret"));
    }

    [Test]
    public void Options_report_missing_configuration()
    {
        Assert.That(SupabaseOptions.Create(null, null, null).Problem, Is.Not.Null);
    }

    [Test]
    public async Task Client_inserts_a_new_object_with_the_publishable_key()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, "{}");
        var client = new SupabaseStorageClient(new HttpClient(handler), SupabaseOptions.Create("https://abc.supabase.co", "sb_publishable_x", null));
        await client.UploadAsync("quay 1/cafe-1.db", new byte[] { 1, 2, 3 });
        var request = handler.Requests.Single();
        Assert.That(request.Method, Is.EqualTo(HttpMethod.Post));
        Assert.That(request.RequestUri!.AbsoluteUri, Is.EqualTo("https://abc.supabase.co/storage/v1/object/backups/quay%201/cafe-1.db"));
        Assert.That(request.Headers.GetValues("apikey").Single(), Is.EqualTo("sb_publishable_x"));
        Assert.That(request.Headers.GetValues("x-upsert").Single(), Is.EqualTo("false"));
        Assert.That(request.Headers.Contains("Authorization"), Is.False);
    }

    [Test]
    public async Task Client_treats_an_existing_object_as_uploaded()
    {
        var client = new SupabaseStorageClient(new HttpClient(new FakeHandler(HttpStatusCode.BadRequest, "{\"error\":\"Duplicate\",\"statusCode\":\"409\"}")), SupabaseOptions.Create("https://abc.supabase.co", "sb_publishable_x", null));
        await client.UploadAsync("a/b.db", new byte[] { 1 });
    }

    [Test]
    public void Client_explains_a_bucket_that_rejects_uploads()
    {
        var client = new SupabaseStorageClient(new HttpClient(new FakeHandler(HttpStatusCode.BadRequest, "{\"message\":\"new row violates row-level security policy\"}")), SupabaseOptions.Create("https://abc.supabase.co", "sb_publishable_x", null));
        var error = Assert.ThrowsAsync<InvalidOperationException>(() => client.UploadAsync("a/b.db", new byte[] { 1 }));
        Assert.That(error!.Message, Does.Contain("supabase-backup.sql"));
    }

    private sealed class FakeCloud : ICloudBackupClient
    {
        public string? Problem { get; set; }
        public Exception? Fail { get; set; }
        public List<(string Path, byte[] Content)> Uploads { get; } = new();

        public Task UploadAsync(string objectPath, byte[] content, CancellationToken ct = default)
        {
            if (Fail is not null) throw Fail;
            Uploads.Add((objectPath, content));
            return Task.CompletedTask;
        }
    }

    private sealed class FakeHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode _status;
        private readonly string _body;
        public FakeHandler(HttpStatusCode status, string body) { _status = status; _body = body; }
        public List<HttpRequestMessage> Requests { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(new HttpResponseMessage(_status) { Content = new StringContent(_body, Encoding.UTF8, "application/json") });
        }
    }
}
