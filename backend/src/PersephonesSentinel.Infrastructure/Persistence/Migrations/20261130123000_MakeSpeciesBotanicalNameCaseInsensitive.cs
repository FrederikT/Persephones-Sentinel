using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PersephonesSentinel.Infrastructure.Persistence.Migrations;

public partial class MakeSpeciesBotanicalNameCaseInsensitive : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "BotanicalName",
            table: "SpeciesProfiles",
            type: "TEXT",
            maxLength: 140,
            nullable: false,
            collation: "NOCASE",
            oldClrType: typeof(string),
            oldType: "TEXT",
            oldMaxLength: 140);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "BotanicalName",
            table: "SpeciesProfiles",
            type: "TEXT",
            maxLength: 140,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "TEXT",
            oldMaxLength: 140,
            oldCollation: "NOCASE");
    }
}
