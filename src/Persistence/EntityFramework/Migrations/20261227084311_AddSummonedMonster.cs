using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MUnique.OpenMU.Persistence.EntityFramework.Migrations
{
    /// <inheritdoc />
    public partial class AddSummonedMonster : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SummonedMonsterId",
                schema: "config",
                table: "Skill",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Skill_SummonedMonsterId",
                schema: "config",
                table: "Skill",
                column: "SummonedMonsterId");

            migrationBuilder.AddForeignKey(
                name: "FK_Skill_MonsterDefinition_SummonedMonsterId",
                schema: "config",
                table: "Skill",
                column: "SummonedMonsterId",
                principalSchema: "config",
                principalTable: "MonsterDefinition",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Skill_MonsterDefinition_SummonedMonsterId",
                schema: "config",
                table: "Skill");

            migrationBuilder.DropIndex(
                name: "IX_Skill_SummonedMonsterId",
                schema: "config",
                table: "Skill");

            migrationBuilder.DropColumn(
                name: "SummonedMonsterId",
                schema: "config",
                table: "Skill");
        }
    }
}
