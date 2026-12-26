// <copyright file="20261214143528_WidenItemCraftingNumber.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

#nullable disable

namespace MUnique.OpenMU.Persistence.EntityFramework.Migrations
{
    using Microsoft.EntityFrameworkCore.Migrations;

    /// <summary>
    /// The number of an item crafting changes from a byte to a short.
    /// The column already is a smallint, so only the model changes and the existing values stay as they are.
    /// </summary>
    public partial class WidenItemCraftingNumber : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Nothing to change: the column already is a smallint.
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Nothing to change: the column already is a smallint.
        }
    }
}
