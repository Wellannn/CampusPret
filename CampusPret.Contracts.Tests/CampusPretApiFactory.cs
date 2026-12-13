using System.Security.Claims;
using System.Text.Encodings.Web;
using CampusPret.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusPret.Contracts.Tests;

public sealed class CampusPretApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration(
            (_, configuration) =>
                configuration.AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:campuspret"] =
                            "Server=localhost;Database=CampusPretTests",
                        ["Authentication:Authority"] =
                            "https://identity.invalid/realms/campus-pret",
                        ["Authentication:Audience"] = "campuspret-api",
                    }
                )
        );

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IDbContextOptionsConfiguration<CampusPretDbContext>>();
            services.RemoveAll<DbContextOptions<CampusPretDbContext>>();
            services.RemoveAll<CampusPretDbContext>();
            var databaseName = $"CampusPret-{Guid.NewGuid()}";
            services.AddDbContext<CampusPretDbContext>(options =>
                options.UseInMemoryDatabase(databaseName)
            );

            services
                .AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = TestAuthenticationHandler.SchemeName;
                    options.DefaultChallengeScheme = TestAuthenticationHandler.SchemeName;
                    options.DefaultScheme = TestAuthenticationHandler.SchemeName;
                })
                .AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>(
                    TestAuthenticationHandler.SchemeName,
                    _ => { }
                );
        });
    }

    public async Task SeedAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CampusPretDbContext>();
        await db.Database.EnsureDeletedAsync();
        await db.Database.EnsureCreatedAsync();

        var category = new Category { Name = "Électronique" };
        var location = new Location { Name = "Bibliothèque" };
        var borrower = new UserProfile
        {
            Subject = "student-1",
            DisplayName = "Étudiante",
            Email = "student@example.test",
        };
        db.AddRange(category, location, borrower);
        db.Equipment.Add(
            new Equipment
            {
                Name = "Adaptateur",
                Description = "Adaptateur de test.",
                Category = category,
                Location = location,
            }
        );
        await db.SaveChangesAsync();
    }
}

public sealed class TestAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder
) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "CampusPretTest";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("X-Test-Role", out var role))
            return Task.FromResult(AuthenticateResult.NoResult());

        var subject = Request.Headers["X-Test-Subject"].FirstOrDefault() ?? "student-1";
        var claims = new List<Claim>
        {
            new Claim("preferred_username", subject),
            new Claim("email", $"{subject}@example.test"),
            new Claim("role", role.ToString()),
        };
        if (!Request.Headers.ContainsKey("X-Test-Omit-Sub"))
            claims.Add(new Claim("sub", subject));
        var identity = new ClaimsIdentity(claims, SchemeName, ClaimTypes.Name, "role");
        var principal = new ClaimsPrincipal(identity);
        return Task.FromResult(
            AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName))
        );
    }
}
