namespace PersephonesSentinel.Domain.Enums;

public enum SubstrateType
{
    Unknown = 0,
    UniversalPottingMix = 1,
    AroidMix = 2,
    OrchidBark = 3,
    CactusSucculentMix = 4,
    SphagnumMoss = 5,
    ExpandedClayLeca = 6,
    MineralSubstrate = 7,
    Other = 8
}

public enum MoistureStatus
{
    Unknown = 0,
    Dry = 1,
    SlightlyMoist = 2,
    Optimal = 3,
    Moist = 4,
    TooWet = 5
}

public enum MoistureDataSource
{
    None = 0,
    ManualCheck = 1,
    Sensor = 2
}

public enum RecommendedActionType
{
    None = 0,
    CheckMoisture = 1,
    Water = 2,
    HoldWatering = 3
}

public enum CareEventType
{
    Watering = 1,
    Fertilizing = 2,
    Repotting = 3,
    Pruning = 4,
    ManualCheck = 5,
    Note = 6
}

public enum SensorSuitability
{
    Unknown = 0,
    Suitable = 1,
    Limited = 2,
    NotRecommended = 3
}

public enum MoisturePreference
{
    Unknown = 0,
    DryBetweenWaterings = 1,
    LightlyMoist = 2,
    ConsistentlyMoist = 3
}

public enum GrowthPhase
{
    Unknown = 0,
    ActiveGrowth = 1,
    Dormant = 2
}

public enum FertilizerType
{
    Liquid = 1,
    SlowRelease = 2,
    Organic = 3,
    Foliar = 4,
    Other = 5
}

public enum SensorKind
{
    Unknown = 0,
    CapacitiveSoilMoisture = 1,
    ResistiveSoilMoisture = 2,
    MultiSensor = 3,
    Other = 4
}

public enum SensorAvailability
{
    Unknown = 0,
    Online = 1,
    Offline = 2
}

public enum SensorFreshness
{
    NoData = 0,
    Current = 1,
    Stale = 2,
    Unreachable = 3
}

public enum MeasurementValueKind
{
    Raw = 0,
    Calibrated = 1,
    Physical = 2
}

public enum MeasurementQuality
{
    Valid = 0,
    Suspect = 1,
    OutOfRange = 2
}

public enum TaskPriority
{
    Info = 1,
    Check = 2,
    CareRecommended = 3,
    Critical = 4
}

public enum CareTaskCategory
{
    CheckMoisture = 1,
    Water = 2,
    HoldWateringWarning = 3,
    FertilizeCheck = 4,
    ContainerConflict = 5,
    SensorAlert = 6,
    CheckMossPole = 7,
    WaterMossPole = 8,
    HoldMossPoleWateringWarning = 9
}

public enum CareTarget
{
    Pot = 0,
    MossPole = 1
}

public enum NotificationType
{
    DailySummary = 1,
    CriticalAlert = 2
}
