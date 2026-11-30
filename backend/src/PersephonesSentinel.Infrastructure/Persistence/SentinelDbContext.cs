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

        modelBuilder.Entity<Plant>(entity =>
        {
            entity.ToTable("Plants");
            entity.HasKey(p => p.Id);

            entity.Property(p => p.Nickname).HasMaxLength(Plant.MaxNameLength);
            entity.Property(p => p.SpeciesName).HasMaxLength(Plant.MaxNameLength);
            entity.Property(p => p.CommonName).HasMaxLength(Plant.MaxNameLength);
            entity.Property(p => p.LocationName).HasMaxLength(Plant.MaxLocationLength);
            entity.Property(p => p.SubstrateType).HasConversion<string>().HasMaxLength(40);
            entity.Property(p => p.SubstrateNotes).HasMaxLength(Plant.MaxNotesLength);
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

            entity.Property(o => o.MoisturePreferenceOverride).HasConversion<string>().HasMaxLength(40);
            entity.Property(o => o.CheckMethodOverride).HasMaxLength(PlantProfileOverride.MaxTextLength);
            entity.Property(o => o.FertilizingGuidanceOverride).HasMaxLength(PlantProfileOverride.MaxTextLength);
            entity.Property(o => o.GrowthPhaseOverride).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(o => o.CustomNotes).HasMaxLength(PlantProfileOverride.MaxTextLength);
            entity.Property(o => o.UpdatedAtUtc).HasConversion(utcConverter).HasMaxLength(40).IsRequired();

            entity.HasIndex(o => o.PlantId).IsUnique();
        });

        modelBuilder.Entity<LocationHistoryEntry>(entity =>
        {
            entity.ToTable("LocationHistory");
            entity.HasKey(h => h.Id);

            entity.Property(h => h.PreviousLocationName).HasMaxLength(Plant.MaxLocationLength);
            entity.Property(h => h.NewLocationName).HasMaxLength(Plant.MaxLocationLength);
            entity.Property(h => h.ChangedAtUtc).HasConversion(utcConverter).HasMaxLength(40).IsRequired();

            entity.HasIndex(h => new { h.PlantId, h.ChangedAtUtc });
        });

        modelBuilder.Entity<CareEvent>(entity =>
        {
            entity.ToTable("CareEvents");
            entity.HasKey(e => e.Id);

            entity.Property(e => e.EventType).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(e => e.OccurredAtUtc).HasConversion(utcConverter).HasMaxLength(40).IsRequired();
            entity.Property(e => e.RecordedAtUtc).HasConversion(utcConverter).HasMaxLength(40).IsRequired();
            entity.Property(e => e.WaterAmountMl);
            entity.Property(e => e.Notes).HasMaxLength(CareEvent.MaxNotesLength);

            entity.HasIndex(e => new { e.PlantId, e.OccurredAtUtc });
        });
    }
}
