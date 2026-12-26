// <copyright file="ItemSpecificationEditor.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Components.Characters;

using Microsoft.AspNetCore.Components;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Web.AdminPanel.Operations.Characters;

/// <summary>
/// Edits the level and the options of an item, and shows how it will look like.
/// </summary>
public partial class ItemSpecificationEditor : ComponentBase
{
    private const int NoSocket = -2;
    private const int EmptySocket = -1;

    private ItemSpecification? _describedValue;
    private ItemDescription? _description;

    /// <summary>
    /// Gets or sets the options which the item offers.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public ItemChoices Choices { get; set; } = null!;

    /// <summary>
    /// Gets or sets the specification.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public ItemSpecification Value { get; set; } = null!;

    /// <summary>
    /// Gets or sets the callback which is invoked when the specification changes.
    /// </summary>
    [Parameter]
    public EventCallback<ItemSpecification> ValueChanged { get; set; }

    /// <summary>
    /// Gets or sets the options which the item keeps, because the specification can't describe them.
    /// </summary>
    [Parameter]
    public IReadOnlyList<string> KeptOptions { get; set; } = [];

    /// <summary>
    /// Gets or sets the prefix of the identifiers of the inputs.
    /// </summary>
    [Parameter]
    public string Id { get; set; } = "item";

    [Inject]
    private CharacterReadOperations Characters { get; set; } = null!;

    private IReadOnlyList<SocketSpecification?> Sockets => this.Value.Sockets ?? new SocketSpecification?[this.Choices.MaximumSockets];

    private int HarmonyIndex => this.Choices.Harmony.ToList().FindIndex(option => option.Value == this.Value.HarmonyOption && option.Level == this.Value.HarmonyLevel);

    /// <inheritdoc />
    protected override async Task OnParametersSetAsync()
    {
        if (this._describedValue != this.Value)
        {
            var value = this.Value;
            var description = await this.Characters.DescribeAsync(value, default).ConfigureAwait(true);
            if (value == this.Value)
            {
                this._description = description;
                this._describedValue = value;
            }
        }
    }

    private static byte Parse(ChangeEventArgs args) => byte.TryParse(args.Value as string, out var value) ? value : (byte)0;

    private Task SetAsync(ItemSpecification value) => this.ValueChanged.InvokeAsync(value);

    private Task OnHarmonyChangedAsync(ChangeEventArgs args)
    {
        var option = int.TryParse(args.Value as string, out var index) ? this.Choices.Harmony.ElementAtOrDefault(index) : null;
        return this.SetAsync(this.Value with { HarmonyOption = option?.Value, HarmonyLevel = option?.Level ?? 0 });
    }

    private int GetSocketIndex(int slot)
    {
        if (slot >= this.Sockets.Count)
        {
            return NoSocket;
        }

        return this.Sockets[slot] is { } socket
            ? this.Choices.Sockets.ToList().FindIndex(option => option.Element == socket.Element && option.Value == socket.Number && option.Level == socket.Level)
            : EmptySocket;
    }

    private Task OnSocketChangedAsync(int slot, ChangeEventArgs args)
    {
        if (!int.TryParse(args.Value as string, out var index))
        {
            return Task.CompletedTask;
        }

        var sockets = this.Sockets.ToList();
        if (index == NoSocket)
        {
            sockets.RemoveRange(Math.Min(slot, sockets.Count), Math.Max(sockets.Count - slot, 0));
        }
        else
        {
            while (sockets.Count <= slot)
            {
                sockets.Add(null);
            }

            sockets[slot] = this.Choices.Sockets.ElementAtOrDefault(index) is { } option ? new SocketSpecification(option.Element, option.Value, option.Level) : null;
        }

        return this.SetAsync(this.Value with { Sockets = sockets });
    }
}
