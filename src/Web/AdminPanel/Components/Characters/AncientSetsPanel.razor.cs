// <copyright file="AncientSetsPanel.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Components.Characters;

using Microsoft.AspNetCore.Components;
using MUnique.OpenMU.Web.AdminPanel.Operations.Characters;

/// <summary>
/// Shows which pieces of the ancient sets a character owns.
/// </summary>
public partial class AncientSetsPanel : CharacterPanel
{
    private CharacterDetails? _shownCharacter;
    private IReadOnlyList<AncientSetOverview>? _sets;
    private string _filter = string.Empty;
    private bool _onlyOwned = true;

    [Inject]
    private CharacterReadOperations Characters { get; set; } = null!;

    /// <inheritdoc />
    protected override async Task OnParametersSetAsync()
    {
        if (this._shownCharacter != this.Character)
        {
            this._shownCharacter = this.Character;
            this._sets = await this.Characters.GetAncientSetsAsync(this.Character.Name, default).ConfigureAwait(true);
        }
    }
}
