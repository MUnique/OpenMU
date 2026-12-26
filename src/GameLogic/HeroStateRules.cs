// <copyright file="HeroStateRules.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

/// <summary>
/// The rules which decide how long a hero state lasts until it falls back one step.
/// </summary>
internal static class HeroStateRules
{
    /// <summary>
    /// How long a normal (good) hero state lasts until it falls back one step.
    /// </summary>
    internal static readonly TimeSpan HeroStateDuration = TimeSpan.FromHours(1);

    /// <summary>
    /// How long an outlaw (player killer) state lasts until it falls back one step. Each player kill
    /// (re)starts it, and kills which can't escalate the state any further stack on top of it.
    /// It can be shortened by killing monsters.
    /// </summary>
    internal static readonly TimeSpan PlayerKillerStateDuration = TimeSpan.FromHours(3);
}
