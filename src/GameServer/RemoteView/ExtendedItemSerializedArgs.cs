// <copyright file="ExtendedItemSerializedArgs.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameServer.RemoteView;

/// <summary>
/// The arguments of <see cref="IExtendedItemSerializedPlugIn"/>.
/// </summary>
public class ExtendedItemSerializedArgs
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ExtendedItemSerializedArgs"/> class.
    /// </summary>
    /// <param name="length">The length of the serialized item.</param>
    public ExtendedItemSerializedArgs(int length)
    {
        this.Length = length;
    }

    /// <summary>
    /// Gets or sets the length of the serialized item. A plugin which appends data has to increase it; it must not
    /// exceed <see cref="IItemSerializer.NeededSpace"/>, and the game client has to be able to derive it from the data.
    /// </summary>
    public int Length { get; set; }
}