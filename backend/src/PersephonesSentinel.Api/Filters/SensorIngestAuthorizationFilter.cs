using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using PersephonesSentinel.Application.Sensors;

namespace PersephonesSentinel.Api.Filters;

/// <summary>
/// Enforces fail-closed sensor ingest access control (ADR 0006) BEFORE JSON deserialization
/// and MVC model validation run.
/// </summary>
public sealed class SensorIngestAuthorizationFilter : IAuthorizationFilter
{
    public const string ApiKeyHeaderName = "X-Api-Key";

    private readonly SensorOptions _options;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<SensorIngestAuthorizationFilter> _logger;

    public SensorIngestAuthorizationFilter(
        SensorOptions options,
        IHostEnvironment environment,
        ILogger<SensorIngestAuthorizationFilter> logger)
    {
        _options = options;
        _environment = environment;
        _logger = logger;
    }

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        if (!_options.IngestEnabled)
        {
            context.Result = BuildProblem(
                "Sensor-Ingest deaktiviert",
                "Der optionale Sensor-Ingest-Endpunkt ist deaktiviert (Sentinel:Sensors:IngestEnabled=false).",
                StatusCodes.Status503ServiceUnavailable);
            return;
        }

        if (_options.AllowUnauthenticatedIngest && _environment.IsDevelopment())
        {
            return;
        }

        var configuredKey = _options.IngestApiKey?.Trim();
        if (string.IsNullOrEmpty(configuredKey) || configuredKey.Length < SensorOptions.MinApiKeyLength)
        {
            _logger.LogWarning(
                "Sensor-Ingest abgewiesen (503): Sentinel:Sensors:IngestApiKey fehlt oder ist kürzer als {MinLength} Zeichen.",
                SensorOptions.MinApiKeyLength);
            context.Result = BuildProblem(
                "Sensor-Ingest nicht sicher konfiguriert",
                $"Sensor-Ingest ist aktiviert, aber Sentinel:Sensors:IngestApiKey fehlt oder ist kürzer als {SensorOptions.MinApiKeyLength} Zeichen.",
                StatusCodes.Status503ServiceUnavailable);
            return;
        }

        if (!context.HttpContext.Request.Headers.TryGetValue(ApiKeyHeaderName, out var headerValues)
            || string.IsNullOrWhiteSpace(headerValues.ToString()))
        {
            _logger.LogWarning("Sensor-Ingest abgewiesen (401): Header '{HeaderName}' fehlt.", ApiKeyHeaderName);
            context.Result = BuildProblem(
                "Authentifizierung erforderlich",
                $"Der Header '{ApiKeyHeaderName}' fehlt.",
                StatusCodes.Status401Unauthorized);
            return;
        }

        var providedKey = headerValues.ToString().Trim();
        if (!FixedTimeHashEquals(providedKey, configuredKey))
        {
            _logger.LogWarning("Sensor-Ingest abgewiesen (403): Ungültiger API-Key.");
            context.Result = BuildProblem(
                "Ungültiger API-Key",
                "Der übermittelte Sensor-Ingest-API-Key ist ungültig.",
                StatusCodes.Status403Forbidden);
        }
    }

    private static bool FixedTimeHashEquals(string left, string right)
    {
        var leftHash = SHA256.HashData(Encoding.UTF8.GetBytes(left));
        var rightHash = SHA256.HashData(Encoding.UTF8.GetBytes(right));
        return CryptographicOperations.FixedTimeEquals(leftHash, rightHash);
    }

    private static ObjectResult BuildProblem(string title, string detail, int statusCode) =>
        new(new ProblemDetails
        {
            Title = title,
            Detail = detail,
            Status = statusCode
        })
        {
            StatusCode = statusCode
        };
}
