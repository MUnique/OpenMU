// <copyright file="MapTilePicker.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Components.Characters;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.Web.AdminPanel.Operations.Characters;
using MUnique.OpenMU.Web.Shared;

/// <summary>
/// Lets the user select a map and a tile on its terrain.
/// </summary>
public partial class MapTilePicker : ComponentBase
{
    private const int Scale = 2;
    private const int ImageSize = 256 * Scale;

    private IReadOnlyList<CharacterMap> _maps = [];
    private GameMapTerrain? _terrain;
    private Guid _terrainMapId;
    private string? _image;

    /// <summary>
    /// Gets or sets the selected place.
    /// </summary>
    [Parameter]
    public CharacterMap? Value { get; set; }

    /// <summary>
    /// Gets or sets the callback which is invoked when another place is selected.
    /// </summary>
    [Parameter]
    public EventCallback<CharacterMap?> ValueChanged { get; set; }

    /// <summary>
    /// Gets or sets the prefix of the identifiers of the inputs.
    /// </summary>
    [Parameter]
    public string Id { get; set; } = "place";

    [Inject]
    private CharacterReadOperations Characters { get; set; } = null!;

    /// <inheritdoc />
    protected override async Task OnParametersSetAsync()
    {
        if (this._maps.Count == 0)
        {
            this._maps = await this.Characters.GetPossibleMapsAsync(default).ConfigureAwait(true);
        }

        if (this.Value is { } value && value.MapId != this._terrainMapId)
        {
            this._terrain = await this.Characters.GetTerrainAsync(value.MapId, default).ConfigureAwait(true);
            this._image = this._terrain.ToPngDataUrl();
            this._terrainMapId = value.MapId;
        }
    }

    private static byte ToCoordinate(double offset) => (byte)Math.Clamp((int)offset / Scale, 0, byte.MaxValue);

    private Task OnMapChangedAsync(ChangeEventArgs args)
        => Guid.TryParse(args.Value as string, out var mapId) && this._maps.FirstOrDefault(map => map.MapId == mapId) is { } map
            ? this.ValueChanged.InvokeAsync(map with { X = this.Value?.X ?? 0, Y = this.Value?.Y ?? 0 })
            : Task.CompletedTask;

    private Task OnCoordinateChangedAsync(ChangeEventArgs args, bool isX)
    {
        if (this.Value is not { } value || !byte.TryParse(args.Value as string, out var coordinate))
        {
            return Task.CompletedTask;
        }

        return this.ValueChanged.InvokeAsync(isX ? value with { X = coordinate } : value with { Y = coordinate });
    }

    private Task OnTileClickedAsync(MouseEventArgs args)
        => this.ValueChanged.InvokeAsync(this.Value! with { X = ToCoordinate(args.OffsetY), Y = ToCoordinate(args.OffsetX) });
}
