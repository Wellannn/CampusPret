using Microsoft.Playwright;

namespace CampusPret.E2E;

public sealed class CampusPretBrowserTests
{
    [CampusPretPlaywrightFact]
    public async Task Le_catalogue_est_joignable_depuis_la_page_d_accueil()
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(
            new BrowserTypeLaunchOptions { Headless = true }
        );
        var page = await browser.NewPageAsync();
        var baseUrl = Environment.GetEnvironmentVariable("CAMPUSPRET_BASE_URL")
            ?? throw new InvalidOperationException("CAMPUSPRET_BASE_URL est absent.");

        await page.GotoAsync(baseUrl);
        await page.GetByRole(
                AriaRole.Link,
                new PageGetByRoleOptions { Name = "Explorer le catalogue" }
            )
            .ClickAsync();
        await page.GetByRole(
                AriaRole.Heading,
                new PageGetByRoleOptions { Name = "Catalogue du campus" }
            )
            .WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
    }
}
