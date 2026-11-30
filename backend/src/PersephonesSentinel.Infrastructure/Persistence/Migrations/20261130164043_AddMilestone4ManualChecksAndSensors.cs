using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PersephonesSentinel.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMilestone4ManualChecksAndSensors : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ManualChecks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    PlantId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ContainerId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ObservedAtUtc = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    RecordedAtUtc = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    CheckMethod = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    MoistureStatus = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ManualChecks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ManualChecks_Containers_ContainerId",
                        column: x => x.ContainerId,
                        principalTable: "Containers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ManualChecks_Plants_PlantId",
                        column: x => x.PlantId,
                        principalTable: "Plants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Sensors",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    SourceSystem = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false, collation: "NOCASE"),
                    ExternalDeviceId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false, collation: "NOCASE"),
                    DisplayName = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                    SensorKind = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    StaleAfterMinutes = table.Column<int>(type: "INTEGER", nullable: false),
                    Availability = table.Column<string>(type: "TEXT", maxLength: 24, nullable: false),
                    LastSeenAtUtc = table.Column<string>(type: "TEXT", maxLength: 40, nullable: true),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAtUtc = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    UpdatedAtUtc = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Sensors", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Measurements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    SensorId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ObservedAtUtc = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    ReceivedAtUtc = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    MetricType = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    RawValue = table.Column<double>(type: "REAL", nullable: false),
                    Unit = table.Column<string>(type: "TEXT", maxLength: 24, nullable: false),
                    ValueKind = table.Column<string>(type: "TEXT", maxLength: 24, nullable: false),
                    Quality = table.Column<string>(type: "TEXT", maxLength: 24, nullable: false),
                    ExternalReadingId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Measurements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Measurements_Sensors_SensorId",
                        column: x => x.SensorId,
                        principalTable: "Sensors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SensorAssignments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    SensorId = table.Column<Guid>(type: "TEXT", nullable: false),
                    PlantId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ContainerId = table.Column<Guid>(type: "TEXT", nullable: true),
                    AssignedFromUtc = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    AssignedUntilUtc = table.Column<string>(type: "TEXT", maxLength: 40, nullable: true),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SensorAssignments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SensorAssignments_Containers_ContainerId",
                        column: x => x.ContainerId,
                        principalTable: "Containers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SensorAssignments_Plants_PlantId",
                        column: x => x.PlantId,
                        principalTable: "Plants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SensorAssignments_Sensors_SensorId",
                        column: x => x.SensorId,
                        principalTable: "Sensors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SensorCalibrations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    SensorId = table.Column<Guid>(type: "TEXT", nullable: false),
                    SubstrateType = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    ValidFromUtc = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    ValidUntilUtc = table.Column<string>(type: "TEXT", maxLength: 40, nullable: true),
                    DryRawValue = table.Column<double>(type: "REAL", nullable: false),
                    WetRawValue = table.Column<double>(type: "REAL", nullable: false),
                    InvertedScale = table.Column<bool>(type: "INTEGER", nullable: false),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    CreatedAtUtc = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SensorCalibrations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SensorCalibrations_Sensors_SensorId",
                        column: x => x.SensorId,
                        principalTable: "Sensors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ManualChecks_ContainerId_ObservedAtUtc",
                table: "ManualChecks",
                columns: new[] { "ContainerId", "ObservedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ManualChecks_PlantId_ObservedAtUtc",
                table: "ManualChecks",
                columns: new[] { "PlantId", "ObservedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Measurements_SensorId_MetricType_ObservedAtUtc",
                table: "Measurements",
                columns: new[] { "SensorId", "MetricType", "ObservedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Measurements_SensorId_ObservedAtUtc_MetricType",
                table: "Measurements",
                columns: new[] { "SensorId", "ObservedAtUtc", "MetricType" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SensorAssignments_ContainerId_AssignedUntilUtc",
                table: "SensorAssignments",
                columns: new[] { "ContainerId", "AssignedUntilUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_SensorAssignments_PlantId_AssignedUntilUtc",
                table: "SensorAssignments",
                columns: new[] { "PlantId", "AssignedUntilUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_SensorAssignments_SensorId_AssignedUntilUtc",
                table: "SensorAssignments",
                columns: new[] { "SensorId", "AssignedUntilUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_SensorCalibrations_SensorId_ValidUntilUtc",
                table: "SensorCalibrations",
                columns: new[] { "SensorId", "ValidUntilUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Sensors_IsActive",
                table: "Sensors",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_Sensors_SourceSystem_ExternalDeviceId",
                table: "Sensors",
                columns: new[] { "SourceSystem", "ExternalDeviceId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ManualChecks");

            migrationBuilder.DropTable(
                name: "Measurements");

            migrationBuilder.DropTable(
                name: "SensorAssignments");

            migrationBuilder.DropTable(
                name: "SensorCalibrations");

            migrationBuilder.DropTable(
                name: "Sensors");
        }
    }
}
