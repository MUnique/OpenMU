// <copyright file="BloodCastleContextFactoryPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.MiniGames;

using System.Runtime.InteropServices;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Creates the <see cref="BloodCastleContext"/> for mini games of the type <see cref="MiniGameType.BloodCastle"/>.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.BloodCastleContextFactoryPlugIn_Name), Description = nameof(PlugInResources.BloodCastleContextFactoryPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("D5F6F6C8-428B-4486-9CED-5DCC0E7A85A1")]
public sealed class BloodCastleContextFactoryPlugIn : IMiniGameContextFactoryPlugIn
{
    /// <inheritdoc />
    public MiniGameType Key => MiniGameType.BloodCastle;

    /// <inheritdoc />
    public MiniGameContext CreateContext(MiniGameMapKey key, MiniGameDefinition definition, IGameContext gameContext, IMapInitializer mapInitializer)
        => new BloodCastleContext(key, definition, gameContext, mapInitializer);
}
