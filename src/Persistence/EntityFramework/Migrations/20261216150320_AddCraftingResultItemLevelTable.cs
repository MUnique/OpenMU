using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MUnique.OpenMU.Persistence.EntityFramework.Migrations
{
    /// <inheritdoc />
    public partial class AddCraftingResultItemLevelTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ResultItemLevelTableId",
                schema: "config",
                table: "SimpleCraftingSettings",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_SimpleCraftingSettings_ResultItemLevelTableId",
                schema: "config",
                table: "SimpleCraftingSettings",
                column: "ResultItemLevelTableId");

            migrationBuilder.AddForeignKey(
                name: "FK_SimpleCraftingSettings_WeightedValueTable_ResultItemLevelTa~",
                schema: "config",
                table: "SimpleCraftingSettings",
                column: "ResultItemLevelTableId",
                principalSchema: "config",
                principalTable: "WeightedValueTable",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SimpleCraftingSettings_WeightedValueTable_ResultItemLevelTa~",
                schema: "config",
                table: "SimpleCraftingSettings");

            migrationBuilder.DropIndex(
                name: "IX_SimpleCraftingSettings_ResultItemLevelTableId",
                schema: "config",
                table: "SimpleCraftingSettings");

            migrationBuilder.DropColumn(
                name: "ResultItemLevelTableId",
                schema: "config",
                table: "SimpleCraftingSettings");
        }
    }
}
