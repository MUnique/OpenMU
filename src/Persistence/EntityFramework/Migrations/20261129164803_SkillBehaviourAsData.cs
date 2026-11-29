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
            migrationBuilder.AddColumn<double>(
                name: "ExplosionChance",
                schema: "config",
                table: "AreaSkillSettings",
                type: "double precision",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<double>(
                name: "ExplosionDamageShare",
                schema: "config",
                table: "AreaSkillSettings",
                type: "double precision",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<TimeSpan>(
                name: "ExplosionDelay",
                schema: "config",
                table: "AreaSkillSettings",
                type: "interval",
                nullable: false,
                defaultValue: new TimeSpan(0, 0, 0, 0, 0));

            migrationBuilder.AddColumn<short>(
                name: "ExplosionRadius",
                schema: "config",
                table: "AreaSkillSettings",
                type: "smallint",
                nullable: false,
                defaultValue: (short)0);

            migrationBuilder.AddColumn<int>(
                name: "MaximumNumberOfTargets",
                schema: "config",
                table: "AreaSkillSettings",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ExplosionChance",
                schema: "config",
                table: "AreaSkillSettings");

            migrationBuilder.DropColumn(
                name: "ExplosionDamageShare",
                schema: "config",
                table: "AreaSkillSettings");

            migrationBuilder.DropColumn(
                name: "ExplosionDelay",
                schema: "config",
                table: "AreaSkillSettings");

            migrationBuilder.DropColumn(
                name: "ExplosionRadius",
                schema: "config",
                table: "AreaSkillSettings");

            migrationBuilder.DropColumn(
                name: "MaximumNumberOfTargets",
                schema: "config",
                table: "AreaSkillSettings");
        }
    }
}
