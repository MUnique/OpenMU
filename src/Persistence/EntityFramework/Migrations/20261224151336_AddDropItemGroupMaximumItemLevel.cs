using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MUnique.OpenMU.Persistence.EntityFramework.Migrations
{
    /// <inheritdoc />
    public partial class AddDropItemGroupMaximumItemLevel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte>(
                name: "MaximumItemLevel",
                schema: "config",
                table: "ItemDropItemGroup",
                type: "smallint",
                nullable: true);

            migrationBuilder.AddColumn<byte>(
                name: "MaximumItemLevel",
                schema: "config",
                table: "DropItemGroup",
                type: "smallint",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MaximumItemLevel",
                schema: "config",
                table: "ItemDropItemGroup");

            migrationBuilder.DropColumn(
                name: "MaximumItemLevel",
                schema: "config",
                table: "DropItemGroup");
        }
    }
}
