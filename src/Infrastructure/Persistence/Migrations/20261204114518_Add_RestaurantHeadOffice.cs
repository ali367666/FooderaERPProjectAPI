using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Add_RestaurantHeadOffice : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsHeadOffice",
                table: "Restaurants",
                type: "bit",
                nullable: false,
                defaultValue: false);

            // The seat that every company got when it was created has the company's own name: it is the head office.
            migrationBuilder.Sql(@"
UPDATE r SET r.IsHeadOffice = 1
FROM Restaurants r
JOIN Companies c ON c.Id = r.CompanyId
WHERE r.Name = c.Name
  AND r.Id = (SELECT MIN(r2.Id) FROM Restaurants r2 WHERE r2.CompanyId = r.CompanyId AND r2.Name = c.Name);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsHeadOffice",
                table: "Restaurants");
        }
    }
}
