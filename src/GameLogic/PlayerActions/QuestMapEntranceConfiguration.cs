// <copyright file="QuestMapEntranceConfiguration.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions;

/// <summary>
/// The configuration of the entrances to quest maps, see <see cref="QuestMapEntranceFeaturePlugIn"/>.
/// </summary>
public class QuestMapEntranceConfiguration
{
    /// <summary>
    /// Gets or sets the entrances.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.QuestMapEntranceConfiguration_Entrances_Name))]
    public IList<QuestMapEntrance> Entrances { get; set; } = new List<QuestMapEntrance>
    {
        // Werewolf in Crywolf -> Barracks of Balgass
        new() { NpcNumber = 407, MapNumber = 41, Price = 3_000_000, QuestGroup = 0, QuestNumbers = [5, 6] },

        // Gatekeeper in the Barracks of Balgass -> Refuge of Balgass
        new() { NpcNumber = 408, MapNumber = 42, Price = 0, QuestGroup = 0, QuestNumbers = [6] },
    };
}
