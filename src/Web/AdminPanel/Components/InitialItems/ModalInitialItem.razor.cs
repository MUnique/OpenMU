// <copyright file="ModalInitialItem.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Components.InitialItems;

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

    private static string Caption(string propertyName) => typeof(InitialItem).GetPropertyCaption(propertyName);

    private static byte SetBits(byte value, int bits, bool isSet)
    {
        return (byte)(isSet ? value | bits : value & ~bits);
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
