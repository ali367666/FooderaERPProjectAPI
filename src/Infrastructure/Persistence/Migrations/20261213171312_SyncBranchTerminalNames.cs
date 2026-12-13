using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SyncBranchTerminalNames : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Workstations_CompanyId_Name",
                table: "Workstations");

            migrationBuilder.CreateIndex(
                name: "IX_Workstations_CompanyId_RestaurantId_Name",
                table: "Workstations",
                columns: new[] { "CompanyId", "RestaurantId", "Name" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Workstations_CompanyId_RestaurantId_Name",
                table: "Workstations");

            migrationBuilder.CreateIndex(
                name: "IX_Workstations_CompanyId_Name",
                table: "Workstations",
                columns: new[] { "CompanyId", "Name" },
                unique: true);
        }
    }
}
