// <copyright file="QuestMapEntrance.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions;

/// <summary>
/// An entrance to a map, which is only available for players with a specific quest.
/// </summary>
public class QuestMapEntrance
{
    /// <summary>
    /// Gets or sets the number of the NPC who lets the players in.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.QuestMapEntrance_NpcNumber_Name))]
    public short NpcNumber { get; set; }

    /// <summary>
    /// Gets or sets the number of the map.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.QuestMapEntrance_MapNumber_Name))]
    public short MapNumber { get; set; }

    /// <summary>
    /// Gets or sets the price in zen.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.QuestMapEntrance_Price_Name))]
    [Range(0, int.MaxValue)]
    public int Price { get; set; }

    /// <summary>
    /// Gets or sets the group of the quests.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.QuestMapEntrance_QuestGroup_Name))]
    public byte QuestGroup { get; set; }

    /// <summary>
    /// Gets or sets the numbers of the quests which qualify to enter. One of them has to be active.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.QuestMapEntrance_QuestNumbers_Name))]
    public IList<short> QuestNumbers { get; set; } = new List<short>();

    /// <summary>
    /// Gets or sets the distance to the player, within which the party members enter the map, too.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.QuestMapEntrance_PartyRange_Name))]
    [Range(0, 255)]
    public int PartyRange { get; set; } = 10;
}
