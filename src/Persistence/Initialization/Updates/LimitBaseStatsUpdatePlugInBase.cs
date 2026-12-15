// <copyright file="LimitBaseStatsUpdatePlugInBase.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using MUnique.OpenMU.DataModel.Configuration;

/// <summary>
/// Limits the base stats (strength, agility, vitality, energy and leadership) to
/// <see cref="BaseStatLimits.MaximumValue"/>, because the clients show them as unsigned 16-bit integers.
/// A configured maximum which is already lower is kept. Points which characters already invested above
/// the limit are given back as level up points, so they aren't lost.
/// </summary>
public abstract class LimitBaseStatsUpdatePlugInBase : UpdatePlugInBase
{
    /// <inheritdoc />
    public override string Name => PlugInResources.LimitBaseStatsUpdatePlugIn_Name;

    /// <inheritdoc />
    public override string Description => PlugInResources.LimitBaseStatsUpdatePlugIn_Description;

    /// <inheritdoc />
    public override bool IsMandatory => true;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2026, 12, 14, 0, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    protected override async ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        // The stats are read through their maximum, so the excess is refunded before the maximum is set.
        await BaseStatLimits.RefundExcessAsync(context).ConfigureAwait(false);
        BaseStatLimits.Apply(gameConfiguration);
    }
}
