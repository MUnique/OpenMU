// <copyright file="AttributeRequirement.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.DataModel.Configuration.Items;

using MUnique.OpenMU.Annotations;
using MUnique.OpenMU.AttributeSystem;

/// <summary>
/// Defines for which purposes an attribute requirement applies.
/// </summary>
public enum AttributeRequirementTarget
{
    /// <summary>
    /// The requirement applies for both usage and learning.
    /// </summary>
    Both = 0,

    /// <summary>
    /// The requirement applies when using or executing the owning object.
    /// </summary>
    Usage = 1,

    /// <summary>
    /// The requirement applies when learning the owning skill.
    /// </summary>
    Learning = 2,
}

/// <summary>
/// Defines a requirement of an attribute with the specified value.
/// </summary>
[Cloneable]
public partial class AttributeRequirement
{
    /// <summary>
    /// Gets or sets the attribute which is required.
    /// </summary>
    [Required]
    public virtual AttributeDefinition? Attribute { get; set; }

    /// <summary>
    /// Gets or sets the minimum value the attribute needs to have.
    /// </summary>
    public int MinimumValue { get; set; }

    /// <summary>
    /// Gets or sets the minimum item level at which this requirement applies.
    /// </summary>
    public byte? MinimumItemLevel { get; set; }

    /// <summary>
    /// Gets or sets for which purposes this requirement applies.
    /// </summary>
    public AttributeRequirementTarget Target { get; set; } = AttributeRequirementTarget.Both;

    /// <inheritdoc />
    public override string ToString()
    {
        return $"{this.Attribute}: {this.MinimumValue}";
    }
}