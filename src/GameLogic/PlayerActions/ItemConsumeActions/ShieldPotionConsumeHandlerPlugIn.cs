// -----------------------------------------------------------------------
// <copyright file="ShieldPotionConsumeHandlerPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>
// -----------------------------------------------------------------------

namespace MUnique.OpenMU.GameLogic.PlayerActions.ItemConsumeActions;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.Views.Character;

/// <summary>
/// Consume handler for shield potions, which recover the <see cref="Stats.CurrentShield"/>.
/// </summary>
public abstract class ShieldPotionConsumeHandlerPlugIn : RecoverConsumeHandlerPlugIn, IItemConsumeHandlerPlugIn
{
    /// <inheritdoc/>
    protected override AttributeDefinition MaximumAttribute => Stats.MaximumShield;

    /// <inheritdoc/>
    protected override AttributeDefinition CurrentAttribute => Stats.CurrentShield;

    /// <summary>
    /// Gets the recover percentage.
    /// </summary>
    protected abstract double RecoverPercentage { get; }

    /// <inheritdoc />
    public override async ValueTask<bool> ConsumeItemAsync(Player player, Item item, Item? targetItem, FruitUsage fruitUsage)
    {
        if (!await base.ConsumeItemAsync(player, item, targetItem, fruitUsage).ConfigureAwait(false))
        {
            return false;
        }

        await player.ForEachWorldObserverAsync<IShowEffectPlugIn>(
            observer => observer.ShowEffectAsync(player, IShowEffectPlugIn.EffectType.ShieldPotion),
            true).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc />
    public sealed override object CreateDefaultConfig()
    {
        return new RecoverConsumeHandlerConfiguration
        {
            TotalRecoverPercentage = this.RecoverPercentage,
            RecoverPercentageIncreaseByPotionLevel = 0,
            CooldownTime = TimeSpan.FromSeconds(0.5),
            RecoverSteps =
            {
                new RecoverStep
                {
                    Delay = TimeSpan.FromSeconds(1),
                    RecoverPercentage = 50,
                },
                new RecoverStep
                {
                    Delay = TimeSpan.FromSeconds(1),
                    RecoverPercentage = 50,
                },
            },
        };
    }
}