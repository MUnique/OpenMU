// <copyright file="BoxOfLuck.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Version097k.Items;

using MUnique.OpenMU.DataModel.Configuration;

/// <summary>
/// Initializer for the Box of Luck of version 0.97k.
/// </summary>
/// <remarks>
/// Compared to version 0.95d, it has the Boxes of Kundun +1 to +5 as the levels 8 to 12, which the golden monsters drop.
/// They came with the event of the golden monsters in August 2003. Their drops are the ones of season 6, without the
/// items which don't exist in this version.
/// </remarks>
internal class BoxOfLuck : Version095d.Items.BoxOfLuck
{
    /// <summary>
    /// The level of the Box of Kundun +5.
    /// </summary>
    private const byte BoxOfKundun5Level = 12;

    /// <summary>
    /// Initializes a new instance of the <see cref="BoxOfLuck"/> class.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="gameConfiguration">The game configuration.</param>
    public BoxOfLuck(IContext context, GameConfiguration gameConfiguration)
        : base(context, gameConfiguration)
    {
    }

    /// <inheritdoc />
    public override void Initialize()
    {
        base.Initialize();
        var box = this.GameConfiguration.Items.First(item => item is { Group: 14, Number: 11 });
        box.MaximumItemLevel = BoxOfKundun5Level;
        new VersionSeasonSix.Items.BoxOfLuck(this.Context, this.GameConfiguration).AddBoxesOfKundun(box);
    }
}
