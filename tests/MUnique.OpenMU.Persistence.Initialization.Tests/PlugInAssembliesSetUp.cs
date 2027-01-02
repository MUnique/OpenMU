// <copyright file="PlugInAssembliesSetUp.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Loads the assemblies with plugins before the tests, as the programs do it at their start.
/// </summary>
[SetUpFixture]
public class PlugInAssembliesSetUp
{
    /// <summary>
    /// Loads the assemblies.
    /// </summary>
    [OneTimeSetUp]
    public void LoadAssemblies()
    {
        PlugInAssemblies.EnsureLoaded(
            typeof(GameContext),
            typeof(Persistence.Initialization.DataInitializationBase),
            typeof(GameServer.GameServer),
            typeof(Network.Connection));
    }
}
