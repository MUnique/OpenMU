// <copyright file="CharacterLivePanel.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Components.Characters;

using Microsoft.AspNetCore.Components;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Operations.Characters;
using MUnique.OpenMU.Web.AdminPanel.Properties;

/// <summary>
/// Changes a character which is in the game.
/// </summary>
public partial class CharacterLivePanel : CharacterPanel
{
    private CharacterMap? _target;
    private CharacterDetails? _shownCharacter;
    private ItemSpecification? _item;
    private int _level = 1;
    private int _money;

    [Inject]
    private LiveGameOperations LiveGame { get; set; } = null!;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (this._shownCharacter?.CharacterId != this.Character.CharacterId)
        {
            this._target = this.Character.Place ?? this.Character.SafePlace;
            this._level = (int)this.Character.Values.GetValueOrDefault("level", 1);
        }

        this._shownCharacter = this.Character;
    }

    private Task TeleportAsync()
    {
        var target = this._target!;
        return this.RunAsync(Resources.TeleportCharacter, (apply, token) => this.LiveGame.TeleportAsync(this.Character.Name, (ushort)target.Number, target.X, target.Y, apply, token, default));
    }

    private Task SetLevelAsync(bool isMaster)
    {
        var level = this._level;
        return this.RunAsync(isMaster ? Resources.SetMasterLevel : Resources.SetLevel, (apply, token) => this.LiveGame.SetLevelAsync(this.Character.Name, level, isMaster, apply, token, default));
    }

    private Task ChangeMoneyAsync()
    {
        var amount = this._money;
        return this.RunAsync(Resources.ChangeMoney, (apply, token) => this.LiveGame.ChangeMoneyAsync(this.Character.Name, amount, apply, token, default));
    }

    private Task GiveItemAsync()
    {
        var item = this._item!;
        return this.RunAsync(Resources.GiveItem, (apply, token) => this.LiveGame.GiveItemAsync(this.Character.Name, item, apply, token, default));
    }
}
