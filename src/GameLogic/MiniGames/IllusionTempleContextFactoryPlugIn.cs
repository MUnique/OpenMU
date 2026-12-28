// <copyright file="IllusionTempleContextFactoryPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.MiniGames;

using System.Runtime.InteropServices;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Creates the <see cref="IllusionTempleContext"/> for mini games of the type <see cref="MiniGameType.IllusionTemple"/>.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.IllusionTempleContextFactoryPlugIn_Name), Description = nameof(PlugInResources.IllusionTempleContextFactoryPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("6E1756D3-91D2-4C2D-9C27-A49646E4F5D9")]
public sealed class IllusionTempleContextFactoryPlugIn : IMiniGameContextFactoryPlugIn
{
    /// <inheritdoc />
    public MiniGameType Key => MiniGameType.IllusionTemple;

    /// <inheritdoc />
    public MiniGameContext CreateContext(MiniGameMapKey key, MiniGameDefinition definition, IGameContext gameContext, IMapInitializer mapInitializer)
        => new IllusionTempleContext(key, definition, gameContext, mapInitializer);
}
