using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mistgate.Persistence.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class DarkAltarRegeneration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ObjectiveDestroyed",
                table: "guild_war_results",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ObjectiveDestroyed",
                table: "guild_war_results");
        }
    }
}
