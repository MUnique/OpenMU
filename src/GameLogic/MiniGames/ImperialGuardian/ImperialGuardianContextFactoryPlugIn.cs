// <copyright file="ImperialGuardianContextFactoryPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.MiniGames.ImperialGuardian;

using System.Runtime.InteropServices;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Creates the <see cref="ImperialGuardianContext"/> for mini games of the type <see cref="MiniGameType.ImperialGuardian"/>.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.ImperialGuardianContextFactoryPlugIn_Name), Description = nameof(PlugInResources.ImperialGuardianContextFactoryPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("443DB181-2929-43D6-AEA8-BBFE3FBE9C16")]
public sealed class ImperialGuardianContextFactoryPlugIn : IMiniGameContextFactoryPlugIn
{
    /// <inheritdoc />
    public MiniGameType Key => MiniGameType.ImperialGuardian;

    /// <inheritdoc />
    public MiniGameContext CreateContext(MiniGameMapKey key, MiniGameDefinition definition, IGameContext gameContext, IMapInitializer mapInitializer)
        => new ImperialGuardianContext(key, definition, gameContext, mapInitializer);
}
