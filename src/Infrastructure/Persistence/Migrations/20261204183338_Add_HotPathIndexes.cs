using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Add_HotPathIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Notifications_UserId",
                table: "Notifications");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_CompanyId_OpenedAt",
                table: "Orders",
                columns: new[] { "CompanyId", "OpenedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Orders_CompanyId_PaidAt",
                table: "Orders",
                columns: new[] { "CompanyId", "PaidAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Orders_CompanyId_RestaurantId_Status",
                table: "Orders",
                columns: new[] { "CompanyId", "RestaurantId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_UserId_IsRead_CompanyId",
                table: "Notifications",
                columns: new[] { "UserId", "IsRead", "CompanyId" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_CompanyId_CreatedAtUtc",
                table: "AuditLogs",
                columns: new[] { "CompanyId", "CreatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Orders_CompanyId_OpenedAt",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_Orders_CompanyId_PaidAt",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_Orders_CompanyId_RestaurantId_Status",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_Notifications_UserId_IsRead_CompanyId",
                table: "Notifications");

            migrationBuilder.DropIndex(
                name: "IX_AuditLogs_CompanyId_CreatedAtUtc",
                table: "AuditLogs");

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_UserId",
                table: "Notifications",
                column: "UserId");
        }
    }
}
