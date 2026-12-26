// <copyright file="ExtendedAppearanceChange.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameServer.RemoteView.World;

/// <summary>
/// The values of a changed item, as they're sent by the <see cref="AppearanceChangedExtendedPlugIn"/>.
/// </summary>
public class ExtendedAppearanceChange
{
    /// <summary>Gets or sets the item group; 0xFF if the item isn't shown.</summary>
    public byte ItemGroup { get; set; }

    /// <summary>Gets or sets the item number.</summary>
    public ushort ItemNumber { get; set; }

    /// <summary>Gets or sets the item level.</summary>
    public byte ItemLevel { get; set; }

    /// <summary>Gets or sets the excellent flags.</summary>
    public byte ExcellentFlags { get; set; }

    /// <summary>Gets or sets the discriminator of the ancient set.</summary>
    public byte AncientDiscriminator { get; set; }
}