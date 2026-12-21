using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSyncUpload : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "LastUploadError",
                table: "SyncStates",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Error",
                table: "SyncOutboxEntries",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RetryAtUtc",
                table: "SyncOutboxEntries",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_SyncOutboxEntries_RetryAtUtc",
                table: "SyncOutboxEntries",
                column: "RetryAtUtc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SyncOutboxEntries_RetryAtUtc",
                table: "SyncOutboxEntries");

            migrationBuilder.DropColumn(
                name: "LastUploadError",
                table: "SyncStates");

            migrationBuilder.DropColumn(
                name: "Error",
                table: "SyncOutboxEntries");

            migrationBuilder.DropColumn(
                name: "RetryAtUtc",
                table: "SyncOutboxEntries");
        }
    }
}
