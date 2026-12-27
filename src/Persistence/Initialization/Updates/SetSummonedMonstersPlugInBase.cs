// <copyright file="SetSummonedMonstersPlugInBase.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence.Initialization.Properties;
using MUnique.OpenMU.Persistence.Initialization.Skills;

/// <summary>
/// This update assigns the summoned monsters to the summon skills. Before, this mapping was part of the server code.
/// </summary>
public abstract class SetSummonedMonstersPlugInBase : UpdatePlugInBase
{
    /// <inheritdoc />
    public override string Name => PlugInResources.SetSummonedMonstersPlugIn_Name;

    /// <inheritdoc />
    public override string Description => PlugInResources.SetSummonedMonstersPlugIn_Description;

    /// <inheritdoc />
    public override bool IsMandatory => true;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2026, 12, 27, 0, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        SummonedMonsters.Apply(gameConfiguration);
        return ValueTask.CompletedTask;
    }
}
