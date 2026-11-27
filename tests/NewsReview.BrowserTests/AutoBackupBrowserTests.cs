using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace NewsReview.BrowserTests;

/// <summary>File > Automatic Backups..., like the dialog tests in TaskList and SpendTracker.</summary>
public class AutoBackupBrowserTests : BrowserTest
{
    [Fact]
    public async Task ScheduleFolderAndBackUpNow()
    {
        var folder = host.Directory.File("auto-backups");
        var page = await NewPage();
        await page.GotoAsync(Root);
        await page.MenuAsync("File", "Automatic Backups...");
        var dialog = page.Locator("#autoBackupDialog");
        await Expect(page.Locator("#autoBackupStatus")).ToContainTextAsync("Automatic backups are off");
        await Expect(dialog.Locator(".dialog-actions button")).ToHaveTextAsync(new[] { "Back Up Now", "Cancel", "Save" });
        await Expect(page.Locator("#autoBackupDayField")).ToBeHiddenAsync();

        // Every week shows the day; an empty folder is refused with the server's reason.
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Frequency" }).ClickAsync();
        await dialog.GetByRole(AriaRole.Option, new() { Name = "Every week" }).ClickAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Day" }).ClickAsync();
        await dialog.GetByRole(AriaRole.Option, new() { Name = "Friday" }).ClickAsync();
        await page.Locator("#autoBackupEnabled").CheckAsync();
        await page.Locator("#autoBackupSave").ClickAsync();
        await Expect(page.Locator("#autoBackupError")).ToContainTextAsync("Enter the folder");

        // Back Up Now saves the settings and makes a backup straight away; Save closes the dialog.
        await page.Locator("#autoBackupFolder").FillAsync(folder);
        await page.Locator("#autoBackupKeep").FillAsync("5");
        await page.Locator("#autoBackupRun").ClickAsync();
        await Expect(page.Locator("#autoBackupStatus")).ToContainTextAsync("Last backup: newsreview-backup-");
        await Expect(page.Locator("#autoBackupStatus")).ToContainTextAsync("Next backup:");
        Assert.Single(Directory.GetFiles(folder, "newsreview-backup-*.zip"));
        await page.Locator("#autoBackupSave").ClickAsync();
        await Expect(dialog).ToBeHiddenAsync();
        await Expect(page.Locator("#statusMessage")).ToContainTextAsync("Automatic backups saved");

        await page.MenuAsync("File", "Automatic Backups...");
        await Expect(dialog.GetByRole(AriaRole.Button, new() { Name = "Day" })).ToContainTextAsync("Friday");
        await Expect(page.Locator("#autoBackupFolder")).ToHaveValueAsync(folder);
        await page.SetViewportSizeAsync(390, 760);
        Assert.Equal(390, await page.EvaluateAsync<int>("document.documentElement.scrollWidth"));
        await page.Locator("#autoBackupCancel").ClickAsync();
        await Expect(dialog).ToBeHiddenAsync();
        AssertNoErrors();
    }
}
