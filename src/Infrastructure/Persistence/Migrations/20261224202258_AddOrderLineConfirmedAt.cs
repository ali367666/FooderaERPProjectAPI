using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOrderLineConfirmedAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ConfirmedAt",
                table: "OrderLines",
                type: "timestamp with time zone",
                nullable: true);

            // What stands on an order that is already past the draft was confirmed (status 0 is the draft).
            migrationBuilder.Sql("""
                UPDATE "OrderLines" SET "ConfirmedAt" = now()
                WHERE "OrderId" IN (SELECT "Id" FROM "Orders" WHERE "Status" <> 0);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ConfirmedAt",
                table: "OrderLines");
        }
    }
}
