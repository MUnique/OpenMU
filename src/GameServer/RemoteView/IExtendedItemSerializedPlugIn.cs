// <copyright file="IExtendedItemSerializedPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameServer.RemoteView;

using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// A plugin which is called after the <see cref="ItemSerializerExtended"/> serialized an item, so that it can
/// change or extend the data, e.g. to add information which a customized game client understands.
/// </summary>
[Guid("0C6A0B5D-7F0E-4E0F-9C53-2B9B1F3D5A21")]
[PlugInPoint("Extended item serialized", "Called after an item has been serialized with the extended format.")]
public interface IExtendedItemSerializedPlugIn
{
    /// <summary>
    /// Is called after an item has been serialized.
    /// </summary>
    /// <param name="data">The whole target buffer of the item. The item uses the first <see cref="ExtendedItemSerializedArgs.Length"/> bytes.</param>
    /// <param name="item">The serialized item.</param>
    /// <param name="args">The arguments, which hold the length of the serialized item.</param>
    void ItemSerialized(Span<byte> data, Item item, ExtendedItemSerializedArgs args);
}
