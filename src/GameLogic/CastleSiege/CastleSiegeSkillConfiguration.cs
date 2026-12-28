// <copyright file="CastleSiegeSkillConfiguration.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.CastleSiege;

/// <summary>
/// The configuration of the <see cref="CastleSiegeSkillRestrictionPlugIn"/>.
/// </summary>
public class CastleSiegeSkillConfiguration
{
    /// <summary>
    /// Gets or sets the numbers of the skills which can only be used during the battle of a Castle Siege.
    /// </summary>
    /// <remarks>
    /// The game client describes these skills as usable in Castle Siege only, but sends them everywhere.
    /// </remarks>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.CastleSiegeSkillConfiguration_SkillNumbers_Name), Description = nameof(PlugInResources.CastleSiegeSkillConfiguration_SkillNumbers_Description))]
    public IList<short> SkillNumbers { get; set; } = new List<short>
    {
        44, // Crescent Moon Slash
        45, // Lance
        46, // Starfall
        57, // Spiral Slash
        67, // Stun
        68, // Cancel Stun
        69, // Swell Mana
        70, // Invisibility
        71, // Cancel Invisibility
        72, // Abolish Magic
        73, // Mana Rays
        74, // Fire Blast
        269, // Charge
    };
}
