// <copyright file="Scrolls.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Version097k.Items;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.Initialization.CharacterClasses;
using MUnique.OpenMU.Persistence.Initialization.Skills;

/// <summary>
/// Initializer for the scrolls of version 0.97k.
/// </summary>
/// <remarks>
/// Compared to version 0.95d, it adds the Scroll of Teleport Ally for the soul master and the Scroll of Soul Barrier,
/// with the same values as in season 6.
/// </remarks>
public class Scrolls : Version095d.Items.Scrolls
{
    /// <summary>
    /// Initializes a new instance of the <see cref="Scrolls"/> class.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="gameConfiguration">The game configuration.</param>
    public Scrolls(IContext context, GameConfiguration gameConfiguration)
        : base(context, gameConfiguration)
    {
    }

    /// <inheritdoc />
    public override void Initialize()
    {
        base.Initialize();

        this.CreateScroll(14, (int)SkillNumber.TeleportAlly, LocalizedString.FromResource(() => ItemNames.ScrollOfTeleportAlly), 83, 0, 188, 245000);
        var teleportAlly = this.GameConfiguration.Items.First(item => item is { Group: 15, Number: 14 });
        teleportAlly.QualifiedCharacters.Clear();
        teleportAlly.QualifiedCharacters.Add(this.GameConfiguration.CharacterClasses.First(c => c.Number == (int)CharacterClassNumber.SoulMaster));

        this.CreateScroll(15, (int)SkillNumber.SoulBarrier, LocalizedString.FromResource(() => ItemNames.ScrollOfSoulBarrier), 77, 0, 126, 135000);
    }
}
