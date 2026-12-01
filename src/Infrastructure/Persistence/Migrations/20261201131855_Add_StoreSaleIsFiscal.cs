using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Add_StoreSaleIsFiscal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsFiscal",
                table: "StoreSales",
                type: "bit",
                nullable: false,
                defaultValue: false);

            // Sales that were sent to the fiscal device before the flag existed.
            migrationBuilder.Sql("UPDATE StoreSales SET IsFiscal = 1 WHERE FiscalStatus <> 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsFiscal",
                table: "StoreSales");
        }
    }
}
