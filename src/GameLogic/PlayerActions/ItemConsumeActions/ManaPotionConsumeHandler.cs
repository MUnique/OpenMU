// -----------------------------------------------------------------------
// <copyright file="ManaPotionConsumeHandler.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>
// -----------------------------------------------------------------------

namespace MUnique.OpenMU.GameLogic.PlayerActions.ItemConsumeActions;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.GameLogic.Attributes;

/// <summary>
/// Consume handler for potions which refills the players attribute <see cref="Stats.CurrentMana"/>.
/// </summary>
public abstract class ManaPotionConsumeHandler : RecoverConsumeHandlerPlugIn.ManaHealthConsumeHandlerPlugIn, IItemConsumeHandlerPlugIn
{
    /// <inheritdoc/>
    protected override AttributeDefinition MaximumAttribute => Stats.MaximumMana;

    /// <inheritdoc/>
    protected override AttributeDefinition CurrentAttribute => Stats.CurrentMana;

    /// <inheritdoc />
    public override object CreateDefaultConfig()
    {
        return new RecoverConsumeHandlerConfiguration
        {
            TotalRecoverPercentage = (this.Multiplier + 1) * 10,
            CooldownTime = TimeSpan.FromSeconds(0.5),
        };
    }

    /// <inheritdoc />
    protected override double CalculateTotalRecoverAmount(Player player, Item item, RecoverConsumeHandlerConfiguration configuration)
    {
        var itemValue = item.Definition?.Value ?? throw new InvalidOperationException("The consumed potion must have an item definition.");
        var baseRecoverAmount = Math.Max(0, (itemValue * 10) - player.Attributes![Stats.Level]);
        var recoverPercentage = configuration.TotalRecoverPercentage + (item.Level * configuration.RecoverPercentageIncreaseByPotionLevel);
        var maximumMana = player.Attributes![Stats.MaximumMana];
        return baseRecoverAmount + (maximumMana * recoverPercentage / 100.0);
    }
}