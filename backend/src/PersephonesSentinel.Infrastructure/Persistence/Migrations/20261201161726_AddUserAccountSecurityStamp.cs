using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PersephonesSentinel.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddUserAccountSecurityStamp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SecurityStamp",
                table: "UserAccounts",
                type: "TEXT",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.Sql(
                "UPDATE UserAccounts SET SecurityStamp = lower(hex(randomblob(16))) WHERE length(trim(SecurityStamp)) = 0;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SecurityStamp",
                table: "UserAccounts");
        }
    }
}
