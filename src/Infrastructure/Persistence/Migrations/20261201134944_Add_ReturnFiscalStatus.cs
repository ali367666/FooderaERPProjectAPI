using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Add_ReturnFiscalStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FiscalError",
                table: "StoreSaleReturns",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FiscalReceiptNo",
                table: "StoreSaleReturns",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "FiscalStatus",
                table: "StoreSaleReturns",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "FiscalError",
                table: "SaleReturns",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FiscalReceiptNo",
                table: "SaleReturns",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "FiscalStatus",
                table: "SaleReturns",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FiscalError",
                table: "StoreSaleReturns");

            migrationBuilder.DropColumn(
                name: "FiscalReceiptNo",
                table: "StoreSaleReturns");

            migrationBuilder.DropColumn(
                name: "FiscalStatus",
                table: "StoreSaleReturns");

            migrationBuilder.DropColumn(
                name: "FiscalError",
                table: "SaleReturns");

            migrationBuilder.DropColumn(
                name: "FiscalReceiptNo",
                table: "SaleReturns");

            migrationBuilder.DropColumn(
                name: "FiscalStatus",
                table: "SaleReturns");
        }
    }
}
