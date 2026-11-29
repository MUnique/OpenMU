// <copyright file="MossMerchantPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns.MossMerchant;

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlugIns.PeriodicTasks;
using MUnique.OpenMU.GameLogic.Views.Character;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// The plug-in of the Moss the Gambler merchant: it spawns him on the timetable of its configuration and replaces the
/// purchase of a shop item with a reward of the item's category.
/// </summary>
/// <remarks>
/// He is spawned by the map spawn with the trigger <see cref="SpawnTrigger.ManuallyForEvent"/>, so editing the map
/// moves him; a server which starts during an appearance spawns him until its end. The purchase is inert for other
/// merchants and for items which are not configured as moss shop item.
/// </remarks>
[PlugIn]
[Display(Name = nameof(PlugInResources.MossMerchantPlugIn_Name), Description = nameof(PlugInResources.MossMerchantPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("477C42DE-C6BD-4435-BDD1-E39BE267F7CB")]
public class MossMerchantPlugIn : PeriodicTaskBasePlugIn<MossMerchantConfiguration, MossMerchantState>, INpcItemPurchasePlugIn, ISupportDefaultCustomConfiguration
{
    private readonly MossRewardGenerator _generator;
    private readonly ConditionalWeakTable<NpcItemPurchaseArgs, MossRewardItem> _rewardsToAnnounce = new();

    private MossMerchantConfiguration? _defaultConfiguration;

    /// <summary>
    /// Initializes a new instance of the <see cref="MossMerchantPlugIn"/> class.
    /// </summary>
    public MossMerchantPlugIn()
        : this(Rand.GetRandomizer())
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MossMerchantPlugIn"/> class.
    /// </summary>
    /// <param name="randomizer">The randomizer which tests pass explicitly.</param>
    internal MossMerchantPlugIn(IRandomizer randomizer)
    {
        this._generator = new MossRewardGenerator(randomizer);
    }

    /// <inheritdoc />
    public object CreateDefaultConfig()
    {
        return new MossMerchantConfiguration
        {
            PreStartMessageDelay = TimeSpan.Zero,
            TaskDuration = MossMerchantConfiguration.DefaultDuration,
            StartMessage = MossMerchantConfiguration.DefaultStartMessage,
            EndMessage = MossMerchantConfiguration.DefaultEndMessage,
            Timetable = MossMerchantConfiguration.DefaultTimetable.ToList(),
        };
    }

    /// <inheritdoc />
    public async ValueTask BeforePurchaseAsync(Player player, NonPlayerCharacter merchant, NpcItemPurchaseArgs eventArgs)
    {
        if (eventArgs.StoreItem.Definition is not { } shopItem
            || merchant.Definition.NpcWindow != NpcWindow.MossMerchant)
        {
            return;
        }

        var configuration = this.Configuration ?? this.GetDefaultConfiguration();
        var rewardGroup = configuration.RewardGroups.FirstOrDefault(group => group.MossItemGroup == shopItem.Group && group.MossItemNumber == shopItem.Number);
        if (rewardGroup is null)
        {
            return;
        }

        if (merchant.IsDisposed || merchant.IsDisposing)
        {
            // The merchant went away while the player had its window open.
            eventArgs.Cancel = true;
            return;
        }

        var reward = this._generator.Generate(player.GameContext.Configuration, rewardGroup, configuration.Defaults, out var selectedReward);
        if (reward is null || selectedReward is null)
        {
            player.Logger.LogWarning("The moss merchant has no reward for the shop item {shopItem}; check the reward group of the plug-in configuration.", shopItem);
            eventArgs.Cancel = true;
            await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.MossMerchantHasNoReward)).ConfigureAwait(false);
            return;
        }

        eventArgs.ReplacementItem = reward;
        eventArgs.Price = configuration.Price;
        if (selectedReward.Announce)
        {
            this._rewardsToAnnounce.Add(eventArgs, selectedReward);
        }
    }

    /// <inheritdoc />
    public async ValueTask AfterPurchaseAsync(Player player, NonPlayerCharacter merchant, NpcItemPurchaseArgs eventArgs, Item boughtItem)
    {
        if (!this._rewardsToAnnounce.TryGetValue(eventArgs, out _))
        {
            return;
        }

        this._rewardsToAnnounce.Remove(eventArgs);
        await player.GameContext.ShowGlobalLocalizedMessageAsync(MessageType.GoldenCenter, nameof(PlayerMessage.MossMerchantRareReward), player.Name).ConfigureAwait(false);
        await player.ForEachWorldObserverAsync<IShowItemDropEffectPlugIn>(p => p.ShowEffectAsync(ItemDropEffect.Fireworks, player.Position), true).ConfigureAwait(false);
    }

    /// <inheritdoc />
    protected override bool IsItTimeToStart(IGameContext gameContext)
    {
        return base.IsItTimeToStart(gameContext)
            || this.Configuration?.GetActiveWindowEndUtc(DateTime.UtcNow, gameContext.ServerTimeZone) is not null;
    }

    /// <inheritdoc />
    protected override MossMerchantState CreateState(IGameContext gameContext)
    {
        return new MossMerchantState(gameContext);
    }

    /// <inheritdoc />
    protected override ValueTask OnPrepareEventAsync(MossMerchantState state)
    {
        return default;
    }

    /// <inheritdoc />
    protected override ValueTask OnPreparedAsync(MossMerchantState state)
    {
        return default;
    }

    /// <inheritdoc />
    protected override async ValueTask OnStartedAsync(MossMerchantState state)
    {
        var configuration = this.Configuration!;
        var logger = state.Context.LoggerFactory.CreateLogger(this.GetType());
        if (state.Merchants.Count > 0)
        {
            return;
        }

        if (configuration.GetActiveWindowEndUtc(DateTime.UtcNow, state.Context.ServerTimeZone) is { } windowEnd)
        {
            state.NextRunUtc = windowEnd;
        }

        var definition = state.Context.Configuration.Monsters.FirstOrDefault(m => m.Number == configuration.MerchantNumber && m.IsActive);
        if (definition is null)
        {
            logger.LogWarning("The moss merchant {merchantNumber} doesn't exist or is not active; nothing can be spawned.", configuration.MerchantNumber);
            return;
        }

        var spawnAreas = state.Context.Configuration.Maps
            .Where(map => map.IsActive)
            .SelectMany(map => map.MonsterSpawns)
            .Where(spawn => spawn.SpawnTrigger == SpawnTrigger.ManuallyForEvent && spawn.MonsterDefinition?.Number == configuration.MerchantNumber)
            .ToList();
        if (spawnAreas.Count == 0)
        {
            logger.LogWarning("The moss merchant {merchantNumber} has no spawn with the trigger {trigger}; nothing can be spawned.", configuration.MerchantNumber, SpawnTrigger.ManuallyForEvent);
            return;
        }

        foreach (var spawnArea in spawnAreas)
        {
            for (var i = 0; i < spawnArea.Quantity; i++)
            {
                await this.SpawnMerchantAsync(state, definition, spawnArea, i, logger).ConfigureAwait(false);
            }
        }

        if (state.Merchants.Count > 0)
        {
            await state.Context.SendGlobalNotificationAsync(GetMessage(configuration.StartMessage, MossMerchantConfiguration.DefaultStartMessage)).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    protected override async ValueTask OnFinishedAsync(MossMerchantState state)
    {
        var logger = state.Context.LoggerFactory.CreateLogger(this.GetType());
        var hadMerchants = state.Merchants.Count > 0;
        foreach (var merchant in state.Merchants.ToList())
        {
            await merchant.CurrentMap.RemoveAsync(merchant).ConfigureAwait(false);
            await merchant.DisposeAsync().ConfigureAwait(false);
            logger.LogDebug("The moss merchant {merchant} has been removed from {map}.", merchant, merchant.CurrentMap.Definition);
        }

        state.Merchants.Clear();

        if (hadMerchants)
        {
            await state.Context.SendGlobalNotificationAsync(GetMessage(this.Configuration?.EndMessage ?? default, MossMerchantConfiguration.DefaultEndMessage)).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Gets the configured message, or the default message if none is configured.
    /// </summary>
    private static LocalizedString GetMessage(LocalizedString configured, LocalizedString defaultMessage)
    {
        return string.IsNullOrEmpty(configured.ValueInNeutralLanguage) ? defaultMessage : configured;
    }

    /// <summary>
    /// Gets the default configuration, created only once.
    /// </summary>
    /// <returns>The default configuration.</returns>
    private MossMerchantConfiguration GetDefaultConfiguration()
    {
        return this._defaultConfiguration ??= (MossMerchantConfiguration)this.CreateDefaultConfig();
    }

    private async ValueTask SpawnMerchantAsync(MossMerchantState state, MonsterDefinition definition, MonsterSpawnArea spawnArea, int spawnIndex, ILogger logger)
    {
        if (spawnArea.GameMap is not { } mapDefinition
            || await state.Context.GetMapAsync((ushort)mapDefinition.Number).ConfigureAwait(false) is not { } map)
        {
            logger.LogWarning("The map of the spawn {spawnArea} of the moss merchant could not be created.", spawnArea);
            return;
        }

        NonPlayerCharacter merchant = definition.MerchantStore is null
            ? new NonPlayerCharacter(spawnArea, definition, map)
            : new MerchantNpc(spawnArea, definition, map, logger);
        merchant.SpawnIndex = spawnIndex;
        merchant.Initialize();
        await map.AddAsync(merchant).ConfigureAwait(false);
        merchant.OnSpawn();
        state.Merchants.Add(merchant);
        logger.LogDebug("The moss merchant {merchant} has been created on {map}.", merchant, map.Definition);
    }
}
