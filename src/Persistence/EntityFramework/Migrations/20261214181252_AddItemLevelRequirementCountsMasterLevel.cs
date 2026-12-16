// <copyright file="20261214181252_AddItemLevelRequirementCountsMasterLevel.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

#nullable disable

namespace MUnique.OpenMU.Persistence.EntityFramework.Migrations
{
    using Microsoft.EntityFrameworkCore.Migrations;

    /// <inheritdoc />
    public partial class AddItemLevelRequirementCountsMasterLevel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Existing configurations count the master level, like new ones.
            migrationBuilder.AddColumn<bool>(
                name: "ItemLevelRequirementCountsMasterLevel",
                schema: "config",
                table: "GameConfiguration",
                type: "boolean",
                nullable: false,
                defaultValue: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ItemLevelRequirementCountsMasterLevel",
                schema: "config",
                table: "GameConfiguration");
        }
    }
}
