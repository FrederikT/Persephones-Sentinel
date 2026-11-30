using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PersephonesSentinel.Infrastructure.Persistence.Migrations;

public partial class InitialCreate : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Plants",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Nickname = table.Column<string>(type: "TEXT", maxLength: 120, nullable: true),
                SpeciesName = table.Column<string>(type: "TEXT", maxLength: 120, nullable: true),
                CommonName = table.Column<string>(type: "TEXT", maxLength: 120, nullable: true),
                LocationName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                SubstrateType = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                SubstrateNotes = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                Notes = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                IsArchived = table.Column<bool>(type: "INTEGER", nullable: false),
                ArchivedAtUtc = table.Column<string>(type: "TEXT", maxLength: 40, nullable: true),
                CreatedAtUtc = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                UpdatedAtUtc = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Plants", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "CareEvents",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                PlantId = table.Column<Guid>(type: "TEXT", nullable: false),
                EventType = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                OccurredAtUtc = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                RecordedAtUtc = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                WaterAmountMl = table.Column<int>(type: "INTEGER", nullable: true),
                Notes = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CareEvents", x => x.Id);
                table.ForeignKey(
                    name: "FK_CareEvents_Plants_PlantId",
                    column: x => x.PlantId,
                    principalTable: "Plants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_CareEvents_PlantId_OccurredAtUtc",
            table: "CareEvents",
            columns: new[] { "PlantId", "OccurredAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_Plants_IsArchived",
            table: "Plants",
            column: "IsArchived");

        migrationBuilder.CreateIndex(
            name: "IX_Plants_LocationName",
            table: "Plants",
            column: "LocationName");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "CareEvents");

        migrationBuilder.DropTable(
            name: "Plants");
    }
}
