using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using PersephonesSentinel.Api.Background;
using PersephonesSentinel.Api.Filters;
using PersephonesSentinel.Api.Middleware;
using PersephonesSentinel.Application.Abstractions;
using PersephonesSentinel.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();
builder.Services.AddScoped<SensorIngestAuthorizationFilter>();
builder.Services.AddHostedService<NotificationSchedulerService>();
builder.Services.AddHostedService<BackupSchedulerService>();

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
    });

builder.Services.AddOpenApi();
builder.Services.AddSentinelInfrastructure(builder.Configuration);

var securitySection = builder.Configuration.GetSection(SecurityOptions.SectionName);
var configuredAuthMode = (securitySection["AuthMode"] ?? "LocalTrusted").Trim();
var requireHttpsCookie = !bool.TryParse(securitySection["RequireHttpsCookie"], out var parsedHttps) || parsedHttps;
var sessionHours = int.TryParse(securitySection["SessionHours"], out var parsedHours)
    ? Math.Clamp(parsedHours, 1, 720)
    : SecurityOptions.DefaultSessionHours;

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "ps_session";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = (!builder.Environment.IsDevelopment() && requireHttpsCookie)
            ? CookieSecurePolicy.Always
            : CookieSecurePolicy.SameAsRequest;
        options.ExpireTimeSpan = TimeSpan.FromHours(sessionHours);
        options.SlidingExpiration = true;
        options.Events = new CookieAuthenticationEvents
        {
            OnRedirectToLogin = ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            },
            OnRedirectToAccessDenied = ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization();

var allowedOrigins = builder.Configuration
    .GetSection("Sentinel:Cors:AllowedOrigins")
    .Get<string[]>() ?? ["http://localhost:4200", "http://localhost:8080"];

builder.Services.AddCors(options =>
{
    options.AddPolicy("SentinelDefault", policy =>
    {
        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
});

var app = builder.Build();

var isLocalTrusted = string.Equals(configuredAuthMode, "LocalTrusted", StringComparison.OrdinalIgnoreCase);
var isAuthRequired = string.Equals(configuredAuthMode, "Required", StringComparison.OrdinalIgnoreCase);
if (!isLocalTrusted && !isAuthRequired)
{
    throw new InvalidOperationException(
        $"Nicht unterstützter Sicherheitsmodus Sentinel:Security:AuthMode='{configuredAuthMode}'. " +
        "Zulässig sind ausschließlich 'Required' (empfohlen für Produktion/Fernzugriff) oder 'LocalTrusted' (nur lokales LAN/Entwicklung).");
}

if (isLocalTrusted)
{
    app.Logger.LogWarning(
        "Persephone's Sentinel läuft im Modus AuthMode=LocalTrusted (nur für vertrauenswürdiges lokales LAN / Entwicklung).");
}
else
{
    app.Logger.LogInformation(
        "Persephone's Sentinel läuft im Modus AuthMode=Required (Cookie-Authentifizierung für alle API-Endpunkte aktiv).");
}

var ingestEnabled = app.Configuration.GetValue("Sentinel:Sensors:IngestEnabled", false);
var allowUnauthIngest = app.Configuration.GetValue("Sentinel:Sensors:AllowUnauthenticatedIngest", false);
if (ingestEnabled && allowUnauthIngest)
{
    if (app.Environment.IsDevelopment())
    {
        app.Logger.LogWarning(
            "WARNUNG: Sentinel:Sensors:AllowUnauthenticatedIngest=true ist im Development-Modus aktiv. Niemals in Produktion verwenden!");
    }
    else
    {
        app.Logger.LogError(
            "Sentinel:Sensors:AllowUnauthenticatedIngest=true wird außerhalb von Development ignoriert (fail-closed). Es ist ein gültiger IngestApiKey erforderlich.");
    }
}

var applyMigrations = app.Configuration.GetValue("Sentinel:Database:ApplyMigrationsOnStartup", true);
await DependencyInjection.InitializeDatabaseAsync(app.Services, applyMigrations);

app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseCors("SentinelDefault");
app.UseAuthentication();
app.UseAuthorization();

if (isAuthRequired)
{
    app.Use(async (context, next) =>
    {
        var path = context.Request.Path;
        if (path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase))
        {
            var isAnonymousApiPath =
                path.Equals("/api/v1/auth/status", StringComparison.OrdinalIgnoreCase)
                || path.Equals("/api/v1/auth/setup", StringComparison.OrdinalIgnoreCase)
                || path.Equals("/api/v1/auth/login", StringComparison.OrdinalIgnoreCase)
                || path.Equals("/api/v1/auth/logout", StringComparison.OrdinalIgnoreCase)
                || path.Equals("/api/v1/sensors/readings", StringComparison.OrdinalIgnoreCase);

            if (!isAnonymousApiPath && context.User.Identity?.IsAuthenticated != true)
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                context.Response.ContentType = "application/problem+json";
                await context.Response.WriteAsJsonAsync(new ProblemDetails
                {
                    Title = "Authentifizierung erforderlich",
                    Detail = "Für diesen Endpunkt ist im Modus AuthMode=Required eine gültige Anmeldung erforderlich.",
                    Status = StatusCodes.Status401Unauthorized
                });
                return;
            }
        }

        await next();
    });
}

var openApiEnabled = app.Environment.IsDevelopment()
    || app.Configuration.GetValue("Sentinel:OpenApi:Enabled", false);
if (openApiEnabled)
{
    app.MapOpenApi();
}

app.MapGet("/health", () => Results.Ok(new
{
    status = "ok",
    service = "persephones-sentinel-api",
    utc = DateTimeOffset.UtcNow
}));

app.MapControllers();

app.Run();

public partial class Program;
