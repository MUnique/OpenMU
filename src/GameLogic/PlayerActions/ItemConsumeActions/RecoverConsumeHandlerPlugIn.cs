// <copyright file="RecoverConsumeHandlerPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.ItemConsumeActions;

using System.Runtime.CompilerServices;
using System.Threading;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Consume handler which can recover attributes.
/// </summary>
public abstract class RecoverConsumeHandlerPlugIn : BaseConsumeHandlerPlugIn, ISupportCustomConfiguration<RecoverConsumeHandlerConfiguration>, ISupportDefaultCustomConfiguration
{
    private static readonly ConditionalWeakTable<Player, PendingRecoverySteps> PendingRecoveries = new();

    /// <summary>
    /// Gets or sets the configuration.
    /// </summary>
    public RecoverConsumeHandlerConfiguration? Configuration { get; set; }

    /// <summary>
    /// Gets the attribute which contains the value which should get recovered.
    /// </summary>
    protected abstract AttributeDefinition CurrentAttribute { get; }

    /// <summary>
    /// Gets the attribute which contains the maximum value of the <see cref="CurrentAttribute"/>.
    /// </summary>
    protected abstract AttributeDefinition MaximumAttribute { get; }

    /// <inheritdoc/>
    public override async ValueTask<bool> ConsumeItemAsync(Player player, Item item, Item? targetItem, FruitUsage fruitUsage)
    {
        if (await base.ConsumeItemAsync(player, item, targetItem, fruitUsage).ConfigureAwait(false))
        {
            await this.RecoverAsync(player, item).ConfigureAwait(false);
            return true;
        }

        return false;
    }

    /// <inheritdoc />
    public abstract object CreateDefaultConfig();

    /// <summary>
    /// Recovers the attributes of the specified player.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="item">The item.</param>
    internal async ValueTask RecoverAsync(Player player, Item item)
    {
        if (player.Attributes is null)
        {
            return;
        }

        var configuration = this.Configuration ??= (RecoverConsumeHandlerConfiguration)this.CreateDefaultConfig();

        var totalRecoverAmount = this.CalculateTotalRecoverAmount(player, item, configuration);
        var recoverSteps = this.GetRecoverSteps(item, configuration);
        AdvancePendingRecoveries(player, this.CurrentAttribute);
        if (recoverSteps.Count == 0)
        {
            player.Attributes[this.CurrentAttribute] = (uint)Math.Min(player.Attributes[this.MaximumAttribute], player.Attributes[this.CurrentAttribute] + totalRecoverAmount);
            await this.OnAfterRecoverAsync(player).ConfigureAwait(false);
        }
        else
        {
            _ = this.RecoverByStepsAsync(player, recoverSteps, totalRecoverAmount, DateTime.UtcNow);
        }

        player.PotionCooldownUntil = DateTime.UtcNow.Add(this.Configuration.CooldownTime);
    }

    /// <inheritdoc />
    protected override bool CheckPreconditions(Player player, Item item)
    {
        return base.CheckPreconditions(player, item)
               && player.PotionCooldownUntil <= DateTime.UtcNow;
    }

    /// <summary>
    /// Called after the attribute was recovered. Can be handled to update
    /// the view.
    /// </summary>
    /// <param name="player">The player.</param>
    protected virtual ValueTask OnAfterRecoverAsync(Player player)
    {
        return default;
    }

    /// <summary>
    /// Calculates the total amount recovered by this potion.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="item">The consumed item.</param>
    /// <param name="configuration">The recovery configuration.</param>
    /// <returns>The total recovery amount.</returns>
    protected virtual double CalculateTotalRecoverAmount(Player player, Item item, RecoverConsumeHandlerConfiguration configuration)
    {
        var recoverPercentage = configuration.TotalRecoverPercentage + (item.Level * configuration.RecoverPercentageIncreaseByPotionLevel);
        return player.Attributes![this.MaximumAttribute] * recoverPercentage / 100.0;
    }

    /// <summary>
    /// Gets the recovery steps for the consumed item.
    /// </summary>
    /// <param name="item">The consumed item.</param>
    /// <param name="configuration">The recovery configuration.</param>
    /// <returns>The recovery steps.</returns>
    protected virtual ICollection<RecoverStep> GetRecoverSteps(Item item, RecoverConsumeHandlerConfiguration configuration)
    {
        return item.Level == 1 && configuration.RecoverStepsForItemLevelOne.Count > 0
            ? configuration.RecoverStepsForItemLevelOne
            : configuration.RecoverSteps;
    }

    private static void AdvancePendingRecoveries(Player player, AttributeDefinition attribute)
    {
        if (PendingRecoveries.TryGetValue(player, out var pendingRecoveries))
        {
            pendingRecoveries.Advance(attribute);
        }
    }

