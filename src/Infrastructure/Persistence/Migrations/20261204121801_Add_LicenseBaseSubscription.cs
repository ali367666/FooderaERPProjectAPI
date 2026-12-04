using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Add_LicenseBaseSubscription : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Kind",
                table: "LicensePayments",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "BaseExpiresAtUtc",
                table: "CompanyLicenses",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "BaseMonthlyPrice",
                table: "CompanyLicenses",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LastBaseNoticeDays",
                table: "CompanyLicenses",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Kind",
                table: "LicensePayments");

            migrationBuilder.DropColumn(
                name: "BaseExpiresAtUtc",
                table: "CompanyLicenses");

            migrationBuilder.DropColumn(
                name: "BaseMonthlyPrice",
                table: "CompanyLicenses");

            migrationBuilder.DropColumn(
                name: "LastBaseNoticeDays",
                table: "CompanyLicenses");
        }
    }
}
