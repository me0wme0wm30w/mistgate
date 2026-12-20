using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mistgate.Persistence.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class AccountZipCode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ZipCode",
                table: "accounts",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ZipCode",
                table: "accounts");
        }
    }
}
