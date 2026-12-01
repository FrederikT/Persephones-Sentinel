using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using PersephonesSentinel.Domain.Entities;

namespace PersephonesSentinel.Infrastructure.Persistence;

public sealed class SentinelDbContext : DbContext
{
    public SentinelDbContext(DbContextOptions<SentinelDbContext> options) : base(options)
    {
    }

    public DbSet<Plant> Plants => Set<Plant>();
    public DbSet<CareEvent> CareEvents => Set<CareEvent>();
    public DbSet<SpeciesProfile> SpeciesProfiles => Set<SpeciesProfile>();
    public DbSet<PlantProfileOverride> PlantProfileOverrides => Set<PlantProfileOverride>();
    public DbSet<LocationHistoryEntry> LocationHistory => Set<LocationHistoryEntry>();
    public DbSet<PlantContainer> Containers => Set<PlantContainer>();
    public DbSet<Fertilizer> Fertilizers => Set<Fertilizer>();
    public DbSet<ManualCheck> ManualChecks => Set<ManualCheck>();
    public DbSet<Sensor> Sensors => Set<Sensor>();
    public DbSet<SensorAssignment> SensorAssignments => Set<SensorAssignment>();
    public DbSet<SensorCalibration> SensorCalibrations => Set<SensorCalibration>();
    public DbSet<Measurement> Measurements => Set<Measurement>();
    public DbSet<CareTaskSnooze> CareTaskSnoozes => Set<CareTaskSnooze>();
    public DbSet<NotificationPreference> NotificationPreferences => Set<NotificationPreference>();
    public DbSet<NotificationRecord> NotificationRecords => Set<NotificationRecord>();
    public DbSet<PlantPhoto> PlantPhotos => Set<PlantPhoto>();
    public DbSet<UserAccount> UserAccounts => Set<UserAccount>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var utcConverter = new ValueConverter<DateTimeOffset, string>(
            v => v.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
            v => DateTimeOffset.Parse(v, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind));

