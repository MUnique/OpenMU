// <copyright file="PostChatCommandPlugInTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.ComponentModel;
using System.Runtime.InteropServices;
using Moq;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.PlugIns.ChatCommands;
using MUnique.OpenMU.GameLogic.Views;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Tests for the <see cref="PostChatCommandPlugIn"/>.
/// </summary>
[TestFixture]
internal class PostChatCommandPlugInTest
{
    /// <summary>
    /// Tests that a post reaches the players when nothing speaks against it.
    /// </summary>
    [Test]
    public async Task PostIsSentAsync()
    {
        var player = await CreatePlayerInGameAsync().ConfigureAwait(false);

        await new PostChatCommandPlugIn().HandleCommandAsync(player, "/post hello").ConfigureAwait(false);

        VerifyPosts(player, Times.Once());
    }

    /// <summary>
    /// Tests that a player with an active chat ban can't post.
    /// </summary>
    [Test]
    public async Task PostOfChatBannedPlayerIsNotSentAsync()
    {
        var player = await CreatePlayerInGameAsync().ConfigureAwait(false);
        player.Account!.ChatBanUntil = DateTime.UtcNow.AddMinutes(10);

        await new PostChatCommandPlugIn().HandleCommandAsync(player, "/post hello").ConfigureAwait(false);

        VerifyPosts(player, Times.Never());
    }

    /// <summary>
    /// Tests that a player can post again after the chat ban expired.
    /// </summary>
    [Test]
    public async Task PostAfterExpiredChatBanIsSentAsync()
    {
        var player = await CreatePlayerInGameAsync().ConfigureAwait(false);
        player.Account!.ChatBanUntil = DateTime.UtcNow.AddMinutes(-1);

        await new PostChatCommandPlugIn().HandleCommandAsync(player, "/post hello").ConfigureAwait(false);

        VerifyPosts(player, Times.Once());
    }

    /// <summary>
    /// Tests that a <see cref="IChatMessageReceivedPlugIn"/> gets the text of the post and can cancel it.
    /// </summary>
    [Test]
    public async Task PostCancelledByPlugInIsNotSentAsync()
    {
        var player = await CreatePlayerInGameAsync().ConfigureAwait(false);
        var plugIn = new CancellingPlugIn();
        ((GameContext)player.GameContext).PlugInManager.RegisterPlugInAtPlugInPoint<IChatMessageReceivedPlugIn>(plugIn);

        await new PostChatCommandPlugIn().HandleCommandAsync(player, "/post hello").ConfigureAwait(false);

        Assert.That(plugIn.Sender, Is.SameAs(player));
        Assert.That(plugIn.ReceivedMessage, Is.EqualTo("hello"));
        VerifyPosts(player, Times.Never());
    }

    private static async ValueTask<Player> CreatePlayerInGameAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        await ((GameContext)player.GameContext).AddPlayerAsync(player).ConfigureAwait(false);
        return player;
    }

    private static void VerifyPosts(Player player, Times times)
    {
        var view = Mock.Get(player.ViewPlugIns.GetPlugIn<IChatViewPlugIn>()!);
        view.Verify(v => v.ChatMessageAsync(It.IsAny<string>(), PostChatCommandPlugIn.PostSender, ChatMessageType.Gens), times);
    }

    [Guid("0F0B7C52-6A0E-4B0B-9C57-3C1D0E7A5B1E")]
    private sealed class CancellingPlugIn : IChatMessageReceivedPlugIn
    {
        public Player? Sender { get; private set; }

        public string? ReceivedMessage { get; private set; }

        public void ChatMessageReceived(Player sender, string message, CancelEventArgs eventArgs)
        {
            this.Sender = sender;
            this.ReceivedMessage = message;
            eventArgs.Cancel = true;
        }
    }
}
