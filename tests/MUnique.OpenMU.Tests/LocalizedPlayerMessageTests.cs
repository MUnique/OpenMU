// <copyright file="LocalizedPlayerMessageTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.Globalization;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlayerActions;
using MUnique.OpenMU.GameLogic.PlayerActions.Items.ItemRegistration;
using MUnique.OpenMU.GameLogic.Views;
using MUnique.OpenMU.GameLogic.Views.NPC;
using MUnique.OpenMU.Interfaces;

/// <summary>
/// Tests that messages to the player are shown in the language of the player.
/// </summary>
[TestFixture]
public class LocalizedPlayerMessageTests
{
    /// <summary>
    /// Verifies that a player who can't pay a warp gets the message in its language.
    /// </summary>
    [Test]
    public async Task WarpCostsAsync()
    {
        var player = await CreateGermanPlayerAsync().ConfigureAwait(false);
        var warp = new WarpInfo { IsWarpable = true, Costs = 5000, Gate = new Persistence.BasicModel.ExitGate { Map = player.CurrentMap!.Definition } };

        await new WarpAction().WarpToAsync(player, warp).ConfigureAwait(false);

        VerifyMessage(player, "Sie benötigen 5000 Zen für diesen Warp.");
    }

    /// <summary>
    /// Verifies that a player whose level is too low for a warp gets the message in its language.
    /// </summary>
    [Test]
    public async Task WarpLevelAsync()
    {
        var player = await CreateGermanPlayerAsync().ConfigureAwait(false);
        var warp = new WarpInfo { IsWarpable = true, LevelRequirement = 50 };

        await new WarpAction().WarpToAsync(player, warp).ConfigureAwait(false);

        VerifyMessage(player, "Sie müssen für diesen Warp Level 50 erreicht haben.");
    }

    /// <summary>
    /// Verifies that a player without a registrable item gets the message in its language.
    /// </summary>
    [Test]
    public async Task ItemRegistrationWithoutItemAsync()
    {
        var player = await CreateGermanPlayerAsync().ConfigureAwait(false);

        await new TraderBobRegistrationStrategy().RegisterAsync(player, new()).ConfigureAwait(false);

        VerifyMessage(player, "Sie haben den benötigten Gegenstand nicht in Ihrem Inventar.");
    }

    /// <summary>
    /// Verifies that the guild master tells a player with a low level the required one in its language.
    /// </summary>
    [Test]
    public async Task GuildMasterLevelAsync()
    {
        var player = await CreateGermanPlayerAsync().ConfigureAwait(false);
        var npc = new NonPlayerCharacter(new MonsterSpawnArea(), new MonsterDefinition { NpcWindow = NpcWindow.GuildMaster }, player.CurrentMap!);

        await new TalkNpcAction().TalkToNpcAsync(player, npc).ConfigureAwait(false);

        var view = Mock.Get(player.ViewPlugIns.GetPlugIn<IShowMessageOfObjectPlugIn>()!);
        view.Verify(v => v.ShowMessageOfObjectAsync($"Ihr Level muss mindestens {GuildRoleLimits.MinimumMasterLevel} sein", npc), Times.Once);
    }

    private static async ValueTask<Player> CreateGermanPlayerAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.Culture = CultureInfo.GetCultureInfo("de");
        return player;
    }

    private static void VerifyMessage(Player player, string message)
    {
        var view = Mock.Get(player.ViewPlugIns.GetPlugIn<IShowMessagePlugIn>()!);
        view.Verify(v => v.ShowMessageAsync(message, MessageType.BlueNormal), Times.Once);
    }
}
