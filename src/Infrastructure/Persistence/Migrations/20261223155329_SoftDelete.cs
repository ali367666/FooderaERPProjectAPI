using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SoftDelete : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Warehouses_CompanyId_Name",
                table: "Warehouses");

            migrationBuilder.DropIndex(
                name: "IX_StockItems_CompanyId_Barcode",
                table: "StockItems");

            migrationBuilder.DropIndex(
                name: "IX_StockItems_CompanyId_Name",
                table: "StockItems");

            migrationBuilder.DropIndex(
                name: "IX_RestaurantTables_CompanyId_RestaurantId_Name_NoSection",
                table: "RestaurantTables");

            migrationBuilder.DropIndex(
                name: "IX_RestaurantTables_CompanyId_RestaurantId_SectionId_Name",
                table: "RestaurantTables");

            migrationBuilder.DropIndex(
                name: "IX_RestaurantTables_QrToken",
                table: "RestaurantTables");

            migrationBuilder.DropIndex(
                name: "IX_RestaurantSections_RestaurantId_Name",
                table: "RestaurantSections");

            migrationBuilder.DropIndex(
                name: "IX_MenuItemTypes_CompanyId_Name",
                table: "MenuItemTypes");

            migrationBuilder.DropIndex(
                name: "IX_MenuItems_CompanyId_Barcode",
                table: "MenuItems");

            migrationBuilder.DropIndex(
                name: "IX_MenuItems_CompanyId_WeightCode",
                table: "MenuItems");

            migrationBuilder.DropIndex(
                name: "IX_Discounts_CompanyId_Code",
                table: "Discounts");

            migrationBuilder.DropIndex(
                name: "IX_CounterpartyCategories_CompanyId_Name",
                table: "CounterpartyCategories");

            migrationBuilder.DropIndex(
                name: "IX_Counterparties_CompanyId_Name",
                table: "Counterparties");

            migrationBuilder.DropIndex(
                name: "IX_Categories_CompanyId_Name_ParentId",
                table: "Categories");

            migrationBuilder.DropIndex(
                name: "IX_CashExpenseCategories_CompanyId_Name",
                table: "CashExpenseCategories");

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "Warehouses",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "StockItems",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "RestaurantTables",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "RestaurantSections",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "MenuItemTypes",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "MenuItems",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "MenuCategories",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "Discounts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "CounterpartyCategories",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "Counterparties",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "Categories",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "CashExpenseCategories",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_Warehouses_CompanyId_Name",
                table: "Warehouses",
                columns: new[] { "CompanyId", "Name" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_StockItems_CompanyId_Barcode",
                table: "StockItems",
                columns: new[] { "CompanyId", "Barcode" },
                unique: true,
                filter: "(\"Barcode\" IS NOT NULL) AND \"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_StockItems_CompanyId_Name",
                table: "StockItems",
                columns: new[] { "CompanyId", "Name" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_RestaurantTables_CompanyId_RestaurantId_Name_NoSection",
                table: "RestaurantTables",
                columns: new[] { "CompanyId", "RestaurantId", "Name" },
                unique: true,
                filter: "(\"SectionId\" IS NULL) AND \"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_RestaurantTables_CompanyId_RestaurantId_SectionId_Name",
                table: "RestaurantTables",
                columns: new[] { "CompanyId", "RestaurantId", "SectionId", "Name" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_RestaurantTables_QrToken",
                table: "RestaurantTables",
                column: "QrToken",
                unique: true,
                filter: "(\"QrToken\" IS NOT NULL) AND \"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_RestaurantSections_RestaurantId_Name",
                table: "RestaurantSections",
                columns: new[] { "RestaurantId", "Name" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_MenuItemTypes_CompanyId_Name",
                table: "MenuItemTypes",
                columns: new[] { "CompanyId", "Name" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_MenuItems_CompanyId_Barcode",
                table: "MenuItems",
                columns: new[] { "CompanyId", "Barcode" },
                unique: true,
                filter: "(\"Barcode\" IS NOT NULL) AND \"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_MenuItems_CompanyId_WeightCode",
                table: "MenuItems",
                columns: new[] { "CompanyId", "WeightCode" },
                unique: true,
                filter: "(\"WeightCode\" IS NOT NULL) AND \"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_Discounts_CompanyId_Code",
                table: "Discounts",
                columns: new[] { "CompanyId", "Code" },
                unique: true,
                filter: "(\"Code\" <> '') AND \"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_CounterpartyCategories_CompanyId_Name",
                table: "CounterpartyCategories",
                columns: new[] { "CompanyId", "Name" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_Counterparties_CompanyId_Name",
                table: "Counterparties",
                columns: new[] { "CompanyId", "Name" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_Categories_CompanyId_Name_ParentId",
                table: "Categories",
                columns: new[] { "CompanyId", "Name", "ParentId" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_CashExpenseCategories_CompanyId_Name",
                table: "CashExpenseCategories",
                columns: new[] { "CompanyId", "Name" },
                unique: true,
                filter: "\"IsDeleted\" = false");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Warehouses_CompanyId_Name",
                table: "Warehouses");

            migrationBuilder.DropIndex(
                name: "IX_StockItems_CompanyId_Barcode",
                table: "StockItems");

            migrationBuilder.DropIndex(
                name: "IX_StockItems_CompanyId_Name",
                table: "StockItems");

            migrationBuilder.DropIndex(
                name: "IX_RestaurantTables_CompanyId_RestaurantId_Name_NoSection",
                table: "RestaurantTables");

            migrationBuilder.DropIndex(
                name: "IX_RestaurantTables_CompanyId_RestaurantId_SectionId_Name",
                table: "RestaurantTables");

            migrationBuilder.DropIndex(
                name: "IX_RestaurantTables_QrToken",
                table: "RestaurantTables");

            migrationBuilder.DropIndex(
                name: "IX_RestaurantSections_RestaurantId_Name",
                table: "RestaurantSections");

            migrationBuilder.DropIndex(
                name: "IX_MenuItemTypes_CompanyId_Name",
                table: "MenuItemTypes");

            migrationBuilder.DropIndex(
                name: "IX_MenuItems_CompanyId_Barcode",
                table: "MenuItems");

            migrationBuilder.DropIndex(
                name: "IX_MenuItems_CompanyId_WeightCode",
                table: "MenuItems");

            migrationBuilder.DropIndex(
                name: "IX_Discounts_CompanyId_Code",
                table: "Discounts");

            migrationBuilder.DropIndex(
                name: "IX_CounterpartyCategories_CompanyId_Name",
                table: "CounterpartyCategories");

            migrationBuilder.DropIndex(
                name: "IX_Counterparties_CompanyId_Name",
                table: "Counterparties");

            migrationBuilder.DropIndex(
                name: "IX_Categories_CompanyId_Name_ParentId",
                table: "Categories");

            migrationBuilder.DropIndex(
                name: "IX_CashExpenseCategories_CompanyId_Name",
                table: "CashExpenseCategories");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "Warehouses");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "StockItems");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "RestaurantTables");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "RestaurantSections");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "MenuItemTypes");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "MenuItems");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "MenuCategories");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "Discounts");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "CounterpartyCategories");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "Counterparties");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "Categories");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "CashExpenseCategories");

            migrationBuilder.CreateIndex(
                name: "IX_Warehouses_CompanyId_Name",
                table: "Warehouses",
                columns: new[] { "CompanyId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockItems_CompanyId_Barcode",
                table: "StockItems",
                columns: new[] { "CompanyId", "Barcode" },
                unique: true,
                filter: "\"Barcode\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_StockItems_CompanyId_Name",
                table: "StockItems",
                columns: new[] { "CompanyId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RestaurantTables_CompanyId_RestaurantId_Name_NoSection",
                table: "RestaurantTables",
                columns: new[] { "CompanyId", "RestaurantId", "Name" },
                unique: true,
                filter: "\"SectionId\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_RestaurantTables_CompanyId_RestaurantId_SectionId_Name",
                table: "RestaurantTables",
                columns: new[] { "CompanyId", "RestaurantId", "SectionId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RestaurantTables_QrToken",
                table: "RestaurantTables",
                column: "QrToken",
                unique: true,
                filter: "\"QrToken\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_RestaurantSections_RestaurantId_Name",
                table: "RestaurantSections",
                columns: new[] { "RestaurantId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MenuItemTypes_CompanyId_Name",
                table: "MenuItemTypes",
                columns: new[] { "CompanyId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MenuItems_CompanyId_Barcode",
                table: "MenuItems",
                columns: new[] { "CompanyId", "Barcode" },
                unique: true,
                filter: "\"Barcode\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_MenuItems_CompanyId_WeightCode",
                table: "MenuItems",
                columns: new[] { "CompanyId", "WeightCode" },
                unique: true,
                filter: "\"WeightCode\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Discounts_CompanyId_Code",
                table: "Discounts",
                columns: new[] { "CompanyId", "Code" },
                unique: true,
                filter: "\"Code\" <> ''");

            migrationBuilder.CreateIndex(
                name: "IX_CounterpartyCategories_CompanyId_Name",
                table: "CounterpartyCategories",
                columns: new[] { "CompanyId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Counterparties_CompanyId_Name",
                table: "Counterparties",
                columns: new[] { "CompanyId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Categories_CompanyId_Name_ParentId",
                table: "Categories",
                columns: new[] { "CompanyId", "Name", "ParentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CashExpenseCategories_CompanyId_Name",
                table: "CashExpenseCategories",
                columns: new[] { "CompanyId", "Name" },
                unique: true);
        }
    }
}
