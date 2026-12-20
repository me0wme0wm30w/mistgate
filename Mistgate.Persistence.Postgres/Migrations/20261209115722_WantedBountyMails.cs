using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mistgate.Persistence.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class WantedBountyMails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "WantedName",
                table: "mails",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_pk_wanted_EndsAt",
                table: "pk_wanted",
                column: "EndsAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_pk_wanted_EndsAt",
                table: "pk_wanted");

            migrationBuilder.DropColumn(
                name: "WantedName",
                table: "mails");
        }
    }
}
