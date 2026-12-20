// <copyright file="PlugInConfigurationDefaults.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.MiniGames.Doppelganger;
using MUnique.OpenMU.GameLogic.MiniGames.Kanturu;
using MUnique.OpenMU.GameLogic.PlayerActions.ItemConsumeActions;
using MUnique.OpenMU.GameLogic.PlayerShopCurrencies;
using MUnique.OpenMU.GameLogic.PlugIns.InitialItems;
using MUnique.OpenMU.GameLogic.PlugIns.PeriodicTasks;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Creates the default custom configurations of the game logic plug-ins, including those whose defaults reference
/// rows of the <see cref="GameConfiguration"/>.
/// </summary>
/// <remarks>
/// Initialization and the reset in the admin panel use this implementation, so that both produce the same defaults.
/// </remarks>
public sealed class PlugInConfigurationDefaults : IPlugInConfigurationDefaults
{
    /// <inheritdoc />
    public object? CreateDefaultConfiguration(Type plugInType, GameConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(plugInType);
        ArgumentNullException.ThrowIfNull(configuration);

        if (plugInType == typeof(InitialItemsPlugIn))
        {
            return InitialItemsPlugIn.CreateDefaultItemsConfiguration(configuration);
        }

        if (plugInType == typeof(DoppelgangerFeaturePlugIn))
        {
            return DoppelgangerEventDefinition.CreateDefault(configuration);
        }

        if (plugInType == typeof(PlayerShopCurrenciesFeaturePlugIn))
        {
            return CreatePlayerShopCurrenciesConfiguration(configuration);
        }

        if (plugInType.IsAssignableTo(typeof(NpcTalkPlugInBase)))
        {
            var npcTalkPlugIn = (NpcTalkPlugInBase)Activator.CreateInstance(plugInType)!;
            return npcTalkPlugIn.CreateDefaultConfig(configuration);
        }

        if (plugInType == typeof(KanturuStartPlugIn))
        {
            var kanturuConfiguration = KanturuStartConfiguration.Default;
            kanturuConfiguration.EventDefinition = KanturuEventDefinition.CreateDefault(configuration);
            return kanturuConfiguration;
        }

        if (!typeof(ISupportDefaultCustomConfiguration).IsAssignableFrom(plugInType)
            || plugInType.GetConstructor(Type.EmptyTypes) is null)
        {
            return null;
        }

        if (plugInType == typeof(BlessJewelConsumeHandlerPlugIn))
        {
            return CreateBlessJewelConfiguration(configuration);
        }

        var plugIn = (ISupportDefaultCustomConfiguration)Activator.CreateInstance(plugInType)!;
        return plugIn.CreateDefaultConfig();
    }

    private static BlessJewelConsumeHandlerPlugInConfiguration CreateBlessJewelConfiguration(GameConfiguration configuration)
    {
        var result = new BlessJewelConsumeHandlerPlugInConfiguration
        {
            MaximumLevel = 5,
            MinimumLevel = 0,
            SuccessRatePercentage = 100,
            SuccessRateBonusWithLuckPercentage = 0,
            ResetToLevel0WhenFailMinLevel = 0,
        };

        if (configuration.Items.FirstOrDefault(item => item is { Group: 13, Number: 37 }) is { } fenrir)
        {
            result.RepairTargetItems.Add(fenrir);
        }

        return result;
    }

    private static PlayerShopCurrenciesConfiguration CreatePlayerShopCurrenciesConfiguration(GameConfiguration configuration)
    {
        var result = new PlayerShopCurrenciesConfiguration();
        ItemIdentifier[] jewels =
        [
            ItemConstants.JewelOfBless,
            ItemConstants.JewelOfSoul,
            ItemConstants.JewelOfChaos,
            ItemConstants.JewelOfCreation,
            ItemConstants.JewelOfLife,
        ];

        foreach (var jewel in jewels)
        {
            if (configuration.Items.FirstOrDefault(item => item.Group == jewel.Group && item.Number == jewel.Number) is { } definition)
            {
                result.PriceItems.Add(definition);
            }
        }

        return result;
    }
}
