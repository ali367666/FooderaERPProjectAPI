using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LoginPanelDesign : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "LoginDisplayName",
                table: "CompanySettings",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LoginNameColor",
                table: "CompanySettings",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LoginPanelColor",
                table: "CompanySettings",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LoginPanelImageUrl",
                table: "CompanySettings",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LoginDisplayName",
                table: "CompanySettings");

            migrationBuilder.DropColumn(
                name: "LoginNameColor",
                table: "CompanySettings");

            migrationBuilder.DropColumn(
                name: "LoginPanelColor",
                table: "CompanySettings");

            migrationBuilder.DropColumn(
                name: "LoginPanelImageUrl",
                table: "CompanySettings");
        }
    }
}
