using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSyncDownload : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "LastDownloadAtUtc",
                table: "SyncStates",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LastDownloadError",
                table: "SyncStates",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TableHashes",
                table: "SyncStates",
                type: "text",
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LastDownloadAtUtc",
                table: "SyncStates");

            migrationBuilder.DropColumn(
                name: "LastDownloadError",
                table: "SyncStates");

            migrationBuilder.DropColumn(
                name: "TableHashes",
                table: "SyncStates");
        }
    }
}
