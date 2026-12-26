// <copyright file="CharacterStatsPanel.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Components.Characters;

using System.Text.Json;
using Microsoft.AspNetCore.Components;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Operations.Characters;
using MUnique.OpenMU.Web.AdminPanel.Properties;

/// <summary>
/// Changes the name, the level and the stats of a character.
/// </summary>
public partial class CharacterStatsPanel : CharacterPanel
{
    private static readonly (string Name, Func<string> Caption)[] Fields =
    [
        ("level", () => Resources.Level),
        ("masterLevel", () => Resources.MasterLevel),
        ("resets", () => Resources.CharacterResets),
        ("money", () => Resources.Money),
        ("strength", () => Resources.Strength),
        ("agility", () => Resources.Agility),
        ("vitality", () => Resources.Vitality),
        ("energy", () => Resources.Energy),
        ("leadership", () => Resources.Leadership),
        ("levelUpPoints", () => Resources.LevelUpPoints),
        ("masterLevelUpPoints", () => Resources.MasterLevelUpPoints),
    ];

    private CharacterDetails? _shownCharacter;
    private Dictionary<string, long> _values = [];
    private string _name = string.Empty;

    [Inject]
    private CharacterTaskOperations Tasks { get; set; } = null!;

    [Inject]
    private CharacterWriteOperations Characters { get; set; } = null!;

    private bool HasChanges => this._values.Any(this.IsChanged);

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (this._shownCharacter != this.Character)
        {
            this._shownCharacter = this.Character;
            this._values = this.Character.Values.ToDictionary();
            this._name = this.Character.Name;
        }
    }

    private bool IsChanged(KeyValuePair<string, long> value) => this.Character.Values[value.Key] != value.Value;

    private void SetValue(string field, ChangeEventArgs args)
    {
        if (int.TryParse(args.Value as string, out var value))
        {
            this._values[field] = value;
        }
    }

    private Task RenameAsync()
    {
        var name = this._name;
        return this.RunAsync(Resources.RenameCharacter, (apply, token) => this.Tasks.RenameAsync(this.Character.Name, name, apply, token, default), name);
    }

    private Task SaveAsync()
    {
        var patch = JsonSerializer.Serialize(this._values.Where(this.IsChanged).ToDictionary());
        return this.RunAsync(Resources.LevelAndStats, (apply, token) => this.Characters.UpdateAsync(this.Character.Name, patch, apply, token, default));
    }

    private Task ResetAsync()
        => this.RunAsync(Resources.ResetStats, (apply, token) => this.Tasks.ResetStatsAsync(this.Character.Name, apply, token, default));
}
