// <copyright file="ComplexPotionConsumeHandlerPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.ItemConsumeActions;

using MUnique.OpenMU.GameLogic.Views.Character;

/// <summary>
/// Abstract consume handler for complex potions which combines a <see cref="HealthPotionConsumeHandlerPlugIn"/> and a <see cref="ShieldPotionConsumeHandlerPlugIn"/>.
/// </summary>
public abstract class ComplexPotionConsumeHandlerPlugIn : BaseConsumeHandlerPlugIn
{
    private readonly HealthPotionConsumeHandlerPlugIn _healthPotionConsumeHandlerPlugIn;
    private readonly ShieldPotionConsumeHandlerPlugIn _shieldPotionConsumeHandlerPlugIn;

    /// <summary>
    /// Initializes a new instance of the <see cref="ComplexPotionConsumeHandlerPlugIn"/> class.
    /// </summary>
    /// <param name="healthPotionConsumeHandlerPlugIn">The health potion consume handler.</param>
    /// <param name="shieldPotionConsumeHandlerPlugIn">The shield potion consume handler.</param>
    /// <param name="healthRecoverPercentage">The percentage of maximum health used to calculate recovery.</param>
    /// <param name="shieldRecoverPercentage">The percentage of maximum shield used to calculate recovery.</param>
    protected ComplexPotionConsumeHandlerPlugIn(HealthPotionConsumeHandlerPlugIn healthPotionConsumeHandlerPlugIn, ShieldPotionConsumeHandlerPlugIn shieldPotionConsumeHandlerPlugIn, double healthRecoverPercentage, double shieldRecoverPercentage)
    {
        this._healthPotionConsumeHandlerPlugIn = healthPotionConsumeHandlerPlugIn ?? throw new ArgumentNullException(nameof(healthPotionConsumeHandlerPlugIn));
        this._shieldPotionConsumeHandlerPlugIn = shieldPotionConsumeHandlerPlugIn ?? throw new ArgumentNullException(nameof(shieldPotionConsumeHandlerPlugIn));

        ConfigureComplexRecovery(this._healthPotionConsumeHandlerPlugIn, healthRecoverPercentage);
        ConfigureComplexRecovery(this._shieldPotionConsumeHandlerPlugIn, shieldRecoverPercentage);
    }

    /// <inheritdoc />
    public override async ValueTask<bool> ConsumeItemAsync(Player player, Item item, Item? targetItem, FruitUsage fruitUsage)
    {
        if (await base.ConsumeItemAsync(player, item, targetItem, fruitUsage).ConfigureAwait(false))
        {
            await this._healthPotionConsumeHandlerPlugIn.RecoverAsync(player, item).ConfigureAwait(false);
            await this._shieldPotionConsumeHandlerPlugIn.RecoverAsync(player, item).ConfigureAwait(false);
            await player.ForEachWorldObserverAsync<IShowEffectPlugIn>(
                observer => observer.ShowEffectAsync(player, IShowEffectPlugIn.EffectType.ShieldPotion),
                true).ConfigureAwait(false);
            return true;
        }

        return false;
    }

    /// <inheritdoc />
    protected override bool CheckPreconditions(Player player, Item item)
    {
        return base.CheckPreconditions(player, item)
               && item.Definition is not null
               && player.PotionCooldownUntil <= DateTime.UtcNow;
    }

    private static void ConfigureComplexRecovery(RecoverConsumeHandlerPlugIn handler, double recoverPercentage)
    {
        var configuration = (RecoverConsumeHandlerConfiguration)handler.CreateDefaultConfig();
        configuration.TotalRecoverPercentage = recoverPercentage;
        configuration.RecoverPercentageIncreaseByPotionLevel = 0;
        SetSteps(configuration.RecoverSteps);
        SetSteps(configuration.RecoverStepsForItemLevelOne);
        handler.Configuration = configuration;
    }

    private static void SetSteps(ICollection<RecoverStep> steps)
    {
        steps.Clear();
        for (var index = 0; index < 4; index++)
        {
            steps.Add(new RecoverStep { Delay = TimeSpan.FromSeconds(1), RecoverPercentage = 25 });
        }
    }
}