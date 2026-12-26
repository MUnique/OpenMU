// <copyright file="PlugInDataExtensions.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.EntityFramework.Extensions.ModelBuilder;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MUnique.OpenMU.Persistence.EntityFramework.Model;

/// <summary>
/// Applies the model settings of the plug-in data registry entities.
/// </summary>
internal static class PlugInDataExtensions
{
    /// <summary>
    /// Applies the settings for the <see cref="PlugInDataInstallation"/> entity.
    /// </summary>
    /// <param name="builder">The builder.</param>
    public static void Apply(this EntityTypeBuilder<PlugInDataInstallation> builder)
    {
        builder.HasIndex(installation => installation.PlugInId).IsUnique();
    }

    /// <summary>
    /// Applies the settings for the <see cref="PlugInDataOwnership"/> entity.
    /// </summary>
    /// <param name="builder">The builder.</param>
    public static void Apply(this EntityTypeBuilder<PlugInDataOwnership> builder)
    {
        builder.HasIndex(ownership => new { ownership.PlugInId, ownership.LogicalKey }).IsUnique();
        builder.HasIndex(ownership => ownership.EntityId).IsUnique();
    }
}
