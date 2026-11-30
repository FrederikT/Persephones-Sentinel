using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PersephonesSentinel.Infrastructure.Persistence.Migrations;

public partial class AddMilestone3FertilizersAndCareEvents : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Fertilizers",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                Type = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                NpkRatio = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                EffectDurationDays = table.Column<int>(type: "INTEGER", nullable: true),
                DosageGuidance = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                Notes = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                CreatedAtUtc = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                UpdatedAtUtc = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Fertilizers", x => x.Id);
            });

        migrationBuilder.AddColumn<Guid>(name: "ContainerId", table: "CareEvents", type: "TEXT", nullable: true);
        migrationBuilder.AddColumn<string>(name: "CustomEventLabel", table: "CareEvents", type: "TEXT", maxLength: 80, nullable: true);
        migrationBuilder.AddColumn<string>(name: "UpdatedAtUtc", table: "CareEvents", type: "TEXT", maxLength: 40, nullable: true);
        migrationBuilder.AddColumn<Guid>(name: "FertilizerId", table: "CareEvents", type: "TEXT", nullable: true);
        migrationBuilder.AddColumn<string>(name: "DosageText", table: "CareEvents", type: "TEXT", maxLength: 120, nullable: true);
        migrationBuilder.AddColumn<bool>(name: "RepottingPreFertilized", table: "CareEvents", type: "INTEGER", nullable: true);
        migrationBuilder.AddColumn<int>(name: "PreFertilizedDurationWeeks", table: "CareEvents", type: "INTEGER", nullable: true);
        migrationBuilder.AddColumn<string>(name: "NewSubstrateType", table: "CareEvents", type: "TEXT", maxLength: 40, nullable: true);
        migrationBuilder.AddColumn<bool>(name: "IsCancelled", table: "CareEvents", type: "INTEGER", nullable: false, defaultValue: false);
        migrationBuilder.AddColumn<string>(name: "CancelledAtUtc", table: "CareEvents", type: "TEXT", maxLength: 40, nullable: true);
        migrationBuilder.AddColumn<string>(name: "CancellationReason", table: "CareEvents", type: "TEXT", maxLength: 300, nullable: true);

        migrationBuilder.CreateIndex(name: "IX_Fertilizers_Name", table: "Fertilizers", column: "Name");
        migrationBuilder.CreateIndex(name: "IX_CareEvents_FertilizerId", table: "CareEvents", column: "FertilizerId");
        migrationBuilder.CreateIndex(name: "IX_CareEvents_ContainerId", table: "CareEvents", column: "ContainerId");

        migrationBuilder.AddForeignKey(
            name: "FK_CareEvents_Fertilizers_FertilizerId",
            table: "CareEvents",
            column: "FertilizerId",
            principalTable: "Fertilizers",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(name: "FK_CareEvents_Fertilizers_FertilizerId", table: "CareEvents");
        migrationBuilder.DropIndex(name: "IX_CareEvents_FertilizerId", table: "CareEvents");
        migrationBuilder.DropIndex(name: "IX_CareEvents_ContainerId", table: "CareEvents");
        migrationBuilder.DropTable(name: "Fertilizers");

        migrationBuilder.DropColumn(name: "ContainerId", table: "CareEvents");
        migrationBuilder.DropColumn(name: "CustomEventLabel", table: "CareEvents");
        migrationBuilder.DropColumn(name: "UpdatedAtUtc", table: "CareEvents");
        migrationBuilder.DropColumn(name: "FertilizerId", table: "CareEvents");
        migrationBuilder.DropColumn(name: "DosageText", table: "CareEvents");
        migrationBuilder.DropColumn(name: "RepottingPreFertilized", table: "CareEvents");
        migrationBuilder.DropColumn(name: "PreFertilizedDurationWeeks", table: "CareEvents");
        migrationBuilder.DropColumn(name: "NewSubstrateType", table: "CareEvents");
        migrationBuilder.DropColumn(name: "IsCancelled", table: "CareEvents");
        migrationBuilder.DropColumn(name: "CancelledAtUtc", table: "CareEvents");
        migrationBuilder.DropColumn(name: "CancellationReason", table: "CareEvents");
    }
}
