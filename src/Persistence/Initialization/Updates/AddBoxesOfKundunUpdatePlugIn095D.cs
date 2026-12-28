// <copyright file="AddBoxesOfKundunUpdatePlugIn095D.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence.Initialization.Version095d.Items;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Adds the Boxes of Kundun +1 to +5 to the Box of Luck of version 0.95d.
/// The Golden Titan drops the Box of Kundun +2, which had no drops before, because the Box of Luck only had the level 0.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.AddBoxesOfKundunUpdatePlugIn095D_Name), Description = nameof(PlugInResources.AddBoxesOfKundunUpdatePlugIn095D_Description), ResourceType = typeof(PlugInResources))]
[Guid("C23FC232-0E24-4412-9A76-8E63502825F0")]
public class AddBoxesOfKundunUpdatePlugIn095D : UpdatePlugInBase
{
    /// <summary>
    /// The plug in name.
    /// </summary>
    internal const string PlugInName = "Add the Boxes of Kundun";

    /// <summary>
    /// The plug in description.
    /// </summary>
    internal const string PlugInDescription = "Adds the Boxes of Kundun +1 to +5 as the levels 8 to 12 of the Box of Luck, with the drops of season 6 which exist in this version. The Golden Titan drops the Box of Kundun +2, which had no drops before. Nothing is changed if the Box of Luck already has drops for the level 8.";

    /// <inheritdoc />
    public override string DataInitializationKey => Version095d.DataInitialization.Id;

    /// <inheritdoc />
    public override string Name => PlugInName;

    /// <inheritdoc />
    public override string Description => PlugInDescription;

    /// <inheritdoc />
    /// <remarks>
    /// It's mandatory, because a dropped Box of Kundun had no drops without it, and it doesn't change existing drops.
    /// </remarks>
    public override bool IsMandatory => true;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2026, 12, 26, 22, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        new BoxOfLuck(context, gameConfiguration).AddBoxesOfKundun();
        return ValueTask.CompletedTask;
    }
}
