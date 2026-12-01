using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Add_DeviceSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ExportColumns",
                table: "ScaleDevices",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExportDelimiter",
                table: "ScaleDevices",
                type: "nvarchar(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExportExtension",
                table: "ScaleDevices",
                type: "nvarchar(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ExportHeader",
                table: "ScaleDevices",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "ReadCommand",
                table: "ScaleDevices",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReadHost",
                table: "ScaleDevices",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReadPattern",
                table: "ScaleDevices",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ReadPort",
                table: "ScaleDevices",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Language",
                table: "Printers",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<bool>(
                name: "OpensDrawer",
                table: "Printers",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Settings",
                table: "FiscalDevices",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ExportColumns",
                table: "ScaleDevices");

            migrationBuilder.DropColumn(
                name: "ExportDelimiter",
                table: "ScaleDevices");

            migrationBuilder.DropColumn(
                name: "ExportExtension",
                table: "ScaleDevices");

            migrationBuilder.DropColumn(
                name: "ExportHeader",
                table: "ScaleDevices");

            migrationBuilder.DropColumn(
                name: "ReadCommand",
                table: "ScaleDevices");

            migrationBuilder.DropColumn(
                name: "ReadHost",
                table: "ScaleDevices");

            migrationBuilder.DropColumn(
                name: "ReadPattern",
                table: "ScaleDevices");

            migrationBuilder.DropColumn(
                name: "ReadPort",
                table: "ScaleDevices");

            migrationBuilder.DropColumn(
                name: "Language",
                table: "Printers");

            migrationBuilder.DropColumn(
                name: "OpensDrawer",
                table: "Printers");

            migrationBuilder.DropColumn(
                name: "Settings",
                table: "FiscalDevices");
        }
    }
}
