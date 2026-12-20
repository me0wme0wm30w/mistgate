using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mistgate.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Batch11300534 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "EscapeStageId",
                table: "character_profiles",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<long>(
                name: "EscapeWarpAt",
                table: "character_profiles",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<float>(
                name: "EscapeX",
                table: "character_profiles",
                type: "REAL",
                nullable: false,
                defaultValue: 0f);

            migrationBuilder.AddColumn<float>(
                name: "EscapeY",
                table: "character_profiles",
                type: "REAL",
                nullable: false,
                defaultValue: 0f);

            migrationBuilder.AddColumn<float>(
                name: "EscapeZ",
                table: "character_profiles",
                type: "REAL",
                nullable: false,
                defaultValue: 0f);

            migrationBuilder.AddColumn<long>(
                name: "LastDailyResetAt",
                table: "character_profiles",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "LastWeeklyResetAt",
                table: "character_profiles",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0L);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EscapeStageId",
                table: "character_profiles");

            migrationBuilder.DropColumn(
                name: "EscapeWarpAt",
                table: "character_profiles");

            migrationBuilder.DropColumn(
                name: "EscapeX",
                table: "character_profiles");

            migrationBuilder.DropColumn(
                name: "EscapeY",
                table: "character_profiles");

            migrationBuilder.DropColumn(
                name: "EscapeZ",
                table: "character_profiles");

            migrationBuilder.DropColumn(
                name: "LastDailyResetAt",
                table: "character_profiles");

            migrationBuilder.DropColumn(
                name: "LastWeeklyResetAt",
                table: "character_profiles");
        }
    }
}