    private async Task RecoverByStepsAsync(Player player, ICollection<RecoverStep> recoverSteps, double totalRecoverAmount, DateTime startedAt)
    {
        var nextStepAt = startedAt;
        foreach (var step in recoverSteps)
        {
            if (!player.IsAlive
                || player.Attributes is not { } playerAttributes
                || playerAttributes[this.CurrentAttribute] >= playerAttributes[this.MaximumAttribute])
            {
                break;
            }

            nextStepAt = nextStepAt.Add(TimeSpan.FromMilliseconds(step.Delay.TotalMilliseconds));
            var pendingRecoveries = PendingRecoveries.GetValue(player, _ => new PendingRecoverySteps());
            var advanceSignal = pendingRecoveries.Register(this.CurrentAttribute);
            try
            {
                var delay = nextStepAt - DateTime.UtcNow;
                if (delay > TimeSpan.Zero)
                {
                    using var cancellationTokenSource = new CancellationTokenSource();
                    var delayTask = Task.Delay(delay, cancellationTokenSource.Token);
                    if (await Task.WhenAny(delayTask, advanceSignal.Task).ConfigureAwait(false) == delayTask)
                    {
                        await delayTask.ConfigureAwait(false);
                    }
                    else
                    {
                        await cancellationTokenSource.CancelAsync().ConfigureAwait(false);
                    }
                }
            }
            finally
            {
                pendingRecoveries.Unregister(this.CurrentAttribute, advanceSignal);
            }

            if (!player.IsAlive
                || player.Attributes is not { } attributes
                || attributes[this.CurrentAttribute] >= attributes[this.MaximumAttribute])
            {
                break;
            }

            var recoverAmount = totalRecoverAmount * (step.RecoverPercentage / 100.0);
            attributes[this.CurrentAttribute] = (uint)Math.Min(attributes[this.MaximumAttribute], attributes[this.CurrentAttribute] + recoverAmount);
            await this.OnAfterRecoverAsync(player).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// The base class for health and mana.
    /// </summary>
    public abstract class ManaHealthConsumeHandlerPlugIn : RecoverConsumeHandlerPlugIn
    {
        /// <summary>
        /// Gets the multiplier of 50 for the additional recover.
        /// </summary>
        protected abstract int Multiplier { get; }

        /// <inheritdoc />
        public override object CreateDefaultConfig()
        {
            return new RecoverConsumeHandlerConfiguration
            {
                TotalRecoverPercentage = (this.Multiplier + 1) * 10,
                RecoverPercentageIncreaseByPotionLevel = 5,
                CooldownTime = TimeSpan.FromSeconds(0.5),
                RecoverStepsForItemLevelOne =
                {
                    new RecoverStep { Delay = TimeSpan.FromSeconds(1), RecoverPercentage = 54 },
                    new RecoverStep { Delay = TimeSpan.FromSeconds(1), RecoverPercentage = 46 },
                },
                RecoverSteps =
                {
                    new RecoverStep { Delay = TimeSpan.FromSeconds(1), RecoverPercentage = 34 },
                    new RecoverStep { Delay = TimeSpan.FromSeconds(1), RecoverPercentage = 34 },
                    new RecoverStep { Delay = TimeSpan.FromSeconds(1), RecoverPercentage = 32 },
                },
            };
        }

        /// <inheritdoc />
        protected override double CalculateTotalRecoverAmount(Player player, Item item, RecoverConsumeHandlerConfiguration configuration)
        {
            var itemValue = item.Definition?.Value ?? throw new InvalidOperationException("The consumed potion must have an item definition.");
            var level = player.Attributes![Stats.Level];
            var baseRecoverAmount = Math.Max(0, (itemValue * 10) - (level * 2));
            var recoverPercentage = configuration.TotalRecoverPercentage + (item.Level * configuration.RecoverPercentageIncreaseByPotionLevel);
            var maximumAttribute = player.Attributes![this.MaximumAttribute];
            return baseRecoverAmount + (maximumAttribute * recoverPercentage / 100.0);
        }

        /// <inheritdoc />
        protected override ICollection<RecoverStep> GetRecoverSteps(Item item, RecoverConsumeHandlerConfiguration configuration)
        {
            return item.Definition is { Group: 14, Number: 0 }
                ? Array.Empty<RecoverStep>()
                : base.GetRecoverSteps(item, configuration);
        }
    }

    private sealed class PendingRecoverySteps
    {
        private readonly object _syncRoot = new();

        private readonly Dictionary<AttributeDefinition, List<TaskCompletionSource>> _waitingSteps = new();

        public TaskCompletionSource Register(AttributeDefinition attribute)
        {
            var signal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (this._syncRoot)
            {
                if (!this._waitingSteps.TryGetValue(attribute, out var waitingSteps))
                {
                    waitingSteps = new List<TaskCompletionSource>();
                    this._waitingSteps.Add(attribute, waitingSteps);
                }

                waitingSteps.Add(signal);
            }

            return signal;
        }

        public void Unregister(AttributeDefinition attribute, TaskCompletionSource signal)
        {
            lock (this._syncRoot)
            {
                if (this._waitingSteps.TryGetValue(attribute, out var waitingSteps))
                {
                    waitingSteps.Remove(signal);
                    if (waitingSteps.Count == 0)
                    {
                        this._waitingSteps.Remove(attribute);
                    }
                }
            }
        }

        public void Advance(AttributeDefinition attribute)
        {
            TaskCompletionSource[] waitingSteps;
            lock (this._syncRoot)
            {
                if (!this._waitingSteps.TryGetValue(attribute, out var registeredSteps))
                {
                    return;
                }

                waitingSteps = registeredSteps.ToArray();
            }

            foreach (var waitingStep in waitingSteps)
            {
                waitingStep.TrySetResult();
            }
        }
    }
}