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
