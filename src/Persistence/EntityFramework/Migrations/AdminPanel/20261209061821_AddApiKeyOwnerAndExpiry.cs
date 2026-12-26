using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MUnique.OpenMU.Persistence.EntityFramework.Migrations.AdminPanel
{
    /// <inheritdoc />
    public partial class AddApiKeyOwnerAndExpiry : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiresAt",
                schema: "admin",
                table: "ApiKey",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                schema: "admin",
                table: "ApiKey",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ApiKey_OwnerUserId",
                schema: "admin",
                table: "ApiKey",
                column: "OwnerUserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ApiKey_OwnerUserId",
                schema: "admin",
                table: "ApiKey");

            migrationBuilder.DropColumn(
                name: "ExpiresAt",
                schema: "admin",
                table: "ApiKey");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                schema: "admin",
                table: "ApiKey");
        }
    }
}
