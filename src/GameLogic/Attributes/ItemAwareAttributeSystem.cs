// <copyright file="ItemAwareAttributeSystem.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Attributes;

using System.Collections.Concurrent;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;

/// <summary>
/// An attribute system which considers items of a character.
/// </summary>
public sealed class ItemAwareAttributeSystem : AttributeSystem
{
    /// <summary>
    /// Serializes starting and ending a deferral with the change notifications, so a change is either
    /// collected by the batch or raised as event - never lost and never both.
    /// </summary>
    private readonly object _deferralLock = new();

    private AttributeChangeBatch? _activeBatch;

    /// <summary>
    /// Initializes a new instance of the <see cref="ItemAwareAttributeSystem" /> class.
    /// </summary>
    /// <param name="account">The account.</param>
    /// <param name="character">The character.</param>
    /// <param name="gameConfiguration">The game configuration with global attributes.</param>
    public ItemAwareAttributeSystem(Account account, Character character, GameConfiguration gameConfiguration)
        : base(
            GetStatAttributes(account, character),
            character.CharacterClass!.BaseAttributeValues.Concat(gameConfiguration.GlobalBaseAttributeValues),
            character.CharacterClass.AttributeCombinations.Concat(gameConfiguration.GlobalAttributeCombinations))
    {
        this.ItemPowerUps = new ConcurrentDictionary<Item, IReadOnlyList<PowerUpWrapper>>();
        foreach (var attribute in this)
        {
            this.OnAttributeAdded(attribute);
        }
    }

    /// <summary>
    /// Occurs when an attribute value changed.
    /// </summary>
    public event EventHandler<IAttribute>? AttributeValueChanged;

    /// <summary>
    /// Gets the item power ups.
    /// </summary>
    public IDictionary<Item, IReadOnlyList<PowerUpWrapper>> ItemPowerUps { get; }

    /// <summary>
    /// Gets or sets the item set power ups.
    /// </summary>
    public IReadOnlyList<PowerUpWrapper>? ItemSetPowerUps { get; set; }

    /// <inheritdoc />
    public override string ToString()
    {
        var stringBuilder = new StringBuilder();
        stringBuilder.Append(base.ToString());
        stringBuilder.AppendLine("Item Power Ups:");
        foreach (var (item, powerUps) in this.ItemPowerUps)
        {
            stringBuilder.Append(" ").AppendLine(item.ToString());
            foreach (var powerUp in powerUps)
            {
                stringBuilder.Append("  ").AppendLine(powerUp.ToString());
            }
        }

        if (this.ItemSetPowerUps != null)
        {
            stringBuilder.AppendLine("Item Set Power Ups:");
            foreach (var attribute in this.ItemSetPowerUps)
            {
                stringBuilder.Append(" ").AppendLine(attribute.ToString());
            }
        }

        return stringBuilder.ToString();
    }

    /// <summary>
    /// Defers the <see cref="AttributeValueChanged"/> notifications, so that they can be sent after a
    /// critical section instead of inside it. Dispose the returned batch to end the deferral; only then
    /// <see cref="AttributeChangeBatch.Changes"/> contains the changed attributes.
    /// </summary>
    /// <returns>The batch which collects the changes of this deferral.</returns>
    /// <exception cref="InvalidOperationException">A deferral is already active.</exception>
    /// <remarks>
    /// Only the aggregate event is deferred. A subscription to the <see cref="IElement.ValueChanged"/> of a
    /// single attribute still fires immediately - the aggregate event is the seam which has an await in
    /// its handler, which is why it is the one that must not run inside a lock.
    /// </remarks>
    public AttributeChangeBatch DeferNotifications()
    {
        var batch = new AttributeChangeBatch(this);
        lock (this._deferralLock)
        {
            if (this._activeBatch is not null)
            {
                throw new InvalidOperationException("Attribute notifications are already deferred.");
            }

            this._activeBatch = batch;
        }

        return batch;
    }

    /// <summary>
    /// Ends the deferral of the specified batch, if it's still the active one.
    /// </summary>
    /// <param name="batch">The batch which ends its deferral.</param>
    internal void EndDeferral(AttributeChangeBatch batch)
    {
        lock (this._deferralLock)
        {
            if (!ReferenceEquals(this._activeBatch, batch))
            {
                return;
            }

            this._activeBatch = null;
            batch.Complete();
        }
    }

    /// <inheritdoc />
    protected override void OnAttributeAdded(IAttribute attribute)
    {
        base.OnAttributeAdded(attribute);
        attribute.ValueChanged += this.OnAttributeValueChanged;
    }

    /// <inheritdoc />
    protected override void OnAttributeRemoved(IAttribute attribute)
    {
        attribute.ValueChanged -= this.OnAttributeValueChanged;
        base.OnAttributeRemoved(attribute);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Also releases the power-ups of the items, because they wrap elements of the item configuration.
    /// </remarks>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            this.AttributeValueChanged = null;
            foreach (var attribute in this)
            {
                attribute.ValueChanged -= this.OnAttributeValueChanged;
            }

            this.ReleaseItemPowerUps();
        }

        base.Dispose(disposing);
    }

    /// <summary>
    /// Gets the stat attributes of the character and its account, without duplicates.
    /// The attribute system holds exactly one attribute per <see cref="AttributeDefinition"/>, so a
    /// duplicated definition would fail the construction of the whole system - and with it the login
    /// of the character. Duplicates can exist in the stored data, e.g. when a data update added a stat
    /// attribute to a character class which already had it, and every character of that class then got
    /// the attribute twice. The character's own attribute wins over the one of its account.
    /// </summary>
    /// <param name="account">The account.</param>
    /// <param name="character">The character.</param>
    /// <returns>The distinct stat attributes of the character and its account.</returns>
    private static IEnumerable<IAttribute> GetStatAttributes(Account account, Character character)
    {
        return character.Attributes.Concat(account.Attributes)
            .DistinctBy(attribute => attribute.Definition);
    }

    private void ReleaseItemPowerUps()
    {
        foreach (var powerUpWrapper in this.ItemPowerUps.SelectMany(p => p.Value))
        {
            powerUpWrapper.Dispose();
        }

        this.ItemPowerUps.Clear();

        if (this.ItemSetPowerUps is { } itemSetPowerUps)
        {
            foreach (var powerUp in itemSetPowerUps)
            {
                powerUp.Dispose();
            }

            this.ItemSetPowerUps = null;
        }
    }

    /// <summary>
    /// Called when an attribute value changed. Forwards the event to <see cref="AttributeValueChanged"/>.
    /// </summary>
    /// <param name="sender">The sender.</param>
    /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
    private void OnAttributeValueChanged(object? sender, EventArgs e)
    {
        if (sender is not IAttribute attribute)
        {
            return;
        }

        // Collecting and ending the deferral share the lock, so a change which races the end of a
        // batch is either collected before it is frozen or raised as event afterwards.
        lock (this._deferralLock)
        {
            if (this._activeBatch is { } batch)
            {
                batch.Add(attribute);
                return;
            }
        }

        this.AttributeValueChanged?.Invoke(this, attribute);
    }
}
