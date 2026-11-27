using System.IO.Compression;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace NewsReview.Tests;

/// <summary>File > Automatic Backups..., the same checks as tests/test_auto_backup.py in TaskList and SpendTracker.</summary>
public class AutoBackupTests : IDisposable
{
    static readonly Regex Name = new(@"^newsreview-backup-\d{8}-\d{6}\.zip$");
    readonly TempDirectory folder = new();

    public void Dispose() => folder.Dispose();

    object Settings(string? path = null, string frequency = "daily", string time = "02:00", int day = 0, int keep = 30) =>
        new { enabled = true, frequency, time, day, folder = path ?? folder.Path, keep };

    string[] Backups() => [.. Directory.GetFiles(folder.Path).Select(Path.GetFileName).Where(name => Name.IsMatch(name!)).Order(StringComparer.Ordinal)!];

    [Fact]
    public async Task StartsOffAndRefusesBadSettings()
    {
        using var host = new AppHost();
        var client = await host.SignedIn();
        var (status, state) = await client.Json("/api/auto-backup");
        Assert.Equal(200, status);
        Assert.False(state!["enabled"]!.GetValue<bool>());
        Assert.Null(state["next_run_at"]);
        var blocker = folder.File("a-file");
        File.WriteAllText(blocker, "not a folder");
        foreach (var (body, message) in new (object, string)[]
        {
            (Settings(""), "Enter the folder"), (Settings("relative/folder"), "full path"), (Settings(frequency: "monthly"), "every hour"),
            (Settings(time: "25:00"), "HH:MM"), (Settings(day: 7), "day of the week"), (Settings(keep: -1), "Keep between"),
            (Settings(Path.Combine(blocker, "inside")), "cannot write"), (new { enabled = true }, "every automatic backup setting"),
        })
        {
            var (refused, error) = await client.Json("/api/auto-backup", HttpMethod.Put, body);
            Assert.Equal(400, refused);
            Assert.Contains(message, (string)error!["error"]!);
        }
        Assert.Equal([blocker], Directory.GetFiles(folder.Path));
    }

    [Fact]
    public async Task BackUpNowSavesTheDownloadZipAndKeepsTheNewest()
    {
        using var host = new AppHost();
        var client = await host.SignedIn();
        using var download = new ZipArchive(new MemoryStream(await client.GetByteArrayAsync("/api/backup")));
        for (var day = 1; day <= 5; day++) File.WriteAllText(folder.File($"newsreview-backup-2020010{day}-020000.zip"), "old");
        File.WriteAllText(folder.File("notes.txt"), "keep me");

        Assert.Equal(200, (await client.Json("/api/auto-backup", HttpMethod.Put, Settings(keep: 2))).Status);
        var (status, state) = await client.Json("/api/auto-backup/run", HttpMethod.Post);
        Assert.Equal(200, status);
        Assert.Null(state!["last_error"]);
        var file = (string)state["last_file"]!;
        Assert.Matches(Name, file);
        Assert.Equal(["newsreview-backup-20200105-020000.zip", file], Backups());
        Assert.True(File.Exists(folder.File("notes.txt")));
        Assert.DoesNotContain(Directory.GetFiles(folder.Path), path => path.EndsWith(".partial"));
        using var saved = ZipFile.OpenRead(folder.File(file));
        Assert.Equal(download.Entries.Select(entry => entry.FullName).Order(), saved.Entries.Select(entry => entry.FullName).Order());
        Assert.DoesNotContain(saved.Entries, entry => entry.FullName.Contains("auto-backup"));
    }

    [Fact]
    public async Task ABackupMissedWhileStoppedRunsAtStartup()
    {
        using var host = new AppHost();
        Directory.CreateDirectory(host.DataPath);
        var twoDaysAgo = DateTimeOffset.Now.AddDays(-2).ToString("O");
        var settings = JsonNode.Parse(System.Text.Json.JsonSerializer.Serialize(Settings(frequency: "hourly")))!.AsObject();
        settings["savedAt"] = twoDaysAgo;
        settings["lastAttemptAt"] = twoDaysAgo;
        File.WriteAllText(Path.Combine(host.DataPath, "auto-backup.json"), settings.ToJsonString());
        var client = await host.SignedIn();
        await Fixtures.WaitUntil(() => Backups().Length == 1);
        var (_, state) = await client.Json("/api/auto-backup");
        Assert.Equal(Backups()[0], (string)state!["last_file"]!);
        Assert.True(DateTimeOffset.Parse((string)state["next_run_at"]!) > DateTimeOffset.Now);
    }

    [Fact]
    public async Task DownloadUsesTheSameName()
    {
        using var host = new AppHost();
        var client = await host.SignedIn();
        using var response = await client.GetAsync("/api/backup");
        Assert.Matches(Name, response.Content.Headers.ContentDisposition!.FileName!.Trim('"'));
    }
}
