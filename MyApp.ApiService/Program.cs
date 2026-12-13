using System.Text.Json.Serialization;
using CampusPret.ApiService.Endpoints;
using CampusPret.ApiService.Realtime;
using CampusPret.ApiService.Services;
using CampusPret.Contracts;
using CampusPret.Persistence;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddSignalR();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter())
);

builder.Services.AddDbContext<CampusPretDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("campuspret")
            ?? throw new InvalidOperationException("Connexion 'campuspret' absente.")
    )
);

builder.Services.AddScoped<IValidator<CreateLoanRequest>, CreateLoanValidator>();
builder.Services.AddScoped<IValidator<CreateEquipmentRequest>, CreateEquipmentValidator>();
builder.Services.AddScoped<IValidator<UpdateEquipmentRequest>, UpdateEquipmentValidator>();
builder.Services.AddScoped<IValidator<CreateLocationRequest>, CreateLocationValidator>();
builder.Services.AddScoped<IValidator<UpdateLocationRequest>, UpdateLocationValidator>();
builder.Services.AddScoped<IValidator<CreateAccountRequest>, CreateAccountValidator>();
builder.Services.AddScoped<IValidator<UpdateAccountRequest>, UpdateAccountValidator>();
builder.Services.AddScoped<IEquipmentService, EquipmentService>();
builder.Services.AddScoped<ILoanService, LoanService>();
builder.Services.AddSingleton<IInventoryNotifier, SignalRInventoryNotifier>();
builder.Services.AddHttpClient("KeycloakAdmin");
builder.Services.AddSingleton<IAccountManagementService, KeycloakAccountManagementService>();

builder
    .Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = builder.Configuration["Authentication:Authority"]
            ?? throw new InvalidOperationException("Authority absente.");
        options.Audience = builder.Configuration["Authentication:Audience"]
            ?? throw new InvalidOperationException("Audience absente.");
        options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            NameClaimType = "preferred_username",
            RoleClaimType = "role",
        };
        if (builder.Environment.IsDevelopment())
        {
            options.Events = new JwtBearerEvents
            {
                OnAuthenticationFailed = context =>
                {
                    var logger = context
                        .HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
                        .CreateLogger("CampusPret.ApiAuthentication");
                    logger.LogWarning(
                        "Bearer token validation failed: {ErrorType}: {ErrorMessage}",
                        context.Exception.GetType().Name,
                        context.Exception.Message
                    );
                    return Task.CompletedTask;
                },
                OnChallenge = context =>
                {
                    var logger = context
                        .HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
                        .CreateLogger("CampusPret.ApiAuthentication");
                    logger.LogWarning(
                        "Bearer challenge at {Path}; authorization header present: {HasAuthorizationHeader}; failure type: {FailureType}",
                        context.Request.Path,
                        context.Request.Headers.Authorization.Count > 0,
                        context.AuthenticateFailure?.GetType().Name ?? "none"
                    );
                    return Task.CompletedTask;
                },
            };
        }
    });

builder
    .Services.AddAuthorizationBuilder()
    .AddPolicy("Student", policy => policy.RequireAuthenticatedUser().RequireRole("user"))
    .AddPolicy("Staff", policy => policy.RequireAuthenticatedUser().RequireRole("admin"));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<CampusPretDbContext>();
    await CampusPretSeeder.SeedAsync(db, CancellationToken.None);
    app.MapOpenApi();
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();

app.MapEquipmentEndpoints();
app.MapAccountEndpoints();
app.MapLoanEndpoints();
app.MapHub<InventoryHub>("/hubs/inventory");
app.MapDefaultEndpoints();
app.Run();

public partial class Program { }
