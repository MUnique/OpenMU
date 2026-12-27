using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MUnique.OpenMU.Persistence.EntityFramework.Migrations
{
    /// <summary>
    /// Adds the values of the damage calculation. Existing configurations get the values which were hard-coded before.
    /// </summary>
    public partial class AddDamageValues : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "ExcellentDamageMultiplier",
                schema: "config",
                table: "GameConfiguration",
                type: "double precision",
                nullable: false,
                defaultValue: 1.2);

            migrationBuilder.AddColumn<int>(
                name: "MinimumDamageLevelDivisor",
                schema: "config",
                table: "GameConfiguration",
                type: "integer",
                nullable: false,
                defaultValue: 10);

            migrationBuilder.AddColumn<double>(
                name: "MinimumHitChance",
                schema: "config",
                table: "GameConfiguration",
                type: "double precision",
                nullable: false,
                defaultValue: 0.03);

            migrationBuilder.AddColumn<double>(
                name: "OverrateDamageMultiplier",
                schema: "config",
                table: "GameConfiguration",
                type: "double precision",
                nullable: false,
                defaultValue: 0.3);

            migrationBuilder.AddColumn<double>(
                name: "ClassicPvpDamageMultiplier",
                schema: "config",
                table: "DuelConfiguration",
                type: "double precision",
                nullable: false,
                defaultValue: 0.6);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ExcellentDamageMultiplier",
                schema: "config",
                table: "GameConfiguration");

            migrationBuilder.DropColumn(
                name: "MinimumDamageLevelDivisor",
                schema: "config",
                table: "GameConfiguration");

            migrationBuilder.DropColumn(
                name: "MinimumHitChance",
                schema: "config",
                table: "GameConfiguration");

            migrationBuilder.DropColumn(
                name: "OverrateDamageMultiplier",
                schema: "config",
                table: "GameConfiguration");

            migrationBuilder.DropColumn(
                name: "ClassicPvpDamageMultiplier",
                schema: "config",
                table: "DuelConfiguration");
        }
    }
}
