using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddKitchenTicketDesign : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "KitchenFooterText",
                table: "CompanySettings",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "KitchenHeaderText",
                table: "CompanySettings",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "KitchenShowOrderNumber",
                table: "CompanySettings",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "KitchenShowTime",
                table: "CompanySettings",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "KitchenShowWaiterName",
                table: "CompanySettings",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "KitchenFooterText",
                table: "CompanySettings");

            migrationBuilder.DropColumn(
                name: "KitchenHeaderText",
                table: "CompanySettings");

            migrationBuilder.DropColumn(
                name: "KitchenShowOrderNumber",
                table: "CompanySettings");

            migrationBuilder.DropColumn(
                name: "KitchenShowTime",
                table: "CompanySettings");

            migrationBuilder.DropColumn(
                name: "KitchenShowWaiterName",
                table: "CompanySettings");
        }
    }
}
