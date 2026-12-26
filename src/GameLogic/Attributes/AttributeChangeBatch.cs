// <copyright file="AttributeChangeBatch.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Attributes;

using MUnique.OpenMU.AttributeSystem;

/// <summary>
/// Collects the attributes which changed while an <see cref="ItemAwareAttributeSystem"/> deferred its
/// notifications, so that the caller can publish them after a critical section instead of inside it.
/// </summary>
/// <remarks>
/// The batch holds the attributes, not their values: an attribute which changed several times is
/// reported once, at the position of its first change, with the value it has when it gets published.
/// </remarks>
public sealed class AttributeChangeBatch : IDisposable
{
    private readonly ItemAwareAttributeSystem _attributeSystem;
    private readonly HashSet<AttributeDefinition> _definitions = new();
    private readonly List<IAttribute> _changes = new();

    private IReadOnlyList<IAttribute> _completedChanges = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="AttributeChangeBatch"/> class.
    /// </summary>
    /// <param name="attributeSystem">The attribute system which defers its notifications to this batch.</param>
    internal AttributeChangeBatch(ItemAwareAttributeSystem attributeSystem)
    {
        this._attributeSystem = attributeSystem;
    }

    /// <summary>
    /// Gets the attributes which changed while the notifications were deferred, one per
    /// <see cref="AttributeDefinition"/>, in the order they changed first. It stays empty until the
    /// batch is disposed, because only then the deferral has ended and the changes are final.
    /// </summary>
    public IReadOnlyList<IAttribute> Changes => this._completedChanges;

    /// <inheritdoc/>
    public void Dispose()
    {
        this._attributeSystem.EndDeferral(this);
    }

    /// <summary>
    /// Adds a changed attribute.
    /// </summary>
    /// <param name="attribute">The changed attribute.</param>
    internal void Add(IAttribute attribute)
    {
        if (this._definitions.Add(attribute.Definition))
        {
            this._changes.Add(attribute);
        }
    }

    /// <summary>
    /// Freezes the collected changes, because no further notification is deferred to this batch.
    /// </summary>
    internal void Complete()
    {
        this._completedChanges = this._changes.ToArray();
    }
}
