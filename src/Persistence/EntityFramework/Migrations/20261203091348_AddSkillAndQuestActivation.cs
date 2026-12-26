using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MUnique.OpenMU.Persistence.EntityFramework.Migrations
{
    /// <summary>
    /// Adds the active flags and the game version which introduced them to the skills and quests.
    /// Existing entries stay active, and their version is unknown.
    /// </summary>
    public partial class AddSkillAndQuestActivation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "IntroducedIn",
                schema: "config",
                table: "Skill",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                schema: "config",
                table: "Skill",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "IntroducedIn",
                schema: "config",
                table: "QuestDefinition",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                schema: "config",
                table: "QuestDefinition",
                type: "boolean",
                nullable: false,
                defaultValue: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IntroducedIn",
                schema: "config",
                table: "Skill");

            migrationBuilder.DropColumn(
                name: "IsActive",
                schema: "config",
                table: "Skill");

            migrationBuilder.DropColumn(
                name: "IntroducedIn",
                schema: "config",
                table: "QuestDefinition");

            migrationBuilder.DropColumn(
                name: "IsActive",
                schema: "config",
                table: "QuestDefinition");
        }
    }
}
