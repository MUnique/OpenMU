// <copyright file="InboxExtensions.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.EntityFramework.Extensions.ModelBuilder;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MUnique.OpenMU.Persistence.EntityFramework.Model;

/// <summary>
/// Extensions for the <see cref="EntityTypeBuilder{InboxEntry}"/>.
/// </summary>
internal static class InboxExtensions
{
    /// <summary>
    /// Applies the settings for the <see cref="InboxEntry"/> entity.
    /// </summary>
    /// <param name="builder">The builder.</param>
    public static void Apply(this EntityTypeBuilder<InboxEntry> builder)
    {
        // The unique indexes make concurrent senders safe: the later one is rejected and tries it again.
        builder.HasIndex(entry => new { entry.CharacterId, entry.Number }).IsUnique();
        builder.HasIndex(entry => entry.Reference).IsUnique();
        builder.HasOne<Character>()
            .WithMany()
            .HasForeignKey(entry => entry.CharacterId)
            .OnDelete(DeleteBehavior.Cascade);

        // When everything is claimed, the storage is deleted, but not the entry. The other way around, a trigger of the
        // database deletes the storage of a deleted entry, also when the entry is deleted with its character.
        builder.HasOne(entry => entry.RawAttachments).WithOne().OnDelete(DeleteBehavior.SetNull);
    }
}
