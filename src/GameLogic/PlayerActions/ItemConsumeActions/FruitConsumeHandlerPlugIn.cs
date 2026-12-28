// <copyright file="FruitConsumeHandlerPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.ItemConsumeActions;

using System.Runtime.InteropServices;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.Views.Character;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Implementation of a consume handler for fruits.
/// </summary>
[Guid("151E4292-96FE-4FF5-A51B-060B510D3DF8")]
[PlugIn]
[Display(Name = nameof(PlugInResources.FruitConsumeHandlerPlugIn_Name), Description = nameof(PlugInResources.FruitConsumeHandlerPlugIn_Description), ResourceType = typeof(PlugInResources))]
public class FruitConsumeHandlerPlugIn : BaseConsumeHandlerPlugIn, ISupportCustomConfiguration<FruitConsumeHandlerConfiguration>, ISupportDefaultCustomConfiguration
{
    /// <inheritdoc />
    public override ItemIdentifier Key => ItemConstants.Fruits;

    /// <inheritdoc />
    public FruitConsumeHandlerConfiguration? Configuration { get; set; }

    /// <inheritdoc />
    public object CreateDefaultConfig() => new FruitConsumeHandlerConfiguration();

    /// <inheritdoc />
    public override async ValueTask<bool> ConsumeItemAsync(Player player, Item item, Item? targetItem, FruitUsage fruitUsage)
    {
        if (!this.CheckPreconditions(player, item))
        {
            return false;
        }

        var configuration = this.Configuration ??= new FruitConsumeHandlerConfiguration();
        var isAdding = fruitUsage != FruitUsage.RemovePoints;
        var statAttribute = this.GetStatAttribute(item);
        if (player.Level < configuration.MinimumLevel || item.Level > 4)
        {
            await player.InvokeViewPlugInAsync<IFruitConsumptionResponsePlugIn>(
                p => p.ShowResponseAsync(isAdding ? FruitConsumptionResult.PlusPrevented : FruitConsumptionResult.MinusPrevented, 0, statAttribute)).ConfigureAwait(false);
            return false;
        }

        var statAttributeDefinition = player.SelectedCharacter!.CharacterClass?.StatAttributes.FirstOrDefault(a =>
            a.IncreasableByPlayer && a.Attribute == statAttribute);
        if (statAttributeDefinition is null)
        {
            await player.InvokeViewPlugInAsync<IFruitConsumptionResponsePlugIn>(
                p => p.ShowResponseAsync(isAdding ? FruitConsumptionResult.PlusPrevented : FruitConsumptionResult.MinusPrevented, 0, statAttribute)).ConfigureAwait(false);
            return false;
        }

        if (player.Inventory!.EquippedItems.Any())
        {
            await player.InvokeViewPlugInAsync<IFruitConsumptionResponsePlugIn>(p => p.ShowResponseAsync(FruitConsumptionResult.PreventedByEquippedItems, 0, statAttribute)).ConfigureAwait(false);
            return false;
        }

        var maximumPoints = player.SelectedCharacter.GetMaximumFruitPoints();
        var usedPoints = isAdding ? player.SelectedCharacter.UsedFruitPoints : player.SelectedCharacter.UsedNegFruitPoints;
        var maximumRemainingPoints = maximumPoints - usedPoints;

        if (maximumRemainingPoints <= 0)
        {
            await player.InvokeViewPlugInAsync<IFruitConsumptionResponsePlugIn>(p => p.ShowResponseAsync(isAdding ? FruitConsumptionResult.PlusPreventedByMaximum : FruitConsumptionResult.MinusPreventedByMaximum, 0, statAttribute)).ConfigureAwait(false);
            return false;
        }

        // A stat at its maximum can't keep more points, so the fruit and its allowance aren't spent.
        var pointsUntilMaximum = isAdding && statAttributeDefinition.Attribute?.MaximumValue is { } maximumValue
            ? (int)(maximumValue - player.Attributes![statAttribute])
            : int.MaxValue;
        if (pointsUntilMaximum <= 0)
        {
            await player.InvokeViewPlugInAsync<IFruitConsumptionResponsePlugIn>(p => p.ShowResponseAsync(FruitConsumptionResult.PlusPreventedByMaximum, 0, statAttribute)).ConfigureAwait(false);
            return false;
        }

        if (!isAdding && player.Attributes![statAttribute] <= statAttributeDefinition.BaseValue)
        {
            await player.InvokeViewPlugInAsync<IFruitConsumptionResponsePlugIn>(p => p.ShowResponseAsync(FruitConsumptionResult.MinusPreventedByDefault, 0, statAttribute)).ConfigureAwait(false);
            return false;
        }

        if (Rand.NextRandomBool(configuration.GetSuccessPercent(usedPoints, maximumPoints)))
        {
            var selectedPoints = FruitConsumeHandlerConfiguration.SelectPoints(isAdding ? configuration.AddedPoints : configuration.RemovedPoints, maximum => Rand.NextInt(0, maximum));
            var randomPoints = (byte)Math.Min(Math.Min(maximumRemainingPoints, pointsUntilMaximum), selectedPoints);
            if (isAdding)
            {
                player.Attributes![statAttribute] += randomPoints;
                player.SelectedCharacter.UsedFruitPoints += randomPoints;
                await player.InvokeViewPlugInAsync<IFruitConsumptionResponsePlugIn>(p => p.ShowResponseAsync(FruitConsumptionResult.PlusSuccess, randomPoints, statAttribute)).ConfigureAwait(false);
            }
            else
            {
                player.Attributes![statAttribute] -= randomPoints;
                player.SelectedCharacter.UsedNegFruitPoints += randomPoints;

                // The removed points can be spent again, like the client shows it.
                player.SelectedCharacter.LevelUpPoints += randomPoints;
                await player.InvokeViewPlugInAsync<IFruitConsumptionResponsePlugIn>(p => p.ShowResponseAsync(FruitConsumptionResult.MinusSuccess, randomPoints, statAttribute)).ConfigureAwait(false);
            }
        }
        else
        {
            await player.InvokeViewPlugInAsync<IFruitConsumptionResponsePlugIn>(p => p.ShowResponseAsync(isAdding ? FruitConsumptionResult.PlusFailed : FruitConsumptionResult.MinusFailed, 0, statAttribute)).ConfigureAwait(false);
        }

        await this.ConsumeSourceItemAsync(player, item).ConfigureAwait(false);
        return true;
    }

    private AttributeDefinition GetStatAttribute(Item item)
    {
        return item.Level switch
        {
            0 => Stats.BaseEnergy,
            1 => Stats.BaseVitality,
            2 => Stats.BaseAgility,
            3 => Stats.BaseStrength,
            4 => Stats.BaseLeadership,
            _ => throw new ArgumentException($"Invalid item level {item.Level}"),
        };
    }
}