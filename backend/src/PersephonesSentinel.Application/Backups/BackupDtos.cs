namespace PersephonesSentinel.Application.Backups;

public sealed record BackupArchiveInfoDto(
    string FileName,
    long SizeBytes,
    DateTimeOffset CreatedAtUtc,
    int? PhotoCount,
    string? FormatVersion,
    string DownloadUrl);

public sealed record RestoreBackupResultDto(
    string FormatVersion,
    DateTimeOffset BackupCreatedAtUtc,
    int RestoredPhotoCount,
    int VerifiedFileCount,
    DateTimeOffset RestoredAtUtc);

public sealed record CareHistoryExportRowDto(
    Guid PlantId,
    string PlantLabel,
    string? SpeciesName,
    string? LocationName,
    bool IsArchived,
    bool HasMossPole,
    Guid EventId,
    string EventType,
    string Target,
    DateTimeOffset OccurredAtUtc,
    DateTimeOffset RecordedAtUtc,
    int? WaterAmountMl,
    string? FertilizerName,
    string? DosageText,
    string? Notes,
    bool IsCancelled,
    string? CancellationReason);

public sealed record CareHistoryExportPayloadDto(
    string FormatVersion,
    DateTimeOffset ExportedAtUtc,
    int PlantCount,
    int CareEventCount,
    IReadOnlyList<CareHistoryExportRowDto> Events);
