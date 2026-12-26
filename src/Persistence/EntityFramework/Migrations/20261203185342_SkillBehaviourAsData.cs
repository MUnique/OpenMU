using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MUnique.OpenMU.Persistence.EntityFramework.Migrations
{
    /// <inheritdoc />
    public partial class SkillBehaviourAsData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ExplosionSettingsId",
                schema: "config",
                table: "Skill",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RageSettingsId",
                schema: "config",
                table: "Skill",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "RageSkillSettings",
                schema: "config",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MaximumNumberOfTargets = table.Column<int>(type: "integer", nullable: false),
                    NumberOfHitsPerTarget = table.Column<int>(type: "integer", nullable: false),
                    DelayBetweenHits = table.Column<TimeSpan>(type: "interval", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RageSkillSettings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SkillExplosionSettings",
                schema: "config",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SkillId = table.Column<Guid>(type: "uuid", nullable: true),
                    Chance = table.Column<double>(type: "double precision", nullable: false),
                    DamageShare = table.Column<double>(type: "double precision", nullable: false),
                    Radius = table.Column<short>(type: "smallint", nullable: false),
                    Delay = table.Column<TimeSpan>(type: "interval", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SkillExplosionSettings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SkillExplosionSettings_Skill_SkillId",
                        column: x => x.SkillId,
                        principalSchema: "config",
                        principalTable: "Skill",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_Skill_ExplosionSettingsId",
                schema: "config",
                table: "Skill",
                column: "ExplosionSettingsId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Skill_RageSettingsId",
                schema: "config",
                table: "Skill",
                column: "RageSettingsId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SkillExplosionSettings_SkillId",
                schema: "config",
                table: "SkillExplosionSettings",
                column: "SkillId");

            migrationBuilder.AddForeignKey(
                name: "FK_Skill_RageSkillSettings_RageSettingsId",
                schema: "config",
                table: "Skill",
                column: "RageSettingsId",
                principalSchema: "config",
                principalTable: "RageSkillSettings",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Skill_SkillExplosionSettings_ExplosionSettingsId",
                schema: "config",
                table: "Skill",
                column: "ExplosionSettingsId",
                principalSchema: "config",
                principalTable: "SkillExplosionSettings",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Skill_RageSkillSettings_RageSettingsId",
                schema: "config",
                table: "Skill");

            migrationBuilder.DropForeignKey(
                name: "FK_Skill_SkillExplosionSettings_ExplosionSettingsId",
                schema: "config",
                table: "Skill");

            migrationBuilder.DropTable(
                name: "RageSkillSettings",
                schema: "config");

            migrationBuilder.DropTable(
                name: "SkillExplosionSettings",
                schema: "config");

            migrationBuilder.DropIndex(
                name: "IX_Skill_ExplosionSettingsId",
                schema: "config",
                table: "Skill");

            migrationBuilder.DropIndex(
                name: "IX_Skill_RageSettingsId",
                schema: "config",
                table: "Skill");

            migrationBuilder.DropColumn(
                name: "ExplosionSettingsId",
                schema: "config",
                table: "Skill");

            migrationBuilder.DropColumn(
                name: "RageSettingsId",
                schema: "config",
                table: "Skill");
        }
    }
}
