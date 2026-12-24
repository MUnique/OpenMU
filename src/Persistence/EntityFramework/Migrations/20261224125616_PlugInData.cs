using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MUnique.OpenMU.Persistence.EntityFramework.Migrations
{
    /// <inheritdoc />
    public partial class PlugInData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PlugInDataInstallation",
                schema: "config",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PlugInId = table.Column<Guid>(type: "uuid", nullable: false),
                    DataVersion = table.Column<int>(type: "integer", nullable: false),
                    InstalledAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlugInDataInstallation", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PlugInDataOwnership",
                schema: "config",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PlugInId = table.Column<Guid>(type: "uuid", nullable: false),
                    LogicalKey = table.Column<string>(type: "text", nullable: false),
                    EntityType = table.Column<string>(type: "text", nullable: false),
                    EntityId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreationSequence = table.Column<int>(type: "integer", nullable: false),
                    IsAdopted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlugInDataOwnership", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PlugInDataInstallation_PlugInId",
                schema: "config",
                table: "PlugInDataInstallation",
                column: "PlugInId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlugInDataOwnership_EntityId",
                schema: "config",
                table: "PlugInDataOwnership",
                column: "EntityId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlugInDataOwnership_PlugInId_LogicalKey",
                schema: "config",
                table: "PlugInDataOwnership",
                columns: new[] { "PlugInId", "LogicalKey" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlugInDataInstallation",
                schema: "config");

            migrationBuilder.DropTable(
                name: "PlugInDataOwnership",
                schema: "config");
        }
    }
}
