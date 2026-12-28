// <copyright file="MiniGameContextFactoryTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.MiniGames;
using MUnique.OpenMU.GameLogic.MiniGames.Doppelganger;
using MUnique.OpenMU.GameLogic.MiniGames.ImperialGuardian;
using MUnique.OpenMU.GameLogic.MiniGames.Kanturu;

/// <summary>
/// Tests that the <see cref="MiniGameManager"/> creates the contexts of the mini games with the
/// <see cref="IMiniGameContextFactoryPlugIn"/> of their type.
/// </summary>
[TestFixture]
public class MiniGameContextFactoryTests
{
    /// <summary>
    /// Tests that each type of mini game gets its own context by default.
    /// </summary>
    /// <param name="type">The type of the mini game.</param>
    /// <param name="expectedContextType">The expected type of the context.</param>
    [TestCase(MiniGameType.Undefined, typeof(MiniGameContext))]
    [TestCase(MiniGameType.DevilSquare, typeof(DevilSquareContext))]
    [TestCase(MiniGameType.BloodCastle, typeof(BloodCastleContext))]
    [TestCase(MiniGameType.ChaosCastle, typeof(ChaosCastleContext))]
    [TestCase(MiniGameType.IllusionTemple, typeof(IllusionTempleContext))]
    [TestCase(MiniGameType.Doppelganger, typeof(DoppelgangerContext))]
    [TestCase(MiniGameType.Kanturu, typeof(KanturuContext))]
    [TestCase(MiniGameType.ImperialGuardian, typeof(ImperialGuardianContext))]
    public async Task CreatesContextOfTypeAsync(MiniGameType type, Type expectedContextType)
    {
        var gameContext = (GameContext)GameContextTestHelper.CreateGameContext();
        await using var _ = gameContext.ConfigureAwait(false);

        await AssertCreatedContextAsync(gameContext, type, expectedContextType).ConfigureAwait(false);
    }

    /// <summary>
    /// Tests that each type of mini game, except the undefined one, has a factory.
    /// It fails when a new type is added without one.
    /// </summary>
    [Test]
    public async Task EachTypeHasAFactoryAsync()
    {
        var gameContext = (GameContext)GameContextTestHelper.CreateGameContext();
        await using var _ = gameContext.ConfigureAwait(false);

        var typesWithFactory = gameContext.PlugInManager.GetStrategyProvider<MiniGameType, IMiniGameContextFactoryPlugIn>()!.AvailableStrategies.Select(s => s.Key);

        Assert.That(typesWithFactory, Is.EquivalentTo(Enum.GetValues<MiniGameType>().Except([MiniGameType.Undefined])));
    }

    /// <summary>
    /// Tests that a mini game without an active factory is hosted by the default context.
    /// </summary>
    [Test]
    public async Task DeactivatedFactoryFallsBackToDefaultContextAsync()
    {
        var gameContext = (GameContext)GameContextTestHelper.CreateGameContext();
        await using var _ = gameContext.ConfigureAwait(false);
        gameContext.PlugInManager.DeactivatePlugIn<BloodCastleContextFactoryPlugIn>();

        await AssertCreatedContextAsync(gameContext, MiniGameType.BloodCastle, typeof(MiniGameContext)).ConfigureAwait(false);
    }

    /// <summary>
    /// Tests that a factory of another assembly can replace the original one after that was deactivated.
    /// </summary>
    [Test]
    public async Task FactoryCanBeReplacedAsync()
    {
        var gameContext = (GameContext)GameContextTestHelper.CreateGameContext();
        await using var _ = gameContext.ConfigureAwait(false);
        gameContext.PlugInManager.DeactivatePlugIn<BloodCastleContextFactoryPlugIn>();
        gameContext.PlugInManager.RegisterPlugIn<IMiniGameContextFactoryPlugIn, CustomFactoryPlugIn>();

        await AssertCreatedContextAsync(gameContext, MiniGameType.BloodCastle, typeof(CustomContext)).ConfigureAwait(false);
    }

    private static async Task AssertCreatedContextAsync(IGameContext gameContext, MiniGameType type, Type expectedContextType)
    {
        var map = gameContext.Configuration.Maps.First();
        var definition = new Persistence.BasicModel.MiniGameDefinition
        {
            Type = type,
            MapCreationPolicy = MiniGameMapCreationPolicy.Shared,
            EnterDuration = TimeSpan.FromMinutes(5),
            GameDuration = TimeSpan.FromMinutes(5),
            ExitDuration = TimeSpan.FromMinutes(5),
            Entrance = new Persistence.BasicModel.ExitGate { Map = map },
        };

        var context = await gameContext.MiniGames.GetOrCreateAsync(definition, null!).ConfigureAwait(false);
        await using var _ = context.ConfigureAwait(false);

        Assert.That(context, Is.TypeOf(expectedContextType));
        Assert.That(context.Definition, Is.SameAs(definition));
    }

    /// <summary>
    /// A factory for a custom blood castle.
    /// </summary>
    [Guid("6B1B1A0F-7E0C-4F0B-9E53-6C4C2E0D5A11")]
    private sealed class CustomFactoryPlugIn : IMiniGameContextFactoryPlugIn
    {
        /// <inheritdoc />
        public MiniGameType Key => MiniGameType.BloodCastle;

        /// <inheritdoc />
        public MiniGameContext CreateContext(MiniGameMapKey key, MiniGameDefinition definition, IGameContext gameContext, IMapInitializer mapInitializer)
            => new CustomContext(key, definition, gameContext, mapInitializer);
    }

    /// <summary>
    /// The context of a custom blood castle.
    /// </summary>
    private sealed class CustomContext(MiniGameMapKey key, MiniGameDefinition definition, IGameContext gameContext, IMapInitializer mapInitializer)
        : MiniGameContext(key, definition, gameContext, mapInitializer);
}
