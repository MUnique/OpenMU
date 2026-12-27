using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MUnique.OpenMU.Persistence.EntityFramework.Migrations
{
    /// <summary>
    /// Adds values of the drops, the hero states, the party, the personal store and the jewel mixes. Existing configurations get the values which were hard-coded before.
    /// </summary>
    public partial class AddGameValues : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CombineFeePerTenJewels",
                schema: "config",
                table: "JewelMix",
                type: "integer",
                nullable: false,
                defaultValue: 500000);

            migrationBuilder.AddColumn<int>(
                name: "DismantleFee",
                schema: "config",
                table: "JewelMix",
                type: "integer",
                nullable: false,
                defaultValue: 1000000);

            migrationBuilder.AddColumn<int>(
                name: "BaseMoneyDrop",
                schema: "config",
                table: "GameConfiguration",
                type: "integer",
                nullable: false,
                defaultValue: 7);

            migrationBuilder.AddColumn<TimeSpan>(
                name: "HeroStateDuration",
                schema: "config",
                table: "GameConfiguration",
                type: "interval",
                nullable: false,
                defaultValue: new TimeSpan(0, 1, 0, 0, 0));

            migrationBuilder.AddColumn<byte>(
                name: "ItemDropLevelGap",
                schema: "config",
                table: "GameConfiguration",
                type: "smallint",
                nullable: false,
                defaultValue: (byte)12);

            migrationBuilder.AddColumn<int>(
                name: "MinimumSetPartySize",
                schema: "config",
                table: "GameConfiguration",
                type: "integer",
                nullable: false,
                defaultValue: 3);

            migrationBuilder.AddColumn<int>(
                name: "PersonalStoreMinimumLevel",
                schema: "config",
                table: "GameConfiguration",
                type: "integer",
                nullable: false,
                defaultValue: 6);

            migrationBuilder.AddColumn<TimeSpan>(
                name: "PlayerKillerStateDuration",
                schema: "config",
                table: "GameConfiguration",
                type: "interval",
                nullable: false,
                defaultValue: new TimeSpan(0, 3, 0, 0, 0));

            migrationBuilder.AddColumn<int>(
                name: "SkillDropChancePercent",
                schema: "config",
                table: "GameConfiguration",
                type: "integer",
                nullable: false,
                defaultValue: 50);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CombineFeePerTenJewels",
                schema: "config",
                table: "JewelMix");

            migrationBuilder.DropColumn(
                name: "DismantleFee",
                schema: "config",
                table: "JewelMix");

            migrationBuilder.DropColumn(
                name: "BaseMoneyDrop",
                schema: "config",
                table: "GameConfiguration");

            migrationBuilder.DropColumn(
                name: "HeroStateDuration",
                schema: "config",
                table: "GameConfiguration");

            migrationBuilder.DropColumn(
                name: "ItemDropLevelGap",
                schema: "config",
                table: "GameConfiguration");

            migrationBuilder.DropColumn(
                name: "MinimumSetPartySize",
                schema: "config",
                table: "GameConfiguration");

            migrationBuilder.DropColumn(
                name: "PersonalStoreMinimumLevel",
                schema: "config",
                table: "GameConfiguration");

            migrationBuilder.DropColumn(
                name: "PlayerKillerStateDuration",
                schema: "config",
                table: "GameConfiguration");

            migrationBuilder.DropColumn(
                name: "SkillDropChancePercent",
                schema: "config",
                table: "GameConfiguration");
        }
    }
}
