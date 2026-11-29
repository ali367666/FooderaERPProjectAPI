using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Add_FloorPagesFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Discounts_CompanyId_Code",
                table: "Discounts");

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "Restaurants",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DepositAmount",
                table: "Reservations",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateTime>(
                name: "KitchenReadyAtUtc",
                table: "OrderLines",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "KitchenStartedAtUtc",
                table: "OrderLines",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "QrMenuScans",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RestaurantId = table.Column<int>(type: "int", nullable: false),
                    TableId = table.Column<int>(type: "int", nullable: true),
                    ScannedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QrMenuScans", x => x.Id);
                    table.ForeignKey(
                        name: "FK_QrMenuScans_Restaurants_RestaurantId",
                        column: x => x.RestaurantId,
                        principalTable: "Restaurants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Discounts_CompanyId_Code",
                table: "Discounts",
                columns: new[] { "CompanyId", "Code" },
                unique: true,
                filter: "[Code] <> ''");

            migrationBuilder.CreateIndex(
                name: "IX_QrMenuScans_RestaurantId_ScannedAtUtc",
                table: "QrMenuScans",
                columns: new[] { "RestaurantId", "ScannedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "QrMenuScans");

            migrationBuilder.DropIndex(
                name: "IX_Discounts_CompanyId_Code",
                table: "Discounts");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "Restaurants");

            migrationBuilder.DropColumn(
                name: "DepositAmount",
                table: "Reservations");

            migrationBuilder.DropColumn(
                name: "KitchenReadyAtUtc",
                table: "OrderLines");

            migrationBuilder.DropColumn(
                name: "KitchenStartedAtUtc",
                table: "OrderLines");

            migrationBuilder.CreateIndex(
                name: "IX_Discounts_CompanyId_Code",
                table: "Discounts",
                columns: new[] { "CompanyId", "Code" },
                unique: true);
        }
    }
}
