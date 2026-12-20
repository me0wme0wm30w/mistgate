using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mistgate.Persistence.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class GuildCoopMissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "character_coop_missions",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "bigint", nullable: false),
                    MissionId = table.Column<int>(type: "integer", nullable: false),
                    GuildId = table.Column<long>(type: "bigint", nullable: false),
                    GroupId = table.Column<int>(type: "integer", nullable: false),
                    State = table.Column<int>(type: "integer", nullable: false),
                    Count = table.Column<int>(type: "integer", nullable: false),
                    QuestType = table.Column<int>(type: "integer", nullable: false),
                    ClearCount = table.Column<int>(type: "integer", nullable: false),
                    WeekClearCount = table.Column<int>(type: "integer", nullable: false),
                    PeriodClearCount = table.Column<int>(type: "integer", nullable: false),
                    UpdatedAt = table.Column<long>(type: "bigint", nullable: false),
                    ClearedAt = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_coop_missions", x => new { x.CharacterId, x.MissionId });
                });

            migrationBuilder.CreateTable(
                name: "guild_coop_contributions",
                columns: table => new
                {
                    GuildId = table.Column<long>(type: "bigint", nullable: false),
                    CharacterId = table.Column<long>(type: "bigint", nullable: false),
                    Point = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guild_coop_contributions", x => new { x.GuildId, x.CharacterId });
                });

            migrationBuilder.CreateTable(
                name: "guild_coop_group_clears",
                columns: table => new
                {
                    GuildId = table.Column<long>(type: "bigint", nullable: false),
                    GroupId = table.Column<int>(type: "integer", nullable: false),
                    SummonCount = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guild_coop_group_clears", x => new { x.GuildId, x.GroupId });
                });

            migrationBuilder.CreateTable(
                name: "guild_coop_missions",
                columns: table => new
                {
                    GuildId = table.Column<long>(type: "bigint", nullable: false),
                    GroupId = table.Column<int>(type: "integer", nullable: false),
                    Point = table.Column<long>(type: "bigint", nullable: false),
                    MissionIds = table.Column<string>(type: "text", nullable: false),
                    StartedAt = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guild_coop_missions", x => x.GuildId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_character_coop_missions_GuildId",
                table: "character_coop_missions",
                column: "GuildId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "character_coop_missions");

            migrationBuilder.DropTable(
                name: "guild_coop_contributions");

            migrationBuilder.DropTable(
                name: "guild_coop_group_clears");

            migrationBuilder.DropTable(
                name: "guild_coop_missions");
        }
    }
}
