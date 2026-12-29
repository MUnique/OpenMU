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

            migrationBuilder.Sql("""
                UPDATE config."AttributeRequirement"
                SET "Target" = 2
                WHERE "SkillId" IS NOT NULL
                  AND "AttributeId" IN (
                      '560931AD-0901-4342-B7F4-FD2E2FCC0563',
                      '35E04272-63F3-4EBB-8FB5-EF2128DDB9F6',
                      '12956B45-007C-453A-AE1F-36475B8CEBBF');
                """);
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
        }
    }
}
