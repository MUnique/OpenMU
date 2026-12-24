// <copyright file="PacketDetail.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Components.NetworkAnalyzer;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using MUnique.OpenMU.Network.Analyzer;
using MUnique.OpenMU.Network.Packets;
using MUnique.OpenMU.Network.PlugIns;

/// <summary>
/// Shows the content of a selected data packet.
/// </summary>
/// <remarks>
/// The bytes of each extracted field get the same color in the raw data as the field in the
/// extracted information, so it's visible which bytes a value was read from.
/// </remarks>
public partial class PacketDetail
{
    /// <summary>
    /// The number of distinct field colors, which are defined in <c>PacketDetail.razor.css</c>.
    /// </summary>
    private const int FieldColorCount = 8;

    /// <summary>
    /// The owner of a byte which belongs to the header of the packet.
    /// </summary>
    private const int HeaderOwner = -2;

    /// <summary>
    /// The owner of a byte which isn't covered by a field.
    /// </summary>
    private const int NoOwner = -1;

    private Packet? _analyzedPacket;

    private PacketAnalyzer? _analyzerOfStructure;

    private ClientVersion _versionOfStructure;

    private PacketStructureInfo? _structure;

    /// <summary>
    /// Gets or sets the packet whose content should be shown.
    /// </summary>
    [Parameter]
    public Packet? Packet { get; set; }

    /// <summary>
    /// Gets or sets the analyzer which extracts the information of the packet.
    /// </summary>
    [Parameter]
    public PacketAnalyzer? Analyzer { get; set; }

    /// <summary>
    /// Gets or sets the client version which applies to the packet.
    /// </summary>
    [Parameter]
    public ClientVersion ClientVersion { get; set; }

    /// <summary>
    /// Gets or sets the error which occurred when the structure of the packet was extracted.
    /// </summary>
    private string? ExtractionError { get; set; }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        // The detail is rendered again with each arriving packet, so the structure is only
        // extracted when it can actually be different.
        if (ReferenceEquals(this._analyzedPacket, this.Packet)
            && ReferenceEquals(this._analyzerOfStructure, this.Analyzer)
            && this._versionOfStructure == this.ClientVersion)
        {
            return;
        }

        this._analyzedPacket = this.Packet;
        this._analyzerOfStructure = this.Analyzer;
        this._versionOfStructure = this.ClientVersion;
        this._structure = null;
        this.ExtractionError = null;

        if (this.Packet is not { } packet || this.Analyzer is not { } analyzer)
        {
            return;
        }

        try
        {
            this._structure = analyzer.ExtractStructure(packet, this.ClientVersion);
        }
        catch (Exception ex)
        {
            this.ExtractionError = $"{ex.GetType().Name}: {ex.Message}";
        }
    }

    private static string GetFieldClass(int fieldIndex, PacketFieldInfo field)
    {
        return field.Length > 0
            ? $"packet-field-{fieldIndex % FieldColorCount}"
            : "packet-field-missing";
    }

    /// <summary>
    /// Determines which field each byte of the packet belongs to.
    /// </summary>
    /// <param name="length">The length of the packet.</param>
    /// <returns>The index of the field per byte, <see cref="HeaderOwner"/> or <see cref="NoOwner"/>.</returns>
    /// <remarks>
    /// Fields of less than 8 bits share their byte, which is then shown in the color of the first one.
    /// </remarks>
    private int[] GetByteOwners(int length)
    {
        var owners = new int[length];
        Array.Fill(owners, NoOwner);
        if (this._structure is not { } structure)
        {
            return owners;
        }

        owners.AsSpan(0, structure.HeaderLength).Fill(HeaderOwner);
        for (var fieldIndex = 0; fieldIndex < structure.Fields.Count; fieldIndex++)
        {
            var field = structure.Fields[fieldIndex];
            var end = Math.Min(length, field.Offset + field.Length);
            for (var i = Math.Max(0, field.Offset); i < end; i++)
            {
                if (owners[i] < 0)
                {
                    owners[i] = fieldIndex;
                }
            }
        }

        return owners;
    }

    private string GetTitle(int byteIndex)
    {
        if (this._structure is not { } structure)
        {
            return string.Empty;
        }

        return string.Join(
            Environment.NewLine,
            structure.Fields
                .Where(field => field.Offset <= byteIndex && byteIndex < field.Offset + field.Length)
                .Select(field => $"{field.Name}: {field.Value}"));
    }

    /// <summary>
    /// Renders the raw data of the packet, where consecutive bytes of the same field are
    /// grouped into one element in the color of the field.
    /// </summary>
    /// <returns>The fragment which renders the raw data.</returns>
    private RenderFragment RenderRawData() => builder =>
    {
        if (this.Packet is not { } packet)
        {
            return;
        }

        var data = packet.Data;
        var owners = this.GetByteOwners(data.Length);
        var start = 0;
        for (var end = 1; end <= data.Length; end++)
        {
            if (end < data.Length && owners[end] == owners[start])
            {
                continue;
            }

            this.RenderSegment(builder, data.AsSpan(start, end - start), start, owners[start]);
            start = end;
        }
    };

    private void RenderSegment(RenderTreeBuilder builder, Span<byte> segment, int offset, int owner)
    {
        if (offset > 0)
        {
            builder.AddContent(0, " ");
        }

        builder.OpenElement(1, "span");
        if (owner >= 0 && this._structure is { } structure)
        {
            builder.AddAttribute(2, "class", "packet-field " + GetFieldClass(owner, structure.Fields[owner]));
            builder.AddAttribute(3, "title", this.GetTitle(offset));
        }
        else if (owner == HeaderOwner)
        {
            builder.AddAttribute(2, "class", "packet-header");
        }
        else
        {
            // Bytes which aren't covered by a field are shown without highlighting.
        }

        builder.AddContent(4, segment.AsString());
        builder.CloseElement();
    }
}
