// <copyright file="ModalInitialItem.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Components.InitialItems;

using System.ComponentModel.DataAnnotations;
using System.Reflection;
using Microsoft.AspNetCore.Components;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.PlugIns.InitialItems;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Web.Shared.Components.Modal;

/// <summary>
/// A modal dialog which edits an <see cref="InitialItem"/>. Unlike the generic form, it only offers
/// the options which fit to the selected item, and the excellent options as check boxes.
/// </summary>
public partial class ModalInitialItem
{
    /// <summary>
    /// Gets or sets the modal instance.
    /// </summary>
    [Parameter]
    public ModalInstance Modal { get; set; } = null!;

    /// <summary>
    /// Gets or sets the edited item. It's changed while editing, so it should be a copy.
    /// </summary>
    [Parameter]
    public InitialItem Item { get; set; } = null!;

    /// <summary>
    /// Gets or sets the persistence context which is required for the lookups.
    /// </summary>
    [Parameter]
    public IContext PersistenceContext { get; set; } = null!;

    private int DurationDays
    {
        get => this.Item.Duration.Days;
        set => this.SetDuration(value, this.DurationHours, this.DurationMinutes);
    }

    private int DurationHours
    {
        get => this.Item.Duration.Hours;
        set => this.SetDuration(this.DurationDays, value, this.DurationMinutes);
    }

    private int DurationMinutes
    {
        get => this.Item.Duration.Minutes;
        set => this.SetDuration(this.DurationDays, this.DurationHours, value);
    }

    private static string Caption(string propertyName) => typeof(InitialItem).GetPropertyCaption(propertyName);

    private static string? Description(string propertyName) => typeof(InitialItem).GetProperty(propertyName)?.GetCustomAttribute<DisplayAttribute>()?.GetDescription();

    private static byte SetBits(byte value, int bits, bool isSet)
    {
        return (byte)(isSet ? value | bits : value & ~bits);
    }

    private void SetDuration(int days, int hours, int minutes)
    {
        var duration = TimeSpan.FromDays(Math.Max(0, days)) + TimeSpan.FromHours(Math.Max(0, hours)) + TimeSpan.FromMinutes(Math.Max(0, minutes));
        this.Item.Duration = duration;
    }

    private void OnDefinitionChanged()
    {
        InitialItemOptions.RemoveUnfittingOptions(this.Item);
    }

    private void SetAllExcellentOptions(IEnumerable<IncreasableItemOption> options, bool isSet)
    {
        var bits = options.Aggregate(0, (mask, o) => mask | (1 << (o.Number - 1)));
        this.Item.ExcellentOptions = SetBits(this.Item.ExcellentOptions, bits, isSet);
    }

    private Task SubmitAsync()
    {
        return this.Modal.CloseAsync(ModalResult.Ok(this.Item));
    }

    private Task CancelAsync()
    {
        return this.Modal.CancelAsync();
    }
}