        var nullableUtcConverter = new ValueConverter<DateTimeOffset?, string?>(
            v => v.HasValue ? v.Value.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture) : null,
            v => string.IsNullOrEmpty(v)
                ? null
                : DateTimeOffset.Parse(v, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind));

        modelBuilder.Entity<SpeciesProfile>(entity =>
        {
            entity.ToTable("SpeciesProfiles");
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Id).ValueGeneratedNever();

            entity.Property(s => s.BotanicalName).HasMaxLength(SpeciesProfile.MaxNameLength).UseCollation("NOCASE").IsRequired();
            entity.Property(s => s.CommonNameDe).HasMaxLength(SpeciesProfile.MaxNameLength);
            entity.Property(s => s.MoisturePreference).HasConversion<string>().HasMaxLength(40).IsRequired();
            entity.Property(s => s.RecommendedCheckMethod).HasMaxLength(SpeciesProfile.MaxTextLength);
            entity.Property(s => s.PreferredSubstrateType).HasConversion<string>().HasMaxLength(40);
            entity.Property(s => s.FertilizingGuidance).HasMaxLength(SpeciesProfile.MaxTextLength);
            entity.Property(s => s.SeasonalGrowthNotes).HasMaxLength(SpeciesProfile.MaxTextLength);
            entity.Property(s => s.DataSource).HasMaxLength(SpeciesProfile.MaxSourceLength).IsRequired();
            entity.Property(s => s.SourceUpdatedAtUtc).HasConversion(nullableUtcConverter).HasMaxLength(40);
            entity.Property(s => s.UncertaintyNotes).HasMaxLength(SpeciesProfile.MaxTextLength);
            entity.Property(s => s.CreatedAtUtc).HasConversion(utcConverter).HasMaxLength(40).IsRequired();
            entity.Property(s => s.UpdatedAtUtc).HasConversion(utcConverter).HasMaxLength(40).IsRequired();

            entity.HasIndex(s => s.BotanicalName).IsUnique();
            entity.HasIndex(s => s.CommonNameDe);
        });

        modelBuilder.Entity<PlantContainer>(entity =>
        {
            entity.ToTable("Containers");
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Id).ValueGeneratedNever();

            entity.Property(c => c.Name).HasMaxLength(PlantContainer.MaxNameLength).IsRequired();
            entity.Property(c => c.LocationName).HasMaxLength(PlantContainer.MaxLocationLength);
            entity.Property(c => c.SubstrateType).HasConversion<string>().HasMaxLength(40).IsRequired();
            entity.Property(c => c.SubstrateNotes).HasMaxLength(PlantContainer.MaxNotesLength);
            entity.Property(c => c.Notes).HasMaxLength(PlantContainer.MaxNotesLength);
            entity.Property(c => c.CreatedAtUtc).HasConversion(utcConverter).HasMaxLength(40).IsRequired();
            entity.Property(c => c.UpdatedAtUtc).HasConversion(utcConverter).HasMaxLength(40).IsRequired();

            entity.HasMany(c => c.Plants)
                .WithOne(p => p.Container)
                .HasForeignKey(p => p.ContainerId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.Navigation(c => c.Plants)
                .UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<Fertilizer>(entity =>
        {
            entity.ToTable("Fertilizers");
            entity.HasKey(f => f.Id);
            entity.Property(f => f.Id).ValueGeneratedNever();

            entity.Property(f => f.Name).HasMaxLength(Fertilizer.MaxNameLength).IsRequired();
            entity.Property(f => f.Type).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(f => f.NpkRatio).HasMaxLength(Fertilizer.MaxNpkLength);
            entity.Property(f => f.DosageGuidance).HasMaxLength(Fertilizer.MaxDosageLength);
            entity.Property(f => f.Notes).HasMaxLength(Fertilizer.MaxNotesLength);
            entity.Property(f => f.CreatedAtUtc).HasConversion(utcConverter).HasMaxLength(40).IsRequired();
            entity.Property(f => f.UpdatedAtUtc).HasConversion(utcConverter).HasMaxLength(40).IsRequired();

            entity.HasIndex(f => f.Name);
        });

        modelBuilder.Entity<Plant>(entity =>
        {
            entity.ToTable("Plants");
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Id).ValueGeneratedNever();

            entity.Property(p => p.Nickname).HasMaxLength(Plant.MaxNameLength);
            entity.Property(p => p.SpeciesName).HasMaxLength(Plant.MaxNameLength);
            entity.Property(p => p.CommonName).HasMaxLength(Plant.MaxNameLength);
            entity.Property(p => p.LocationName).HasMaxLength(Plant.MaxLocationLength);
            entity.Property(p => p.SubstrateType).HasConversion<string>().HasMaxLength(40);
            entity.Property(p => p.SubstrateNotes).HasMaxLength(Plant.MaxNotesLength);
            entity.Property(p => p.HasMossPole).HasDefaultValue(false).IsRequired();
            entity.Property(p => p.MossPoleSubstrateType).HasConversion<string>().HasMaxLength(40).HasDefaultValue(Domain.Enums.SubstrateType.SphagnumMoss).IsRequired();
            entity.Property(p => p.MossPoleCheckIntervalDays);
            entity.Property(p => p.Notes).HasMaxLength(Plant.MaxNotesLength);
            entity.Property(p => p.IsArchived).IsRequired();
            entity.Property(p => p.ArchivedAtUtc).HasConversion(nullableUtcConverter).HasMaxLength(40);
            entity.Property(p => p.CreatedAtUtc).HasConversion(utcConverter).HasMaxLength(40).IsRequired();
            entity.Property(p => p.UpdatedAtUtc).HasConversion(utcConverter).HasMaxLength(40).IsRequired();

            entity.HasIndex(p => p.IsArchived);
            entity.HasIndex(p => p.LocationName);
            entity.HasIndex(p => p.SpeciesProfileId);
            entity.HasIndex(p => p.ContainerId);

            entity.HasOne(p => p.SpeciesProfile)
                .WithMany()
                .HasForeignKey(p => p.SpeciesProfileId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(p => p.ProfileOverride)
                .WithOne(o => o.Plant)
                .HasForeignKey<PlantProfileOverride>(o => o.PlantId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(p => p.CareEvents)
                .WithOne(e => e.Plant)
                .HasForeignKey(e => e.PlantId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(p => p.LocationHistory)
                .WithOne(h => h.Plant)
                .HasForeignKey(h => h.PlantId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.Navigation(p => p.CareEvents)
                .UsePropertyAccessMode(PropertyAccessMode.Field);

            entity.Navigation(p => p.LocationHistory)
                .UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<PlantProfileOverride>(entity =>
        {
            entity.ToTable("PlantProfileOverrides");
            entity.HasKey(o => o.Id);
            entity.Property(o => o.Id).ValueGeneratedNever();

            entity.Property(o => o.MoisturePreferenceOverride).HasConversion<string>().HasMaxLength(40);
            entity.Property(o => o.CheckMethodOverride).HasMaxLength(PlantProfileOverride.MaxTextLength);
            entity.Property(o => o.FertilizingGuidanceOverride).HasMaxLength(PlantProfileOverride.MaxTextLength);
            entity.Property(o => o.GrowthPhaseOverride).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(o => o.AdaptiveIntervalEnabled).HasDefaultValue(true).IsRequired();
            entity.Property(o => o.CustomNotes).HasMaxLength(PlantProfileOverride.MaxTextLength);
            entity.Property(o => o.UpdatedAtUtc).HasConversion(utcConverter).HasMaxLength(40).IsRequired();

            entity.HasIndex(o => o.PlantId).IsUnique();
        });

        modelBuilder.Entity<LocationHistoryEntry>(entity =>
        {
            entity.ToTable("LocationHistory");
            entity.HasKey(h => h.Id);
            entity.Property(h => h.Id).ValueGeneratedNever();

            entity.Property(h => h.PreviousLocationName).HasMaxLength(Plant.MaxLocationLength);
            entity.Property(h => h.NewLocationName).HasMaxLength(Plant.MaxLocationLength);
            entity.Property(h => h.ChangedAtUtc).HasConversion(utcConverter).HasMaxLength(40).IsRequired();

            entity.HasIndex(h => new { h.PlantId, h.ChangedAtUtc });
        });

        modelBuilder.Entity<CareEvent>(entity =>
        {
            entity.ToTable("CareEvents");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();

            entity.Property(e => e.Target).HasConversion<string>().HasMaxLength(20).HasDefaultValue(Domain.Enums.CareTarget.Pot).IsRequired();
            entity.Property(e => e.EventType).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(e => e.CustomEventLabel).HasMaxLength(CareEvent.MaxCustomLabelLength);
            entity.Property(e => e.OccurredAtUtc).HasConversion(utcConverter).HasMaxLength(40).IsRequired();
            entity.Property(e => e.RecordedAtUtc).HasConversion(utcConverter).HasMaxLength(40).IsRequired();
            entity.Property(e => e.UpdatedAtUtc).HasConversion(nullableUtcConverter).HasMaxLength(40);
            entity.Property(e => e.WaterAmountMl);
            entity.Property(e => e.DosageText).HasMaxLength(CareEvent.MaxDosageTextLength);
            entity.Property(e => e.RepottingPreFertilized);
            entity.Property(e => e.PreFertilizedDurationWeeks);
            entity.Property(e => e.NewSubstrateType).HasConversion<string>().HasMaxLength(40);
            entity.Property(e => e.Notes).HasMaxLength(CareEvent.MaxNotesLength);
            entity.Property(e => e.IsCancelled).IsRequired();
            entity.Property(e => e.CancelledAtUtc).HasConversion(nullableUtcConverter).HasMaxLength(40);
            entity.Property(e => e.CancellationReason).HasMaxLength(CareEvent.MaxCancellationReasonLength);

            entity.HasOne(e => e.Fertilizer)
                .WithMany()
                .HasForeignKey(e => e.FertilizerId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(e => new { e.PlantId, e.OccurredAtUtc });
            entity.HasIndex(e => e.FertilizerId);
            entity.HasIndex(e => e.ContainerId);
        });

        modelBuilder.Entity<ManualCheck>(entity =>
        {
            entity.ToTable("ManualChecks");
            entity.HasKey(m => m.Id);
            entity.Property(m => m.Id).ValueGeneratedNever();

            entity.Property(m => m.Target).HasConversion<string>().HasMaxLength(20).HasDefaultValue(Domain.Enums.CareTarget.Pot).IsRequired();
            entity.Property(m => m.ObservedAtUtc).HasConversion(utcConverter).HasMaxLength(40).IsRequired();
            entity.Property(m => m.RecordedAtUtc).HasConversion(utcConverter).HasMaxLength(40).IsRequired();
            entity.Property(m => m.CheckMethod).HasMaxLength(ManualCheck.MaxCheckMethodLength);
            entity.Property(m => m.MoistureStatus).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(m => m.Notes).HasMaxLength(ManualCheck.MaxNotesLength);

            entity.HasOne<Plant>()
                .WithMany()
                .HasForeignKey(m => m.PlantId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne<PlantContainer>()
                .WithMany()
                .HasForeignKey(m => m.ContainerId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(m => new { m.PlantId, m.ObservedAtUtc });
            entity.HasIndex(m => new { m.ContainerId, m.ObservedAtUtc });
        });

        modelBuilder.Entity<Sensor>(entity =>
        {
            entity.ToTable("Sensors");
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Id).ValueGeneratedNever();

            entity.Property(s => s.SourceSystem).HasMaxLength(Sensor.MaxSourceSystemLength).UseCollation("NOCASE").IsRequired();
            entity.Property(s => s.ExternalDeviceId).HasMaxLength(Sensor.MaxExternalDeviceIdLength).UseCollation("NOCASE").IsRequired();
            entity.Property(s => s.DisplayName).HasMaxLength(Sensor.MaxDisplayNameLength).IsRequired();
            entity.Property(s => s.SensorKind).HasConversion<string>().HasMaxLength(40).IsRequired();
            entity.Property(s => s.StaleAfterMinutes).IsRequired();
            entity.Property(s => s.Availability).HasConversion<string>().HasMaxLength(24).IsRequired();
            entity.Property(s => s.LastSeenAtUtc).HasConversion(nullableUtcConverter).HasMaxLength(40);
            entity.Property(s => s.IsActive).IsRequired();
            entity.Property(s => s.CreatedAtUtc).HasConversion(utcConverter).HasMaxLength(40).IsRequired();
            entity.Property(s => s.UpdatedAtUtc).HasConversion(utcConverter).HasMaxLength(40).IsRequired();

            entity.HasIndex(s => new { s.SourceSystem, s.ExternalDeviceId }).IsUnique();
            entity.HasIndex(s => s.IsActive);

            entity.HasMany(s => s.Assignments)
                .WithOne(a => a.Sensor)
                .HasForeignKey(a => a.SensorId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(s => s.Calibrations)
                .WithOne(c => c.Sensor)
                .HasForeignKey(c => c.SensorId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(s => s.Measurements)
                .WithOne(m => m.Sensor)
                .HasForeignKey(m => m.SensorId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.Navigation(s => s.Assignments).UsePropertyAccessMode(PropertyAccessMode.Field);
            entity.Navigation(s => s.Calibrations).UsePropertyAccessMode(PropertyAccessMode.Field);
            entity.Navigation(s => s.Measurements).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<SensorAssignment>(entity =>
        {
            entity.ToTable("SensorAssignments");
            entity.HasKey(a => a.Id);
            entity.Property(a => a.Id).ValueGeneratedNever();

            entity.Property(a => a.AssignedFromUtc).HasConversion(utcConverter).HasMaxLength(40).IsRequired();
            entity.Property(a => a.AssignedUntilUtc).HasConversion(nullableUtcConverter).HasMaxLength(40);
            entity.Property(a => a.Notes).HasMaxLength(SensorAssignment.MaxNotesLength);

            entity.HasOne<Plant>()
                .WithMany()
                .HasForeignKey(a => a.PlantId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne<PlantContainer>()
                .WithMany()
                .HasForeignKey(a => a.ContainerId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(a => new { a.SensorId, a.AssignedUntilUtc });
            entity.HasIndex(a => new { a.PlantId, a.AssignedUntilUtc });
            entity.HasIndex(a => new { a.ContainerId, a.AssignedUntilUtc });
        });

        modelBuilder.Entity<SensorCalibration>(entity =>
        {
            entity.ToTable("SensorCalibrations");
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Id).ValueGeneratedNever();

            entity.Property(c => c.SubstrateType).HasConversion<string>().HasMaxLength(40).IsRequired();
            entity.Property(c => c.ValidFromUtc).HasConversion(utcConverter).HasMaxLength(40).IsRequired();
            entity.Property(c => c.ValidUntilUtc).HasConversion(nullableUtcConverter).HasMaxLength(40);
            entity.Property(c => c.DryRawValue).IsRequired();
            entity.Property(c => c.WetRawValue).IsRequired();
            entity.Property(c => c.InvertedScale).IsRequired();
            entity.Property(c => c.Notes).HasMaxLength(SensorCalibration.MaxNotesLength);
            entity.Property(c => c.CreatedAtUtc).HasConversion(utcConverter).HasMaxLength(40).IsRequired();

            entity.HasIndex(c => new { c.SensorId, c.ValidUntilUtc });
        });

        modelBuilder.Entity<Measurement>(entity =>
        {
            entity.ToTable("Measurements");
            entity.HasKey(m => m.Id);
            entity.Property(m => m.Id).ValueGeneratedNever();

            entity.Property(m => m.ObservedAtUtc).HasConversion(utcConverter).HasMaxLength(40).IsRequired();
            entity.Property(m => m.ReceivedAtUtc).HasConversion(utcConverter).HasMaxLength(40).IsRequired();
            entity.Property(m => m.MetricType).HasMaxLength(Measurement.MaxMetricTypeLength).IsRequired();
            entity.Property(m => m.RawValue).IsRequired();
            entity.Property(m => m.Unit).HasMaxLength(Measurement.MaxUnitLength).IsRequired();
            entity.Property(m => m.ValueKind).HasConversion<string>().HasMaxLength(24).IsRequired();
            entity.Property(m => m.Quality).HasConversion<string>().HasMaxLength(24).IsRequired();
            entity.Property(m => m.ExternalReadingId).HasMaxLength(Measurement.MaxExternalReadingIdLength);

            entity.HasIndex(m => new { m.SensorId, m.ObservedAtUtc, m.MetricType }).IsUnique();
            entity.HasIndex(m => new { m.SensorId, m.MetricType, m.ObservedAtUtc });
        });

        modelBuilder.Entity<CareTaskSnooze>(entity =>
        {
            entity.ToTable("CareTaskSnoozes");
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Id).ValueGeneratedNever();

            entity.Property(s => s.Category).HasConversion<string>().HasMaxLength(40).IsRequired();
            entity.Property(s => s.SnoozedUntilUtc).HasConversion(utcConverter).HasMaxLength(40).IsRequired();
            entity.Property(s => s.Reason).HasMaxLength(CareTaskSnooze.MaxReasonLength);
            entity.Property(s => s.CreatedAtUtc).HasConversion(utcConverter).HasMaxLength(40).IsRequired();
            entity.Property(s => s.UpdatedAtUtc).HasConversion(utcConverter).HasMaxLength(40).IsRequired();

            entity.HasOne<Plant>()
                .WithMany()
                .HasForeignKey(s => s.PlantId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(s => new { s.PlantId, s.Category }).IsUnique();
            entity.HasIndex(s => s.SnoozedUntilUtc);
        });

        modelBuilder.Entity<NotificationPreference>(entity =>
        {
            entity.ToTable("NotificationPreferences");
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Id).ValueGeneratedNever();

            entity.Property(p => p.DailySummaryEnabled).IsRequired();
            entity.Property(p => p.DailySummaryHourLocal).IsRequired();
            entity.Property(p => p.TimeZoneId).HasMaxLength(NotificationPreference.MaxTimeZoneIdLength).IsRequired();
            entity.Property(p => p.CriticalAlertsEnabled).IsRequired();
            entity.Property(p => p.WebhookEnabled).IsRequired();
            entity.Property(p => p.WebhookUrl).HasMaxLength(NotificationPreference.MaxWebhookUrlLength);
            entity.Property(p => p.MinRepeatIntervalHours).IsRequired();
            entity.Property(p => p.UpdatedAtUtc).HasConversion(utcConverter).HasMaxLength(40).IsRequired();
        });

        modelBuilder.Entity<NotificationRecord>(entity =>
        {
            entity.ToTable("NotificationRecords");
            entity.HasKey(n => n.Id);
            entity.Property(n => n.Id).ValueGeneratedNever();

            entity.Property(n => n.Type).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(n => n.Priority).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(n => n.Category).HasConversion<string>().HasMaxLength(40);
            entity.Property(n => n.DeduplicationKey).HasMaxLength(NotificationRecord.MaxDeduplicationKeyLength).IsRequired();
            entity.Property(n => n.Title).HasMaxLength(NotificationRecord.MaxTitleLength).IsRequired();
            entity.Property(n => n.Message).HasMaxLength(NotificationRecord.MaxMessageLength).IsRequired();
            entity.Property(n => n.CreatedAtUtc).HasConversion(utcConverter).HasMaxLength(40).IsRequired();
            entity.Property(n => n.IsRead).IsRequired();
            entity.Property(n => n.ReadAtUtc).HasConversion(nullableUtcConverter).HasMaxLength(40);
            entity.Property(n => n.DeliveredViaWebhook).IsRequired();
            entity.Property(n => n.DeliveryError).HasMaxLength(NotificationRecord.MaxDeliveryErrorLength);

            entity.HasOne<Plant>()
                .WithMany()
                .HasForeignKey(n => n.PlantId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(n => new { n.DeduplicationKey, n.CreatedAtUtc });
            entity.HasIndex(n => new { n.IsRead, n.CreatedAtUtc });
        });

        modelBuilder.Entity<PlantPhoto>(entity =>
        {
            entity.ToTable("PlantPhotos");
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Id).ValueGeneratedNever();

            entity.Property(p => p.OriginalFileName).HasMaxLength(PlantPhoto.MaxOriginalFileNameLength).IsRequired();
            entity.Property(p => p.StorageKey).HasMaxLength(PlantPhoto.MaxStorageKeyLength).IsRequired();
            entity.Property(p => p.ThumbnailKey).HasMaxLength(PlantPhoto.MaxStorageKeyLength).IsRequired();
            entity.Property(p => p.ContentType).HasMaxLength(PlantPhoto.MaxContentTypeLength).IsRequired();
            entity.Property(p => p.FileSizeBytes).IsRequired();
            entity.Property(p => p.ThumbnailSizeBytes).IsRequired();
            entity.Property(p => p.Sha256Hex).HasMaxLength(64).IsRequired();
            entity.Property(p => p.CapturedAtUtc).HasConversion(utcConverter).HasMaxLength(40).IsRequired();
            entity.Property(p => p.UploadedAtUtc).HasConversion(utcConverter).HasMaxLength(40).IsRequired();
            entity.Property(p => p.Notes).HasMaxLength(PlantPhoto.MaxNotesLength);

            entity.HasOne(p => p.Plant)
                .WithMany()
                .HasForeignKey(p => p.PlantId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(p => p.CareEvent)
                .WithMany()
                .HasForeignKey(p => p.CareEventId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(p => new { p.PlantId, p.CapturedAtUtc });
            entity.HasIndex(p => p.CareEventId);
        });

        modelBuilder.Entity<UserAccount>(entity =>
        {
            entity.ToTable("UserAccounts");
            entity.HasKey(u => u.Id);
            entity.Property(u => u.Id).ValueGeneratedNever();

            entity.Property(u => u.Username).HasMaxLength(UserAccount.MaxUsernameLength).IsRequired();
            entity.Property(u => u.DisplayName).HasMaxLength(UserAccount.MaxDisplayNameLength).IsRequired();
            entity.Property(u => u.PasswordHash).HasMaxLength(UserAccount.MaxPasswordHashLength).IsRequired();
            entity.Property(u => u.SecurityStamp).HasMaxLength(64).IsRequired();
            entity.Property(u => u.IsActive).IsRequired();
            entity.Property(u => u.CreatedAtUtc).HasConversion(utcConverter).HasMaxLength(40).IsRequired();
            entity.Property(u => u.UpdatedAtUtc).HasConversion(utcConverter).HasMaxLength(40).IsRequired();
            entity.Property(u => u.LastLoginAtUtc).HasConversion(nullableUtcConverter).HasMaxLength(40);

            entity.HasIndex(u => u.Username).IsUnique();
        });
    }
}
