// <copyright file="DoppelgangerContextFactoryPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.MiniGames.Doppelganger;

using System.Runtime.InteropServices;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Creates the <see cref="DoppelgangerContext"/> for mini games of the type <see cref="MiniGameType.Doppelganger"/>.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.DoppelgangerContextFactoryPlugIn_Name), Description = nameof(PlugInResources.DoppelgangerContextFactoryPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("3D516226-D787-4CDB-BD2A-C08970CA7290")]
public sealed class DoppelgangerContextFactoryPlugIn : IMiniGameContextFactoryPlugIn
{
    /// <inheritdoc />
    public MiniGameType Key => MiniGameType.Doppelganger;

    /// <inheritdoc />
    public MiniGameContext CreateContext(MiniGameMapKey key, MiniGameDefinition definition, IGameContext gameContext, IMapInitializer mapInitializer)
        => new DoppelgangerContext(key, definition, gameContext, mapInitializer);
}
