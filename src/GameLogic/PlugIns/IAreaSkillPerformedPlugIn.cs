// <copyright file="IAreaSkillPerformedPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns;

using System.Runtime.InteropServices;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// A plugin interface which is called once per performed area skill, in contrast to the
/// <see cref="IAreaSkillPlugIn"/>, which is called for each target.
/// The key is the skill number.
/// </summary>
[Guid("D0058260-7658-4BB9-9558-AC618DD092E3")]
[PlugInPoint("Area skill performed", "Is called once after an area skill was performed, and all of its hits are scheduled.")]
public interface IAreaSkillPerformedPlugIn : IStrategyPlugIn<short>
{
    /// <summary>
    /// Is called after an area skill was performed. Delayed hits may still be outstanding.
    /// </summary>
    /// <param name="player">The player who performed the skill.</param>
    /// <param name="skillEntry">The skill entry.</param>
    /// <param name="hitCount">The number of hits, including the delayed ones.</param>
    ValueTask AreaSkillPerformedAsync(Player player, SkillEntry skillEntry, int hitCount);
}
