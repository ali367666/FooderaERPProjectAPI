using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Add_RestaurantFiscalStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FiscalError",
                table: "Orders",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FiscalReceiptNo",
                table: "Orders",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "FiscalStatus",
                table: "Orders",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "FiscalError",
                table: "OrderPayments",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FiscalReceiptNo",
                table: "OrderPayments",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "FiscalStatus",
                table: "OrderPayments",
                type: "int",
                nullable: false,
                defaultValue: 0);

            // Fiscal payments made before this were never sent anywhere (4 = not supported), and must not be sent late.
            migrationBuilder.Sql("UPDATE Orders SET FiscalStatus = 4 WHERE IsFiscal = 1 AND IsPaid = 1");
            migrationBuilder.Sql("UPDATE OrderPayments SET FiscalStatus = 4 WHERE IsFiscal = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FiscalError",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "FiscalReceiptNo",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "FiscalStatus",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "FiscalError",
                table: "OrderPayments");

            migrationBuilder.DropColumn(
                name: "FiscalReceiptNo",
                table: "OrderPayments");

            migrationBuilder.DropColumn(
                name: "FiscalStatus",
                table: "OrderPayments");
        }
    }
}
