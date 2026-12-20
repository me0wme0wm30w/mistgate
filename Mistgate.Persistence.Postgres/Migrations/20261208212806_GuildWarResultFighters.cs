using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Mistgate.Persistence.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class GuildWarResultFighters : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "OffenseBid",
                table: "guild_war_results",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<int>(
                name: "WinnerCamp",
                table: "guild_war_results",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "guild_war_result_fighters",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ResultId = table.Column<long>(type: "bigint", nullable: false),
                    CharacterId = table.Column<long>(type: "bigint", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    GuildId = table.Column<long>(type: "bigint", nullable: false),
                    Camp = table.Column<int>(type: "integer", nullable: false),
                    ClassId = table.Column<int>(type: "integer", nullable: false),
                    PlayerKill = table.Column<long>(type: "bigint", nullable: false),
                    Occupation = table.Column<long>(type: "bigint", nullable: false),
                    MonsterKill = table.Column<long>(type: "bigint", nullable: false),
                    FirstScoreAt = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guild_war_result_fighters", x => x.Id);
                    table.ForeignKey(
                        name: "FK_guild_war_result_fighters_guild_war_results_ResultId",
                        column: x => x.ResultId,
                        principalTable: "guild_war_results",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_guild_war_result_fighters_ResultId",
                table: "guild_war_result_fighters",
                column: "ResultId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "guild_war_result_fighters");

            migrationBuilder.DropColumn(
                name: "OffenseBid",
                table: "guild_war_results");

            migrationBuilder.DropColumn(
                name: "WinnerCamp",
                table: "guild_war_results");
        }
    }
}
