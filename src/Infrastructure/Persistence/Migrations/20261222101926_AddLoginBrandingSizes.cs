using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddLoginBrandingSizes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LoginNameFontSize",
                table: "CompanySettings",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LoginNameOpacity",
                table: "CompanySettings",
                type: "integer",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LoginNameFontSize",
                table: "CompanySettings");

            migrationBuilder.DropColumn(
                name: "LoginNameOpacity",
                table: "CompanySettings");
        }
    }
}
