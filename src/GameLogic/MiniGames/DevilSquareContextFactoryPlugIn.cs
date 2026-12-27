// <copyright file="DevilSquareContextFactoryPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.MiniGames;

using System.Runtime.InteropServices;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Creates the <see cref="DevilSquareContext"/> for mini games of the type <see cref="MiniGameType.DevilSquare"/>.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.DevilSquareContextFactoryPlugIn_Name), Description = nameof(PlugInResources.DevilSquareContextFactoryPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("EF79375D-9199-49D9-86A2-99751827ACD6")]
public sealed class DevilSquareContextFactoryPlugIn : IMiniGameContextFactoryPlugIn
{
    /// <inheritdoc />
    public MiniGameType Key => MiniGameType.DevilSquare;

    /// <inheritdoc />
    public MiniGameContext CreateContext(MiniGameMapKey key, MiniGameDefinition definition, IGameContext gameContext, IMapInitializer mapInitializer)
        => new DevilSquareContext(key, definition, gameContext, mapInitializer);
}
