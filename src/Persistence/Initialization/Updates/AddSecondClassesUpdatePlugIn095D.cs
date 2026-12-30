// <copyright file="AddSecondClassesUpdatePlugIn095D.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence.Initialization.CharacterClasses;
using MUnique.OpenMU.Persistence.Initialization.Items;
using MUnique.OpenMU.Persistence.Initialization.Version095d;
using MUnique.OpenMU.Persistence.Initialization.Version095d.Items;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Adds the content which the client of version 0.95d already supports, but the configuration didn't have:
/// the second classes of the dark wizard, dark knight and fairy elf, the quests of Sevina the Priestess
/// to reach them, the armors and weapons of the second classes and of the magic gladiator,
/// and the Summon Soldier skill of the fairy elf.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.AddSecondClassesUpdatePlugIn095D_Name), Description = nameof(PlugInResources.AddSecondClassesUpdatePlugIn095D_Description), ResourceType = typeof(PlugInResources))]
[Guid("8B402527-C077-4C14-B5C3-64AB5A174A4C")]
public class AddSecondClassesUpdatePlugIn095D : UpdatePlugInBase
{
    /// <summary>
    /// The plug in name.
    /// </summary>
    internal const string PlugInName = "Add the second classes";

    /// <summary>
    /// The plug in description.
    /// </summary>
    internal const string PlugInDescription = "Adds the content which the 0.95d client already supports: the Soul Master, Blade Knight and Muse Elf, the quests of Sevina the Priestess to reach them, the Storm Crow, Black Dragon, Dark Phoenix, Grand Soul, Divine and Thunder Hawk sets, the Celestial Bow, the Dragon Soul Staff, and the Summon Soldier skill of the Orb of Summoning +6. Existing content with the same numbers is left unchanged.";

    /// <inheritdoc />
    public override string DataInitializationKey => Version095d.DataInitialization.Id;

    /// <inheritdoc />
    public override string Name => PlugInName;

    /// <inheritdoc />
    public override string Description => PlugInDescription;

    /// <inheritdoc />
    /// <remarks>
    /// It's optional, because it changes the game play of existing servers.
    /// </remarks>
    public override bool IsMandatory => false;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2026, 12, 05, 0, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    public override int Version => 2;

    /// <inheritdoc />
    public override DateTime UpdatedAt => new(2026, 12, 30, 0, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    /// <remarks>
    /// The added classes and items get the game version, item stat profile and price definition like the existing ones,
    /// so these have to exist first.
    /// </remarks>
    public override IEnumerable<UpdateDependency> DependsOn =>
    [
        typeof(SetIntroducedGameVersionsPlugIn095d).GUID,
        typeof(AddItemStatProfilesUpdatePlugIn095D).GUID,
        typeof(AddItemPriceDefinitionsPlugIn095d).GUID,
    ];

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        new Version095d.CharacterClassInitialization(context, gameConfiguration).AddSecondClasses();
        new Weapons(context, gameConfiguration).AddSecondClassWeapons();
        new Armors(context, gameConfiguration).AddSecondClassArmors();
        new SkillsInitializer(context, gameConfiguration).AddSummonSoldier();
        FixElfSummonSkillRequirementsPlugInBase.Apply(gameConfiguration);
        Orbs.AllowSummonSoldier(gameConfiguration);

        if (!gameConfiguration.Items.Any(item => item is { Group: 14, Number: VersionSeasonSix.Items.Quest.ScrollOfEmperorNumber }))
        {
            new Quest(context, gameConfiguration).Initialize();
        }

        if (gameConfiguration.Monsters.FirstOrDefault(m => m.Number == 235) is { Quests.Count: 0 })
        {
            new Quests(context, gameConfiguration).Initialize();
        }

        SecondClassQualification.Apply(gameConfiguration);
        IntroducedGameVersions.Apply(gameConfiguration);
        ItemStatProfiles.Apply(context, gameConfiguration);
        new ItemPriceDefinitions(context, gameConfiguration).Initialize();
        return ValueTask.CompletedTask;
    }
}
