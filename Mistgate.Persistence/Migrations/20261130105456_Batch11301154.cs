using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mistgate.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Batch11301154 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "LastMailSentAt",
                table: "dominions",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "UpgradeLevel",
                table: "character_costumes",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "guild_war_results",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Kind = table.Column<int>(type: "INTEGER", nullable: false),
                    SiteId = table.Column<int>(type: "INTEGER", nullable: false),
                    Cycle = table.Column<long>(type: "INTEGER", nullable: false),
                    Round = table.Column<int>(type: "INTEGER", nullable: false),
                    Slot = table.Column<int>(type: "INTEGER", nullable: false),
                    WorldId = table.Column<int>(type: "INTEGER", nullable: false),
                    WinnerGuildId = table.Column<long>(type: "INTEGER", nullable: false),
                    LoserGuildId = table.Column<long>(type: "INTEGER", nullable: false),
                    WinnerScore = table.Column<long>(type: "INTEGER", nullable: false),
                    LoserScore = table.Column<long>(type: "INTEGER", nullable: false),
                    MvpCharacterId = table.Column<long>(type: "INTEGER", nullable: false),
                    MvpName = table.Column<string>(type: "TEXT", nullable: false),
                    CalledGame = table.Column<bool>(type: "INTEGER", nullable: false),
                    EndedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guild_war_results", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_guild_war_results_Kind_SiteId_Cycle_Round_Slot_WorldId",
                table: "guild_war_results",
                columns: new[] { "Kind", "SiteId", "Cycle", "Round", "Slot", "WorldId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_guild_war_results_WinnerGuildId",
                table: "guild_war_results",
                column: "WinnerGuildId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "guild_war_results");

            migrationBuilder.DropColumn(
                name: "LastMailSentAt",
                table: "dominions");

            migrationBuilder.DropColumn(
                name: "UpgradeLevel",
                table: "character_costumes");
        }
    }
}
