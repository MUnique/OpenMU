// <copyright file="KanturuContextFactoryPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.MiniGames.Kanturu;

using System.Runtime.InteropServices;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Creates the <see cref="KanturuContext"/> for mini games of the type <see cref="MiniGameType.Kanturu"/>.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.KanturuContextFactoryPlugIn_Name), Description = nameof(PlugInResources.KanturuContextFactoryPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("248F5EA5-85B6-4882-BA42-76D68BE9E9F4")]
public sealed class KanturuContextFactoryPlugIn : IMiniGameContextFactoryPlugIn
{
    /// <inheritdoc />
    public MiniGameType Key => MiniGameType.Kanturu;

    /// <inheritdoc />
    public MiniGameContext CreateContext(MiniGameMapKey key, MiniGameDefinition definition, IGameContext gameContext, IMapInitializer mapInitializer)
        => new KanturuContext(key, definition, gameContext, mapInitializer);
}
