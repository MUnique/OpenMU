// <copyright file="SkillDelay.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Skills;

using System.Threading;

/// <summary>
/// Waits for the configured delays of skills.
/// </summary>
internal static class SkillDelay
{
    /// <summary>
    /// The maximum delay. A higher configured value is most likely a mistake.
    /// </summary>
    private static readonly TimeSpan Maximum = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Waits for the configured delay. It's limited to a valid range, so that a wrong value doesn't prevent the hits of a skill.
    /// </summary>
    /// <param name="delay">The configured delay.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    public static Task WaitAsync(TimeSpan delay, CancellationToken cancellationToken = default)
        => Task.Delay(TimeSpan.FromTicks(Math.Clamp(delay.Ticks, 0, Maximum.Ticks)), cancellationToken);
}
