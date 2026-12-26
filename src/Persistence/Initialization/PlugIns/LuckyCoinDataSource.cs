// <copyright file="LuckyCoinDataSource.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.PlugIns;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.LuckyCoins;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.Initialization.Properties;

/// <summary>
/// Defines the default data of the <see cref="LuckyCoinFeaturePlugIn"/>: the lucky coin item and the attribute which
/// counts the registered coins of a character.
/// </summary>
internal sealed class LuckyCoinDataSource : IPlugInDataSource
{
    /// <summary>
    /// The item group of the lucky coin.
    /// </summary>
    internal const byte ItemGroup = 14;

    /// <summary>
    /// The item number of the lucky coin.
    /// </summary>
    internal const short ItemNumber = 100;

    /// <inheritdoc />
    public Guid PlugInId => typeof(LuckyCoinFeaturePlugIn).GUID;

    /// <inheritdoc />
    public int DataVersion => 1;

    /// <inheritdoc />
    public bool IsApplicable(PlugInDataContext context)
    {
        return context.InitializationKey == VersionSeasonSix.DataInitialization.Id;
    }

    /// <inheritdoc />
    public ValueTask DefineAsync(IPlugInDataScope scope)
    {
        var configuration = scope.Configuration;
        PlugInDataDefaults.EnsureAttribute(scope, Stats.RegisteredLuckyCoins);
        PlugInDataDefaults.EnsureItem(
            scope,
            ItemGroup,
            ItemNumber,
            $"item:{ItemGroup}:{ItemNumber}",
            created => ApplyItemDefaults(configuration, created));
        return default;
    }

    private static void ApplyItemDefaults(GameConfiguration configuration, ItemDefinition item)
    {
        item.Group = ItemGroup;
        item.Number = ItemNumber;
        item.Name = LocalizedString.FromResource(() => ItemNames.LuckyCoin);
        item.DropsFromMonsters = false;
        item.Durability = 255;
        item.Width = 1;
        item.Height = 1;
        item.StatProfile = configuration.ItemStatProfiles.FirstOrDefault(profile => profile.Name == ItemStatProfile.DefaultName)
            ?? throw new InvalidOperationException("The default item stat profile is missing. Initialize the item stat profiles before the plug-in data.");
    }
}
