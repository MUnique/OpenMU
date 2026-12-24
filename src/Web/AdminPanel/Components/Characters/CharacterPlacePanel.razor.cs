// <copyright file="CharacterPlacePanel.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Components.Characters;

using Microsoft.AspNetCore.Components;
using MUnique.OpenMU.Web.AdminPanel.Operations.Characters;
using MUnique.OpenMU.Web.AdminPanel.Properties;

/// <summary>
/// Moves a character to another place.
/// </summary>
public partial class CharacterPlacePanel : CharacterPanel
{
    private CharacterMap? _target;
    private CharacterDetails? _shownCharacter;

    [Inject]
    private CharacterTaskOperations Tasks { get; set; } = null!;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (this._shownCharacter != this.Character)
        {
            this._shownCharacter = this.Character;
            this._target = this.Character.Place ?? this.Character.SafePlace;
        }
    }

    private Task RescueAsync()
        => this.RunAsync(Resources.RescueCharacter, (apply, token) => this.Tasks.RescueAsync(this.Character.Name, apply, token, default));

    private Task MoveAsync()
    {
        var target = this._target!;
        return this.RunAsync(Resources.MoveCharacter, (apply, token) => this.Tasks.MoveAsync(this.Character.Name, target.MapId, target.X, target.Y, apply, token, default));
    }
}
