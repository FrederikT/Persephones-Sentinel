using PersephonesSentinel.Application.Containers;
using PersephonesSentinel.Application.ManualChecks;
using PersephonesSentinel.Application.Sensors;
using PersephonesSentinel.Application.Species;
using PersephonesSentinel.Domain.Enums;

namespace PersephonesSentinel.Application.Plants;

public sealed record CreatePlantRequest(
    string? Nickname,
    string? SpeciesName,
    string? CommonName,
    string? LocationName,
    SubstrateType SubstrateType,
    string? SubstrateNotes,
    string? Notes,
    Guid? SpeciesProfileId = null,
    Guid? ContainerId = null,
    bool HasMossPole = false,
    SubstrateType? MossPoleSubstrateType = null,
    int? MossPoleCheckIntervalDays = null);

public sealed record UpdatePlantRequest(
    string? Nickname,
    string? SpeciesName,
    string? CommonName,
    string? LocationName,
    SubstrateType SubstrateType,
    string? SubstrateNotes,
    string? Notes,
    Guid? SpeciesProfileId = null,
    Guid? ContainerId = null,
    bool HasMossPole = false,
    SubstrateType? MossPoleSubstrateType = null,
    int? MossPoleCheckIntervalDays = null);

public sealed record UpdatePlantProfileOverrideRequest(
    MoisturePreference? MoisturePreferenceOverride,
    int? CheckIntervalDaysOverride,
    string? CheckMethodOverride,
    string? FertilizingGuidanceOverride,
    GrowthPhase GrowthPhaseOverride,
    string? CustomNotes,
    bool AdaptiveIntervalEnabled = true);

public sealed record RecordWateringRequest(
    DateTimeOffset? OccurredAtUtc,
    int? WaterAmountMl,
    string? Notes,
    CareTarget Target = CareTarget.Pot);

public sealed record CareEventDto(
    Guid Id,
    Guid PlantId,
    Guid? ContainerId,
    CareEventType EventType,
    string? CustomEventLabel,
    DateTimeOffset OccurredAtUtc,
    DateTimeOffset RecordedAtUtc,
    DateTimeOffset? UpdatedAtUtc,
    int? WaterAmountMl,
    Guid? FertilizerId,
    string? FertilizerName,
    string? DosageText,
    bool? RepottingPreFertilized,
    int? PreFertilizedDurationWeeks,
    SubstrateType? NewSubstrateType,
    string? Notes,
    bool IsCancelled,
    DateTimeOffset? CancelledAtUtc,
    string? CancellationReason,
    CareTarget Target = CareTarget.Pot);

public sealed record LocationHistoryEntryDto(
    Guid Id,
    string? PreviousLocationName,
    string? NewLocationName,
    DateTimeOffset ChangedAtUtc);

public sealed record PlantProfileOverrideDto(
    MoisturePreference? MoisturePreferenceOverride,
    int? CheckIntervalDaysOverride,
    string? CheckMethodOverride,
    string? FertilizingGuidanceOverride,
    GrowthPhase GrowthPhaseOverride,
    string? CustomNotes,
    DateTimeOffset UpdatedAtUtc,
    bool AdaptiveIntervalEnabled = true);

public sealed record AdaptiveIntervalInfoDto(
    int BaseIntervalDays,
    int EffectiveIntervalDays,
    bool IsEnabled,
    bool WasAdjusted,
    bool BlockedByGuardrail,
    string? Explanation);

public sealed record EffectiveProfileGuidanceDto(
    MoisturePreference MoisturePreference,
    bool IsMoisturePreferenceOverridden,
    int? CheckIntervalDays,
    bool IsCheckIntervalOverridden,
    string? RecommendedCheckMethod,
    string? FertilizingGuidance,
    string? SeasonalGrowthNotes,
    GrowthPhase GrowthPhase,
    string? ProfileDataSource,
    DateTimeOffset? ProfileSourceUpdatedAtUtc,
    string? ProfileUncertaintyNotes);

public sealed record MossPoleAssessmentDto(
    SubstrateType SubstrateType,
    int CheckIntervalDays,
    MoistureStatus MoistureStatus,
    MoistureDataSource MoistureDataSource,
    RecommendedActionType RecommendedAction,
    string DataBasisLabel,
    string RecommendationReason,
    DateTimeOffset? LastWateredAtUtc,
    int? DaysSinceLastWatering,
    DateTimeOffset? MoistureObservedAtUtc);

public sealed record PlantCareAssessmentDto(
    MoistureStatus MoistureStatus,
    MoistureDataSource MoistureDataSource,
    RecommendedActionType RecommendedAction,
    string DataBasisLabel,
    string RecommendationReason,
    DateTimeOffset? LastWateredAtUtc,
    int? DaysSinceLastWatering,
    DateTimeOffset? LastFertilizedAtUtc,
    DateTimeOffset? LastRepottedAtUtc,
    string? FertilizingStatusNote,
    SensorSuitability SubstrateSensorSuitability,
    EffectiveProfileGuidanceDto EffectiveProfile,
    ContainerConflictDto? ContainerConflict,
    SensorFreshness SensorFreshness = SensorFreshness.NoData,
    DateTimeOffset? MoistureObservedAtUtc = null,
    string? SensorDisplayName = null,
    double? LatestMoistureRawValue = null,
    string? LatestMoistureUnit = null,
    bool IsSensorCalibrated = false,
    string? SensorSuitabilityWarning = null,
    AdaptiveIntervalInfoDto? AdaptiveInterval = null,
    MossPoleAssessmentDto? MossPole = null);

public sealed record PlantSummaryDto(
    Guid Id,
    string PrimaryLabel,
    string? SecondaryLabel,
    string? Nickname,
    string? SpeciesName,
    string? CommonName,
    Guid? SpeciesProfileId,
    Guid? ContainerId,
    string? ContainerName,
    string? LocationName,
    SubstrateType SubstrateType,
    SubstrateType EffectiveSubstrateType,
    bool IsArchived,
    DateTimeOffset CreatedAtUtc,
    PlantCareAssessmentDto Assessment,
    bool HasMossPole = false,
    SubstrateType MossPoleSubstrateType = SubstrateType.SphagnumMoss,
    int? MossPoleCheckIntervalDays = null,
    Guid? PrimaryPhotoId = null,
    string? PrimaryPhotoThumbnailUrl = null);

public sealed record PlantDetailDto(
    Guid Id,
    string PrimaryLabel,
    string? SecondaryLabel,
    string? Nickname,
    string? SpeciesName,
    string? CommonName,
    Guid? SpeciesProfileId,
    SpeciesProfileDto? SpeciesProfile,
    Guid? ContainerId,
    string? ContainerName,
    string? LocationName,
    SubstrateType SubstrateType,
    SubstrateType EffectiveSubstrateType,
    string? SubstrateNotes,
    string? EffectiveSubstrateNotes,
    string? Notes,
    bool IsArchived,
    DateTimeOffset? ArchivedAtUtc,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    PlantProfileOverrideDto? ProfileOverride,
    PlantCareAssessmentDto Assessment,
    IReadOnlyList<LocationHistoryEntryDto> LocationHistory,
    IReadOnlyList<CareEventDto> CareEvents,
    IReadOnlyList<ManualCheckDto> ManualChecks,
    SensorSummaryDto? ActiveSensor,
    bool HasMossPole = false,
    SubstrateType MossPoleSubstrateType = SubstrateType.SphagnumMoss,
    int? MossPoleCheckIntervalDays = null,
    Guid? PrimaryPhotoId = null,
    string? PrimaryPhotoThumbnailUrl = null);
