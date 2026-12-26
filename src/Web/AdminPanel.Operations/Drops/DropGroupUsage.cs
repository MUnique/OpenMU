// <copyright file="DropGroupUsage.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Drops;

/// <summary>Everything which is affected by a change of a drop group.</summary>
/// <param name="Monsters">The monsters which drop it, by themselves or because of the maps on which they spawn.</param>
/// <param name="Maps">The maps on which these monsters spawn, or to which the group is assigned.</param>
/// <param name="Boxes">The boxes which contain it.</param>
/// <param name="Quests">The quests which need its items.</param>
/// <param name="MiniGames">The mini games which give it as a reward.</param>
/// <param name="PlugIns">The number of plugin configurations which refer to it.</param>
public sealed record DropGroupUsage(IReadOnlyList<string> Monsters, IReadOnlyList<string> Maps, IReadOnlyList<string> Boxes, IReadOnlyList<string> Quests, IReadOnlyList<string> MiniGames, int PlugIns)
{
    /// <summary>
    /// Gets a value indicating whether nothing uses the drop group.
    /// </summary>
    public bool IsUnused => this.Monsters.Count + this.Maps.Count + this.Boxes.Count + this.Quests.Count + this.MiniGames.Count + this.PlugIns == 0;
}
