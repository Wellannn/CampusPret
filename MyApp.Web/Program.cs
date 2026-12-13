using System.Globalization;
using CampusPret.Contracts;
using CampusPret.Web;
using CampusPret.Web.Authentication;
using CampusPret.Web.Components;
using FluentValidation;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.IdentityModel.Tokens;
using MudBlazor.Services;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services.AddProblemDetails();
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddMudServices();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<ITicketStore, InMemoryTicketStore>();
builder.Services.AddScoped<IValidator<CreateLoanRequest>, CreateLoanValidator>();
builder.Services.AddHttpClient<CampusPretClient>(client =>
    client.BaseAddress = new Uri("https+http://apiservice")
);
builder.Services.AddScoped<IValidator<CreateEquipmentRequest>, CreateEquipmentValidator>();
builder.Services.AddScoped<IValidator<UpdateEquipmentRequest>, UpdateEquipmentValidator>();
builder.Services.AddScoped<IValidator<CreateLocationRequest>, CreateLocationValidator>();
builder.Services.AddScoped<IValidator<UpdateLocationRequest>, UpdateLocationValidator>();
builder.Services.AddScoped<IValidator<CreateAccountRequest>, CreateAccountValidator>();
builder.Services.AddScoped<IValidator<UpdateAccountRequest>, UpdateAccountValidator>();

builder.Services.AddHttpContextAccessor();
builder.Services.AddCascadingAuthenticationState();
builder
    .Services.AddAuthorizationBuilder()
    .AddPolicy("Student", policy => policy.RequireAuthenticatedUser().RequireRole("user"))
    .AddPolicy("Staff", policy => policy.RequireAuthenticatedUser().RequireRole("admin"));

builder
    .Services.AddAuthentication(options =>
    {
        options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = "oidc";
    })
    .AddCookie(options =>
    {
        options.SlidingExpiration = false;
        options.AccessDeniedPath = "/access-denied";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    })
    .AddOpenIdConnect("oidc", options =>
    {
        options.Authority = builder.Configuration["Authentication:Authority"]
            ?? throw new InvalidOperationException("Authority absente.");
        options.ClientId = builder.Configuration["Authentication:ClientId"]
            ?? throw new InvalidOperationException("ClientId absent.");
        options.ClientSecret = builder.Configuration["Authentication:ClientSecret"]
            ?? throw new InvalidOperationException("ClientSecret absent.");
        options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
        options.ResponseType = "code";
        options.UsePkce = true;
        options.SaveTokens = true;
        options.MapInboundClaims = false;
        options.CallbackPath = "/signin-oidc";
        options.SignedOutCallbackPath = "/signout-callback-oidc";
        options.Scope.Clear();
        options.Scope.Add("openid");
        options.Scope.Add("campuspret-api");
        options.TokenValidationParameters = new TokenValidationParameters
        {
            NameClaimType = "preferred_username",
            RoleClaimType = "role",
        };
        options.Events.OnTicketReceived = context =>
        {
            var properties = context.Properties
                ?? throw new InvalidOperationException("Ticket d'authentification absent.");
            var expiration = properties.GetTokenValue("expires_at");
            if (
                !DateTimeOffset.TryParse(
                    expiration,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind,
                    out var expiresAt
                )
            )
                throw new InvalidOperationException("Expiration du jeton absente ou invalide.");

            properties.ExpiresUtc = expiresAt;
            properties.AllowRefresh = false;
            return Task.CompletedTask;
        };
    });
builder
    .Services.AddOptions<CookieAuthenticationOptions>(
        CookieAuthenticationDefaults.AuthenticationScheme
    )
    .Configure<ITicketStore>((options, ticketStore) => options.SessionStore = ticketStore);

var app = builder.Build();
app.UseExceptionHandler();
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();
app.MapStaticAssets();
app.MapGet("/login", () =>
        Results.Challenge(new AuthenticationProperties { RedirectUri = "/mes-prets" }, ["oidc"])
    )
    .AllowAnonymous();
app.MapPost("/logout", async Task<IResult> (HttpContext context, IAntiforgery antiforgery) =>
    {
        try
        {
            await antiforgery.ValidateRequestAsync(context);
        }
        catch (AntiforgeryValidationException)
        {
            return TypedResults.BadRequest();
        }

        await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        await context.SignOutAsync(
            "oidc",
            new AuthenticationProperties { RedirectUri = "/catalogue" }
        );
        return Results.Empty;
    })
    .RequireAuthorization();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.MapDefaultEndpoints();
app.Run();

public partial class Program { }
