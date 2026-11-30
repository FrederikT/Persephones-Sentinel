using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PersephonesSentinel.Infrastructure.Persistence.Migrations;

public partial class MakeSpeciesBotanicalNameCaseInsensitive : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP INDEX IF EXISTS \"IX_SpeciesProfiles_BotanicalName\";");
        migrationBuilder.Sql(
            "CREATE UNIQUE INDEX \"IX_SpeciesProfiles_BotanicalName\" ON \"SpeciesProfiles\" (\"BotanicalName\" COLLATE NOCASE);");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP INDEX IF EXISTS \"IX_SpeciesProfiles_BotanicalName\";");
        migrationBuilder.Sql(
            "CREATE UNIQUE INDEX \"IX_SpeciesProfiles_BotanicalName\" ON \"SpeciesProfiles\" (\"BotanicalName\");");
    }
}
