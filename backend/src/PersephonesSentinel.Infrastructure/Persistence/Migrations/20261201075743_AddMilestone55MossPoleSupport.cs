using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PersephonesSentinel.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMilestone55MossPoleSupport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "HasMossPole",
                table: "Plants",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "MossPoleCheckIntervalDays",
                table: "Plants",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MossPoleSubstrateType",
                table: "Plants",
                type: "TEXT",
                maxLength: 40,
                nullable: false,
                defaultValue: "SphagnumMoss");

            migrationBuilder.AddColumn<string>(
                name: "Target",
                table: "ManualChecks",
                type: "TEXT",
                maxLength: 20,
                nullable: false,
                defaultValue: "Pot");

            migrationBuilder.AddColumn<string>(
                name: "Target",
                table: "CareEvents",
                type: "TEXT",
                maxLength: 20,
                nullable: false,
                defaultValue: "Pot");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "HasMossPole",
                table: "Plants");

            migrationBuilder.DropColumn(
                name: "MossPoleCheckIntervalDays",
                table: "Plants");

            migrationBuilder.DropColumn(
                name: "MossPoleSubstrateType",
                table: "Plants");

            migrationBuilder.DropColumn(
                name: "Target",
                table: "ManualChecks");

            migrationBuilder.DropColumn(
                name: "Target",
                table: "CareEvents");
        }
    }
}
