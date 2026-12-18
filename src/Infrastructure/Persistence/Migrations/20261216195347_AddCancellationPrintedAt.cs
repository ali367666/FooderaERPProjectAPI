using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCancellationPrintedAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "PrintedAtUtc",
                table: "OrderCancellations",
                type: "timestamp with time zone",
                nullable: true);

            // What was cancelled before this column existed must never be printed now.
            migrationBuilder.Sql("UPDATE \"OrderCancellations\" SET \"PrintedAtUtc\" = \"CreatedAtUtc\" WHERE \"PrintedAtUtc\" IS NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PrintedAtUtc",
                table: "OrderCancellations");
        }
    }
}
