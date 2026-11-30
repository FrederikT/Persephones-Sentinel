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

            entity.HasMany(p => p.CareEvents)
                .WithOne(e => e.Plant)
                .HasForeignKey(e => e.PlantId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.Navigation(p => p.CareEvents)
                .UsePropertyAccessMode(PropertyAccessMode.Field);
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
