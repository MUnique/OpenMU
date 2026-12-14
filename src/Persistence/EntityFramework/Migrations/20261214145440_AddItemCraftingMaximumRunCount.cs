// <copyright file="20261214145440_AddItemCraftingMaximumRunCount.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

#nullable disable

namespace MUnique.OpenMU.Persistence.EntityFramework.Migrations
{
    using Microsoft.EntityFrameworkCore.Migrations;

    /// <inheritdoc />
    public partial class AddItemCraftingMaximumRunCount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Existing craftings keep running once.
            migrationBuilder.AddColumn<byte>(
                name: "MaximumRunCount",
                schema: "config",
                table: "ItemCrafting",
                type: "smallint",
                nullable: false,
                defaultValue: (byte)1);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MaximumRunCount",
                schema: "config",
                table: "ItemCrafting");
        }
    }
}
