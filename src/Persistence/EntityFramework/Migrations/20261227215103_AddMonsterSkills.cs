using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MUnique.OpenMU.Persistence.EntityFramework.Migrations
{
    /// <inheritdoc />
    public partial class AddMonsterSkills : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MonsterSkill",
                schema: "config",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MagicEffectId = table.Column<Guid>(type: "uuid", nullable: true),
                    MonsterDefinitionId = table.Column<Guid>(type: "uuid", nullable: true),
                    Number = table.Column<short>(type: "smallint", nullable: false),
                    ChancePercent = table.Column<int>(type: "integer", nullable: false),
                    Radius = table.Column<byte>(type: "smallint", nullable: false),
                    IsAroundMonster = table.Column<bool>(type: "boolean", nullable: false),
                    MagicEffectChancePercent = table.Column<int>(type: "integer", nullable: false),
                    MagicEffectDuration = table.Column<TimeSpan>(type: "interval", nullable: true),
                    PushDistance = table.Column<byte>(type: "smallint", nullable: false),
                    PushChancePercent = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MonsterSkill", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MonsterSkill_MagicEffectDefinition_MagicEffectId",
                        column: x => x.MagicEffectId,
                        principalSchema: "config",
                        principalTable: "MagicEffectDefinition",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_MonsterSkill_MonsterDefinition_MonsterDefinitionId",
                        column: x => x.MonsterDefinitionId,
                        principalSchema: "config",
                        principalTable: "MonsterDefinition",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MonsterSkill_MagicEffectId",
                schema: "config",
                table: "MonsterSkill",
                column: "MagicEffectId");

            migrationBuilder.CreateIndex(
                name: "IX_MonsterSkill_MonsterDefinitionId",
                schema: "config",
                table: "MonsterSkill",
                column: "MonsterDefinitionId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MonsterSkill",
                schema: "config");
        }
    }
}
