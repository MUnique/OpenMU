// <copyright file="ItemCraftingNumberTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.IO.Pipelines;
using System.Threading;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.ItemCrafting;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlayerActions;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;
using MUnique.OpenMU.GameLogic.Views.NPC;
using MUnique.OpenMU.GameServer.MessageHandler.Items;
using MUnique.OpenMU.GameServer.RemoteView.NPC;

/// <summary>
/// Tests for crafting numbers above 255, which are sent as 16-bit values.
/// </summary>
[TestFixture]
public class ItemCraftingNumberTests
{
    private const short WideNumber = 300;

    private const byte SocketSlot = 2;

    /// <summary>
    /// Tests that the extended mix request executes the crafting with a number above 255.
    /// </summary>
    [Test]
    public async ValueTask ExtendedRequestExecutesCraftingWithWideNumberAsync()
    {
        var player = await PrepareAsync(WideNumber).ConfigureAwait(false);

        await new ChaosMixHandlerPlugIn().HandlePacketAsync(player, new byte[] { 0xC1, 0x07, 0x86, 0x2C, 0x01, SocketSlot, 0x01 }).ConfigureAwait(false);

        VerifyResult(player, CraftingResult.Success);
    }

    /// <summary>
    /// Tests that the extended mix request doesn't execute a crafting whose number only matches the low byte.
    /// </summary>
    [Test]
    public async ValueTask ExtendedRequestDoesNotMatchLowByteAsync()
    {
        var player = await PrepareAsync(WideNumber & 0xFF).ConfigureAwait(false);

        await new ChaosMixHandlerPlugIn().HandlePacketAsync(player, new byte[] { 0xC1, 0x07, 0x86, 0x2C, 0x01, SocketSlot, 0x01 }).ConfigureAwait(false);

        VerifyResult(player, CraftingResult.IncorrectMixItems);
    }

    /// <summary>
    /// Tests that the original mix request with a byte number still works.
    /// </summary>
    [Test]
    public async ValueTask OriginalRequestStillWorksAsync()
    {
        var player = await PrepareAsync(42).ConfigureAwait(false);

        await new ChaosMixHandlerPlugIn().HandlePacketAsync(player, new byte[] { 0xC1, 0x05, 0x86, 42, SocketSlot }).ConfigureAwait(false);

        VerifyResult(player, CraftingResult.Success);
    }

    /// <summary>
    /// Tests that the preview sends the 16-bit number, and 0 in the byte field for numbers above 255.
    /// </summary>
    /// <param name="number">The crafting number.</param>
    /// <param name="expectedMixType">The expected value of the byte field.</param>
    [TestCase((short)42, (byte)42)]
    [TestCase(WideNumber, (byte)0)]
    public async ValueTask PreviewSendsTheNumberAsync(short number, byte expectedMixType)
    {
        var (player, output) = PlayerTestHelper.CreateRemotePlayer();

        // A buffer of the pipe may hold the bytes of an earlier packet, so every byte has to be written.
        var dirtyOutput = new DirtyBufferWriter(player.Connection!.Output);
        Mock.Get(player.Connection).SetupGet(c => c.Output).Returns(dirtyOutput);

        await new ShowItemCraftingPreviewExtendedPlugIn(player).ShowCraftingPreviewAsync(new ItemCrafting { Number = number }, 40, 1000, 3).ConfigureAwait(false);

        // Bytes 0 to 11 keep the layout which deployed servers send; the number and the run count follow behind them.
        var expected = new byte[] { 0xC1, 0x0F, 0x88, expectedMixType, 40, 0, 0, 0, 0xE8, 0x03, 0, 0, (byte)number, (byte)(number >> 8), 3 };
        Assert.That(output.ToArray(), Is.EqualTo(expected));
    }

    private static void VerifyResult(Player player, CraftingResult result)
    {
        Mock.Get(player.ViewPlugIns.GetPlugIn<IShowItemCraftingResultPlugIn>()!)
            .Verify(p => p.ShowResultAsync(result, null), Times.Once);
    }

    private static async ValueTask<Player> PrepareAsync(short craftingNumber)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var crafting = new ItemCrafting
        {
            Number = craftingNumber,
            ItemCraftingHandlerClassName = typeof(SucceedingCraftingHandler).AssemblyQualifiedName!,
        };

        var definition = new Mock<MonsterDefinition>();
        definition.SetupAllProperties();
        definition.Setup(d => d.ItemCraftings).Returns(new List<ItemCrafting> { crafting });
        definition.Object.NpcWindow = NpcWindow.ChaosMachine;
        await new TalkNpcAction().TalkToNpcAsync(player, new NonPlayerCharacter(null!, definition.Object, null!)).ConfigureAwait(false);
        return player;
    }

    /// <summary>
    /// A writer whose buffers are filled with 0xFF, like ones which held an earlier packet.
    /// </summary>
    private sealed class DirtyBufferWriter : PipeWriter
    {
        private readonly PipeWriter _inner;

        /// <summary>
        /// Initializes a new instance of the <see cref="DirtyBufferWriter"/> class.
        /// </summary>
        /// <param name="inner">The writer which gets the written bytes.</param>
        public DirtyBufferWriter(PipeWriter inner)
        {
            this._inner = inner;
        }

        /// <inheritdoc />
        public override Memory<byte> GetMemory(int sizeHint = 0)
        {
            var memory = this._inner.GetMemory(sizeHint);
            memory.Span.Fill(0xFF);
            return memory;
        }

        /// <inheritdoc />
        public override Span<byte> GetSpan(int sizeHint = 0) => this.GetMemory(sizeHint).Span;

        /// <inheritdoc />
        public override void Advance(int bytes) => this._inner.Advance(bytes);

        /// <inheritdoc />
        public override void CancelPendingFlush() => this._inner.CancelPendingFlush();

        /// <inheritdoc />
        public override void Complete(Exception? exception = null) => this._inner.Complete(exception);

        /// <inheritdoc />
        public override ValueTask<FlushResult> FlushAsync(CancellationToken cancellationToken = default) => this._inner.FlushAsync(cancellationToken);
    }

    /// <summary>
    /// A crafting which succeeds without any items, as long as the crafting window is open and the request names the expected socket slot.
    /// </summary>
    private sealed class SucceedingCraftingHandler : IItemCraftingHandler
    {
        /// <inheritdoc />
        public ValueTask<(CraftingResult Result, Item? Item)> DoMixAsync(Player player, byte socketSlot)
            => ValueTask.FromResult<(CraftingResult, Item?)>((player.TemporaryStorage is not null && socketSlot == SocketSlot ? CraftingResult.Success : CraftingResult.Failed, null));

        /// <inheritdoc />
        public CraftingResult? TryGetRequiredItems(Player player, out IList<CraftingRequiredItemLink> items, out byte successRateByItems)
        {
            items = [];
            successRateByItems = 100;
            return player.TemporaryStorage is null ? CraftingResult.Failed : null;
        }
    }
}
