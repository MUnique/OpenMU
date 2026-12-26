// <copyright file="ChaosCastleContextFactoryPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.MiniGames;

using System.Runtime.InteropServices;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Creates the <see cref="ChaosCastleContext"/> for mini games of the type <see cref="MiniGameType.ChaosCastle"/>.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.ChaosCastleContextFactoryPlugIn_Name), Description = nameof(PlugInResources.ChaosCastleContextFactoryPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("E2388E56-C7D8-467C-9CBB-26FD03E6FC02")]
public sealed class ChaosCastleContextFactoryPlugIn : IMiniGameContextFactoryPlugIn
{
    /// <inheritdoc />
    public MiniGameType Key => MiniGameType.ChaosCastle;

    /// <inheritdoc />
    public MiniGameContext CreateContext(MiniGameMapKey key, MiniGameDefinition definition, IGameContext gameContext, IMapInitializer mapInitializer)
        => new ChaosCastleContext(key, definition, gameContext, mapInitializer);
}
