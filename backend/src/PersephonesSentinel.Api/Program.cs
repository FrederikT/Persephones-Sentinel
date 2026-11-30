using System.Text.Json.Serialization;
using Microsoft.AspNetCore.HttpOverrides;
using PersephonesSentinel.Api.Background;
using PersephonesSentinel.Api.Filters;
using PersephonesSentinel.Api.Middleware;
using PersephonesSentinel.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();
builder.Services.AddScoped<SensorIngestAuthorizationFilter>();
builder.Services.AddHostedService<NotificationSchedulerService>();

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
    });

builder.Services.AddOpenApi();
builder.Services.AddSentinelInfrastructure(builder.Configuration);

var allowedOrigins = builder.Configuration
    .GetSection("Sentinel:Cors:AllowedOrigins")
    .Get<string[]>() ?? ["http://localhost:4200", "http://localhost:8080"];

builder.Services.AddCors(options =>
{
    options.AddPolicy("SentinelDefault", policy =>
    {
        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
});

var app = builder.Build();

var authMode = app.Configuration["Sentinel:Security:AuthMode"] ?? "LocalTrusted";
if (!string.Equals(authMode, "LocalTrusted", StringComparison.OrdinalIgnoreCase))
{
    throw new InvalidOperationException(
        $"Nicht unterstützter Sicherheitsmodus Sentinel:Security:AuthMode='{authMode}'. " +
        "Bis zur Authentifizierungs-Implementierung in Meilenstein 7 ist ausschließlich 'LocalTrusted' (für lokales LAN/Entwicklung) zulässig.");
}

app.Logger.LogWarning(
    "Persephone's Sentinel läuft im Modus AuthMode=LocalTrusted (nur für vertrauenswürdiges lokales LAN / Entwicklung).");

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
