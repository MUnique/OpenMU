// <copyright file="CharacterSkillsPanel.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Components.Characters;

using Microsoft.AspNetCore.Components;
using MUnique.OpenMU.Web.AdminPanel.Operations.Characters;
using MUnique.OpenMU.Web.AdminPanel.Properties;

/// <summary>
/// Changes the skills and master skills of a character.
/// </summary>
public partial class CharacterSkillsPanel : CharacterPanel
{
    private readonly Dictionary<Guid, int> _levels = [];
    private CharacterDetails? _shownCharacter;
    private string _filter = string.Empty;
    private bool _onlyLearned;

    [Inject]
    private CharacterTaskOperations Tasks { get; set; } = null!;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (this._shownCharacter != this.Character)
        {
            this._shownCharacter = this.Character;
            this._levels.Clear();
        }
    }

    private IEnumerable<CharacterSkill> GetSkills(bool isMaster)
        => this.Character.Skills.Where(skill => skill.Tree is not null == isMaster
                                                && (skill.IsLearned || !this._onlyLearned)
                                                && skill.Name.Contains(this._filter.Trim(), StringComparison.CurrentCultureIgnoreCase));

    private int GetLevel(CharacterSkill skill) => this._levels.GetValueOrDefault(skill.SkillId, skill.Level);

    private void OnLevelChanged(CharacterSkill skill, ChangeEventArgs args)
    {
        if (int.TryParse(args.Value as string, out var level))
        {
            this._levels[skill.SkillId] = level;
        }
    }

    private Task SetAsync(CharacterSkill skill, bool isLearned, int level)
        => this.RunAsync(skill.Name, (apply, token) => this.Tasks.SetSkillAsync(this.Character.Name, skill.SkillId, isLearned, level, apply, token, default));

    private Task ResetAsync()
        => this.RunAsync(Resources.ResetMasterSkills, (apply, token) => this.Tasks.ResetMasterSkillsAsync(this.Character.Name, apply, token, default));
}
