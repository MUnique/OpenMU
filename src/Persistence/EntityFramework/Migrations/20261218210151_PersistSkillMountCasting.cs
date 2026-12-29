using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MUnique.OpenMU.Persistence.EntityFramework.Migrations
{
    /// <inheritdoc />
    public partial class PersistSkillMountCasting : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsCastableOnMount",
                schema: "config",
                table: "Skill",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "Target",
                schema: "config",
                table: "AttributeRequirement",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Target",
                schema: "config",
                table: "AttributeRequirement",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsCastableOnMount",
                schema: "config",
                table: "Skill");

            migrationBuilder.DropColumn(
                name: "Target",
                schema: "config",
                table: "AttributeRequirement");

            migrationBuilder.DropColumn(
                name: "Target",
                schema: "config",
                table: "AttributeRequirement");
        }
    }
}
