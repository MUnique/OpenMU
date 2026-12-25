// <copyright file="UpdateChanges.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Components.ConfigurationUpdates;

using System.Globalization;
using Microsoft.AspNetCore.Components;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Web.AdminPanel.Properties;

/// <summary>
/// Shows what a configuration update changes, grouped by the changed objects.
/// </summary>
public partial class UpdateChanges
{
    /// <summary>Some updates change hundreds of monsters.</summary>
    private const int InitiallyVisibleGroups = 50;

    private int _visibleGroups = InitiallyVisibleGroups;

    private IReadOnlyList<IGrouping<(Type RootType, Guid RootId, string RootName), PendingChange>> _groups = [];

    /// <summary>
    /// Gets or sets the changes.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public IReadOnlyList<PendingChange> Changes { get; set; } = [];

    /// <summary>
    /// Gets or sets a value indicating whether single values can be kept.
    /// </summary>
    [Parameter]
    public bool CanKeepValues { get; set; }

    /// <summary>
    /// Gets or sets the values which are kept. The component changes it.
    /// </summary>
    [Parameter]
    public ISet<PendingValueKey> KeptValues { get; set; } = new HashSet<PendingValueKey>();

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        this._groups = this.Changes.GroupBy(change => (change.RootType, change.RootId, change.RootName)).ToList();
    }

    private static string GetCaption(PendingChange change)
    {
        var property = change.Property is { } propertyName ? change.ObjectType.GetPropertyCaption(propertyName) : null;
        if (change.IsRoot)
        {
            return property ?? change.ObjectType.GetTypeCaption();
        }

        // The names of e.g. attributes end with their new value, which has its own column.
        var suffix = $": {change.After}";
        var name = change.Kind == PendingChangeKind.Modified && change.ObjectName.EndsWith(suffix, StringComparison.Ordinal)
            ? change.ObjectName[..^suffix.Length]
            : change.ObjectName;
        var type = change.ObjectType.GetTypeCaption();
        var target = string.IsNullOrWhiteSpace(name) || name == change.ObjectType.FullName ? type : $"{type}: {name}";
        return property is null ? target : $"{target} – {property}";
    }

    private static string Format(object? value, object? other)
    {
        return value switch
        {
            null => "–",
            bool flag => flag ? Resources.Yes : Resources.No,
            LocalizedString text when other is LocalizedString otherText && text.ToString() == otherText.ToString() => text.Value ?? string.Empty,
            byte[] data => string.Format(Resources.ByteCount, data.Length),
            IFormattable formattable => formattable.ToString(null, CultureInfo.CurrentCulture),
            _ => value.ToString() ?? string.Empty,
        };
    }

    private void OnValueToggled(PendingValueKey key, bool isChecked)
    {
        if (isChecked)
        {
            this.KeptValues.Remove(key);
        }
        else
        {
            this.KeptValues.Add(key);
        }
    }
}
