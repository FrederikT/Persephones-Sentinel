namespace PersephonesSentinel.Application.Sensors;

public sealed class SensorOptions
{
    public const string SectionName = "Sentinel:Sensors";
    public const int MinApiKeyLength = 16;

    /// <summary>
    /// Enables the optional HTTP JSON sensor ingest endpoint (POST /api/v1/sensors/readings).
    /// Defaults to false so sensorless installations remain completely self-contained.
    /// </summary>
    public bool IngestEnabled { get; set; }

    /// <summary>
    /// Shared secret required in the X-Api-Key header when IngestEnabled is true.
    /// Must be at least 16 characters. Never commit real keys to source control.
    /// </summary>
    public string? IngestApiKey { get; set; }

    /// <summary>
    /// Explicitly opts into unauthenticated sensor ingest ONLY when ASPNETCORE_ENVIRONMENT=Development.
    /// Ignored in Production/Staging (fail-closed).
    /// </summary>
    public bool AllowUnauthenticatedIngest { get; set; }

    /// <summary>
    /// Retention period in days for raw sensor measurements (0 = unlimited).
    /// Always preserves the latest measurement per sensor, plus all manual checks and care history.
    /// </summary>
    public int RetentionDays { get; set; } = 365;
}
