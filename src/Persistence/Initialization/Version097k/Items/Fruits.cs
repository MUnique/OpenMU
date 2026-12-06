// <copyright file="Fruits.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Version097k.Items;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.Interfaces;

/// <summary>
/// Initializer for the fruits of version 0.97k, which add or remove stat points.
/// </summary>
/// <remarks>
/// Different to season 6, there is no fruit of command (item level 4), because there is no dark lord in this version.
/// </remarks>
internal class Fruits : InitializerBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="Fruits"/> class.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="gameConfiguration">The game configuration.</param>
    public Fruits(IContext context, GameConfiguration gameConfiguration)
        : base(context, gameConfiguration)
    {
    }

    /// <inheritdoc />
    public override void Initialize()
    {
        var fruits = this.Context.CreateNew<ItemDefinition>();
        fruits.Name = LocalizedString.FromResource(() => ItemNames.Fruits);
        fruits.Number = 15;
        fruits.Group = 13;
        fruits.MaximumItemLevel = 3;
        fruits.DropsFromMonsters = false;
        fruits.Durability = 1;
        fruits.Width = 1;
        fruits.Height = 1;
        fruits.SetGuid(fruits.Group, fruits.Number);
        this.GameConfiguration.Items.Add(fruits);
    }
}
