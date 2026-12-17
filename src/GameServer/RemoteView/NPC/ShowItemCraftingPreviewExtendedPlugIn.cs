// <copyright file="ShowItemCraftingPreviewExtendedPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameServer.RemoteView.NPC;

using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Configuration.ItemCrafting;
using MUnique.OpenMU.GameLogic.Views.NPC;
using MUnique.OpenMU.Network;
using MUnique.OpenMU.Network.Packets.ServerToClient;
using MUnique.OpenMU.Network.PlugIns;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// The extended implementation of the <see cref="IShowItemCraftingPreviewPlugIn"/> which is forwarding everything to the game client with specific data packets.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.ShowItemCraftingPreviewExtendedPlugIn_Name), Description = nameof(PlugInResources.ShowItemCraftingPreviewExtendedPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("52076D2D-FBE5-441C-BFB8-C671ED1C1AF3")]
[MinimumClient(106, 3, ClientLanguage.Invariant)]
public class ShowItemCraftingPreviewExtendedPlugIn : IShowItemCraftingPreviewPlugIn
{
    private readonly RemotePlayer _player;

    /// <summary>
    /// Initializes a new instance of the <see cref="ShowItemCraftingPreviewExtendedPlugIn"/> class.
    /// </summary>
    /// <param name="player">The player.</param>
    public ShowItemCraftingPreviewExtendedPlugIn(RemotePlayer player) => this._player = player;

    /// <inheritdoc />
    public async ValueTask ShowCraftingPreviewAsync(ItemCrafting? crafting, byte successRate, int price, byte runCount)
    {
        var number = crafting?.Number ?? 0;

        // Clients which only read the byte must not get the truncated number of another crafting.
        var mixType = number is >= 0 and <= byte.MaxValue ? (byte)number : (byte)0;
        if (this._player.Connection is not { } connection)
        {
            return;
        }

        int WritePacket()
        {
            var length = ItemCraftingPreviewExtendedRef.Length;
            var span = connection.Output.GetSpan(length)[..length];

            // Bytes 5 to 7 are unused. Every byte is written, so that a client never reads leftovers of the buffer.
            span.Clear();
            var packet = new ItemCraftingPreviewExtendedRef(span)
            {
                MixType = mixType,
                SuccessRate = successRate,
                Price = (uint)Math.Max(price, 0),
                MixNumber = (ushort)number,
                RunCount = runCount,
            };
            return packet.Header.Length;
        }

        await connection.SendAsync(WritePacket).ConfigureAwait(false);
    }
}
