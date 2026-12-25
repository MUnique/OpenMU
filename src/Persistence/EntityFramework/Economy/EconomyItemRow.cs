// <copyright file="EconomyItemRow.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.EntityFramework.Economy;

using System.Globalization;
using MUnique.OpenMU.Persistence.Economy;

/// <summary>A row of the queries of the <see cref="EconomyRepository"/> which return items.</summary>
internal sealed class EconomyItemRow
{
    /// <summary>Gets or sets the identifier of the item.</summary>
    public Guid Id { get; set; }

    /// <summary>Gets or sets the identifier of the definition.</summary>
    public Guid DefinitionId { get; set; }

    /// <summary>Gets or sets the login name.</summary>
    public string LoginName { get; set; } = string.Empty;

    /// <summary>Gets or sets the character name.</summary>
    public string? CharacterName { get; set; }

    /// <summary>Gets or sets the <see cref="ItemPlace"/>.</summary>
    public int Place { get; set; }

    /// <summary>Gets or sets the slot.</summary>
    public short Slot { get; set; }

    /// <summary>Gets or sets the item level.</summary>
    public short Level { get; set; }

    /// <summary>Gets or sets the durability.</summary>
    public double Durability { get; set; }

    /// <summary>Gets or sets a value indicating whether the item has its skill.</summary>
    public bool HasSkill { get; set; }

    /// <summary>Gets or sets the number of sockets.</summary>
    public int SocketCount { get; set; }

    /// <summary>Gets or sets the options, e.g. <c>id:level:index,id:level:index</c>.</summary>
    public string? Options { get; set; }

    /// <summary>Gets or sets the identifiers of the set pieces, separated by commas.</summary>
    public string? Sets { get; set; }

    /// <summary>Gets or sets the number of the group.</summary>
    public long GroupNumber { get; set; }

    /// <summary>Gets or sets the number of items of the group.</summary>
    public long GroupSize { get; set; }

    /// <summary>Gets or sets the number of all groups.</summary>
    public long GroupCount { get; set; }

    /// <summary>Creates the item.</summary>
    /// <returns>The item.</returns>
    public StoredItem ToItem() => new(
        this.Id,
        this.DefinitionId,
        this.LoginName,
        this.CharacterName,
        (ItemPlace)this.Place,
        (byte)this.Slot,
        (byte)this.Level,
        this.Durability,
        this.HasSkill,
        this.SocketCount,
        (this.Options ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries).Select(ParseOption).ToList(),
        (this.Sets ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries).Select(Guid.Parse).ToList());

    private static StoredItemOption ParseOption(string text)
    {
        var parts = text.Split(':');
        return new StoredItemOption(Guid.Parse(parts[0]), int.Parse(parts[1], CultureInfo.InvariantCulture), int.Parse(parts[2], CultureInfo.InvariantCulture));
    }
}
