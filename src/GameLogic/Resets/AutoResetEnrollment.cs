// <copyright file="AutoResetEnrollment.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Resets;

/// <summary>
/// Process-local opt-in for one character; accessed under the player's persistence scope.
/// </summary>
internal sealed class AutoResetEnrollment
{
    /// <summary>Gets or sets the absolute reset target; zero means stopped.</summary>
    internal int Target { get; set; }

    /// <summary>Gets or sets a value indicating whether a reset requires save reconciliation.</summary>
    internal bool PendingSave { get; set; }

    /// <summary>Gets or sets the earliest next automatic attempt, in UTC.</summary>
    internal DateTime RetryAt { get; set; }

    /// <summary>Gets or sets the optional allocation of earned stat points.</summary>
    internal ResetStatPreset? Preset { get; set; }
}
