using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PersephonesSentinel.Infrastructure.Persistence.Migrations;

public partial class AddMilestone2ProfilesContainersHistory : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Containers",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                LocationName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                SubstrateType = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                SubstrateNotes = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                Notes = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                CreatedAtUtc = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                UpdatedAtUtc = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Containers", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "SpeciesProfiles",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                BotanicalName = table.Column<string>(type: "TEXT", maxLength: 140, nullable: false),
                CommonNameDe = table.Column<string>(type: "TEXT", maxLength: 140, nullable: true),
                MoisturePreference = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                RecommendedCheckIntervalDays = table.Column<int>(type: "INTEGER", nullable: true),
                RecommendedCheckMethod = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                PreferredSubstrateType = table.Column<string>(type: "TEXT", maxLength: 40, nullable: true),
                FertilizingGuidance = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                SeasonalGrowthNotes = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                DataSource = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                SourceUpdatedAtUtc = table.Column<string>(type: "TEXT", maxLength: 40, nullable: true),
                UncertaintyNotes = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                CreatedAtUtc = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                UpdatedAtUtc = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SpeciesProfiles", x => x.Id);
            });

        migrationBuilder.AddColumn<Guid>(
            name: "ContainerId",
            table: "Plants",
            type: "TEXT",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "SpeciesProfileId",
            table: "Plants",
            type: "TEXT",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "LocationHistory",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                PlantId = table.Column<Guid>(type: "TEXT", nullable: false),
                PreviousLocationName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                NewLocationName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                ChangedAtUtc = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LocationHistory", x => x.Id);
                table.ForeignKey(
                    name: "FK_LocationHistory_Plants_PlantId",
                    column: x => x.PlantId,
                    principalTable: "Plants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PlantProfileOverrides",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                PlantId = table.Column<Guid>(type: "TEXT", nullable: false),
                MoisturePreferenceOverride = table.Column<string>(type: "TEXT", maxLength: 40, nullable: true),
                CheckIntervalDaysOverride = table.Column<int>(type: "INTEGER", nullable: true),
                CheckMethodOverride = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                FertilizingGuidanceOverride = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                GrowthPhaseOverride = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                CustomNotes = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                UpdatedAtUtc = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlantProfileOverrides", x => x.Id);
                table.ForeignKey(
                    name: "FK_PlantProfileOverrides_Plants_PlantId",
                    column: x => x.PlantId,
                    principalTable: "Plants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Plants_ContainerId",
            table: "Plants",
            column: "ContainerId");

        migrationBuilder.CreateIndex(
            name: "IX_Plants_SpeciesProfileId",
            table: "Plants",
            column: "SpeciesProfileId");

        migrationBuilder.CreateIndex(
            name: "IX_LocationHistory_PlantId_ChangedAtUtc",
            table: "LocationHistory",
            columns: new[] { "PlantId", "ChangedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_PlantProfileOverrides_PlantId",
            table: "PlantProfileOverrides",
            column: "PlantId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_SpeciesProfiles_BotanicalName",
            table: "SpeciesProfiles",
            column: "BotanicalName",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_SpeciesProfiles_CommonNameDe",
            table: "SpeciesProfiles",
            column: "CommonNameDe");

        migrationBuilder.AddForeignKey(
            name: "FK_Plants_Containers_ContainerId",
            table: "Plants",
            column: "ContainerId",
            principalTable: "Containers",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);

        migrationBuilder.AddForeignKey(
            name: "FK_Plants_SpeciesProfiles_SpeciesProfileId",
            table: "Plants",
            column: "SpeciesProfileId",
            principalTable: "SpeciesProfiles",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Plants_Containers_ContainerId",
            table: "Plants");

        migrationBuilder.DropForeignKey(
            name: "FK_Plants_SpeciesProfiles_SpeciesProfileId",
            table: "Plants");

        migrationBuilder.DropTable(name: "LocationHistory");
        migrationBuilder.DropTable(name: "PlantProfileOverrides");
        migrationBuilder.DropTable(name: "Containers");
        migrationBuilder.DropTable(name: "SpeciesProfiles");

        migrationBuilder.DropIndex(name: "IX_Plants_ContainerId", table: "Plants");
        migrationBuilder.DropIndex(name: "IX_Plants_SpeciesProfileId", table: "Plants");

        migrationBuilder.DropColumn(name: "ContainerId", table: "Plants");
        migrationBuilder.DropColumn(name: "SpeciesProfileId", table: "Plants");
    }
}
