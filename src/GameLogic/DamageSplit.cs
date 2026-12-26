// <copyright file="DamageSplit.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

/// <summary>
/// The part of a hit which the shield absorbs and the part which reaches the health.
/// </summary>
/// <param name="ShieldDamage">The damage the shield absorbed.</param>
/// <param name="HealthDamage">The damage which reaches the health, including the overflow of the shield.</param>
/// <param name="ShieldBroke">A value indicating whether the hit took more than the shield had, so that it broke.</param>
internal readonly record struct DamageSplit(float ShieldDamage, float HealthDamage, bool ShieldBroke);
