// <copyright file="ChatCommandListViewPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameServer.RemoteView;

using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using MUnique.OpenMU.GameLogic.PlugIns.ChatCommands;
using MUnique.OpenMU.GameLogic.Views;
using MUnique.OpenMU.GameServer.RemoteView.Character;
using MUnique.OpenMU.Network;
using MUnique.OpenMU.Network.Packets.ServerToClient;
using MUnique.OpenMU.Network.PlugIns;
using MUnique.OpenMU.PlugIns;
using PacketValueReference = MUnique.OpenMU.Network.Packets.ServerToClient.ChatCommandValueReference;
using ValueReference = MUnique.OpenMU.GameLogic.PlugIns.ChatCommands.ChatCommandValueReference;

/// <summary>
/// The default implementation of the <see cref="IChatCommandListViewPlugIn"/> which sends
/// one message per available chat command to the game client.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.ChatCommandListViewPlugIn_Name), Description = nameof(PlugInResources.ChatCommandListViewPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("6E9E4C1E-9C2A-4C7E-9F5B-0B0A2E2E51D7")]
[MinimumClient(106, 3, ClientLanguage.Invariant)]
public class ChatCommandListViewPlugIn : IChatCommandListViewPlugIn
{
    /// <summary>
    /// The length of the command field of the AvailableChatCommand packet.
    /// </summary>
    private const int CommandLength = 32;

    /// <summary>
    /// The length of the name field of the AvailableChatCommand packet.
    /// </summary>
    private const int NameLength = 48;

    /// <summary>
    /// The length of the description field of the AvailableChatCommand packet.
    /// </summary>
    private const int DescriptionLength = 256;

    /// <summary>
    /// The length of the name field of a parameter of the AvailableChatCommand packet.
    /// </summary>
    private const int ParameterNameLength = 32;

    /// <summary>
    /// The length of the short name field of a parameter of the AvailableChatCommand packet.
    /// </summary>
    private const int ParameterShortNameLength = 20;

    /// <summary>
    /// The length of the valid values field of a parameter of the AvailableChatCommand packet.
    /// </summary>
    private const int ParameterValidValuesLength = 48;

    /// <summary>
    /// The length of the value reference group field of a parameter of the AvailableChatCommand packet.
    /// </summary>
    private const int ParameterValueReferenceGroupLength = 32;

    private readonly RemotePlayer _player;

    /// <summary>
    /// Initializes a new instance of the <see cref="ChatCommandListViewPlugIn"/> class.
    /// </summary>
    /// <param name="player">The player.</param>
    public ChatCommandListViewPlugIn(RemotePlayer player) => this._player = player;

    /// <inheritdoc/>
    public async ValueTask ShowChatCommandListAsync(IReadOnlyCollection<ChatCommandInfo> commands)
    {
        if (this._player.Connection is not { Connected: true } connection)
        {
            return;
        }

        var index = 0;
        foreach (var command in commands)
        {
            await SendCommandAsync(connection, command, (byte)index, (byte)commands.Count).ConfigureAwait(false);
            index++;
        }
    }

    /// <summary>
    /// Shortens the text to the whole characters which fit into the specified number of UTF-8 bytes.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="maximumByteCount">The maximum number of bytes which the result may take in UTF-8.</param>
    /// <returns>The text, or its beginning which fits into the specified number of bytes.</returns>
    internal static string FitIntoField(string text, int maximumByteCount)
    {
        if (Encoding.UTF8.GetByteCount(text) <= maximumByteCount)
        {
            return text;
        }

        var result = new StringBuilder();
        var byteCount = 0;
        var elements = StringInfo.GetTextElementEnumerator(text);
        while (elements.MoveNext())
        {
            var element = elements.GetTextElement();
            byteCount += Encoding.UTF8.GetByteCount(element);
            if (byteCount > maximumByteCount)
            {
                break;
            }

            result.Append(element);
        }

        return result.ToString();
    }

    private static ValueTask SendCommandAsync(IConnection connection, ChatCommandInfo command, byte index, byte count)
    {
        // The client can't show more parameters than fit into one message, and a command
        // with that many parameters wouldn't be usable anyway.
        var parameters = command.Parameters.Take(byte.MaxValue).ToList();

        int Write()
        {
            var size = AvailableChatCommandRef.GetRequiredSize(parameters.Count);
            var span = connection.Output.GetSpan(size)[..size];
            var packet = new AvailableChatCommandRef(span)
            {
                Index = index,
                Count = count,
                MinimumCharacterStatus = command.MinimumCharacterStatus.Convert(),
                ParameterCount = (byte)parameters.Count,
                Command = FitIntoField(command.Command, CommandLength),
                Name = FitIntoField(command.Name, NameLength),
                Description = FitIntoField(command.Description, DescriptionLength),
            };

            for (int i = 0; i < parameters.Count; i++)
            {
                var parameter = parameters[i];
                var target = packet[i];
                target.IsRequired = parameter.IsRequired;
                target.Type = GetParameterType(parameter.TypeName);
                target.Name = FitIntoField(parameter.Name, ParameterNameLength);
                target.ShortName = FitIntoField(parameter.ShortName ?? string.Empty, ParameterShortNameLength);
                target.ValidValues = FitIntoField(string.Join('|', parameter.ValidValues), ParameterValidValuesLength);
                target.ValueReference = ConvertValueReference(parameter.ValueReference);
                target.ValueReferenceGroupWith = FitIntoField(parameter.ValueReferenceGroupWith ?? string.Empty, ParameterValueReferenceGroupLength);
                if (parameter is { Minimum: { } minimum, Maximum: { } maximum })
                {
                    // The packet transports them as signed values in the bits of unsigned fields.
                    target.HasRange = true;
                    target.Minimum = unchecked((ulong)minimum);
                    target.Maximum = unchecked((ulong)maximum);
                }
            }

            return size;
        }

        return connection.SendAsync(Write);
    }

    private static PacketValueReference ConvertValueReference(ValueReference valueReference)
    {
        return valueReference switch
        {
            ValueReference.CharacterName => PacketValueReference.CharacterName,
            ValueReference.AccountName => PacketValueReference.AccountName,
            ValueReference.GuildName => PacketValueReference.GuildName,
            ValueReference.Map => PacketValueReference.Map,
            ValueReference.MapCoordinateX => PacketValueReference.MapCoordinateX,
            ValueReference.MapCoordinateY => PacketValueReference.MapCoordinateY,
            ValueReference.ItemGroup => PacketValueReference.ItemGroup,
            ValueReference.ItemNumber => PacketValueReference.ItemNumber,
            ValueReference.MonsterNumber => PacketValueReference.MonsterNumber,
            ValueReference.ObjectId => PacketValueReference.ObjectId,
            ValueReference.SkillNumber => PacketValueReference.SkillNumber,
            ValueReference.LanguageIsoCode => PacketValueReference.LanguageIsoCode,
            _ => PacketValueReference.None,
        };
    }

    private static ChatCommandParameterType GetParameterType(string typeName)
    {
        return typeName switch
        {
            nameof(Boolean) => ChatCommandParameterType.Boolean,
            nameof(Byte) or nameof(SByte)
                or nameof(Int16) or nameof(UInt16)
                or nameof(Int32) or nameof(UInt32)
                or nameof(Int64) or nameof(UInt64) => ChatCommandParameterType.Number,
            _ => ChatCommandParameterType.Text,
        };
    }
}
