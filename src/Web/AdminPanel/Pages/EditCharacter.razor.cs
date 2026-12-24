// <copyright file="EditCharacter.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Pages;

using Microsoft.AspNetCore.Components;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Operations.Characters;
using MUnique.OpenMU.Web.AdminPanel.Properties;
using MUnique.OpenMU.Web.Shared.Components.Toast;

/// <summary>
/// The page with the common support tasks for a character.
/// </summary>
public partial class EditCharacter : ComponentBase
{
    private static readonly (Tab Tab, Func<string> Caption)[] Tabs =
    [
        (Tab.Live, () => Resources.LiveActions),
        (Tab.Place, () => Resources.Position),
        (Tab.Stats, () => Resources.NameAndStats),
        (Tab.Skills, () => Resources.Skills),
        (Tab.Quests, () => Resources.QuestsAndClass),
        (Tab.Items, () => Resources.Items),
        (Tab.AncientSets, () => Resources.AncientSets),
    ];

    private CharacterDetails? _character;
    private Tab _tab = Tab.Place;
    private string? _error;
    private bool _isProcessing;

    /// <summary>
    /// The groups of tasks.
    /// </summary>
    private enum Tab
    {
        /// <summary>
        /// Changes in the running game.
        /// </summary>
        Live,

        /// <summary>
        /// The map and position.
        /// </summary>
        Place,

        /// <summary>
        /// The name, level and stats.
        /// </summary>
        Stats,

        /// <summary>
        /// The skills and master skills.
        /// </summary>
        Skills,

        /// <summary>
        /// The quests and the class.
        /// </summary>
        Quests,

        /// <summary>
        /// The items.
        /// </summary>
        Items,

        /// <summary>
        /// The overview of the ancient sets.
        /// </summary>
        AncientSets,
    }

    /// <summary>
    /// Gets or sets the name of the character.
    /// </summary>
    [Parameter]
    public string CharacterName { get; set; } = string.Empty;

    [Inject]
    private CharacterReadOperations Characters { get; set; } = null!;

    [Inject]
    private PlayerWriteOperations Players { get; set; } = null!;

    [Inject]
    private NavigationManager NavigationManager { get; set; } = null!;

    [Inject]
    private IToastService ToastService { get; set; } = null!;

    private string PresenceMessage => this._character switch
    {
        { Presence: AccountPresence.Offline } character => string.Format(Resources.AccountIsOffline, character.LoginName),
        { Presence: AccountPresence.Online } character => string.Format(Resources.AccountIsOnline, character.LoginName, character.ServerId),
        { Presence: AccountPresence.OfflineLeveling } character => string.Format(Resources.AccountIsOfflineLeveling, character.LoginName, character.ServerId),
        { } character => string.Format(Resources.AccountIsUnavailable, character.LoginName),
        _ => string.Empty,
    };

    /// <inheritdoc />
    protected override async Task OnParametersSetAsync()
    {
        // The operations need the running circuit, which is absent during prerendering.
        if (this.RendererInfo.IsInteractive && this._character?.Name != this.CharacterName)
        {
            await this.LoadAsync().ConfigureAwait(true);
        }
    }

    private string GetEditorLink(Type type, Guid id) => $"edit-account/{this._character!.AccountId}/{type.FullName}/{id}";

    private async Task LoadAsync()
    {
        var wasOnline = this._character?.Presence == AccountPresence.Online;
        try
        {
            this._character = await this.Characters.GetDetailsAsync(this.CharacterName, default).ConfigureAwait(true);
            this._error = null;
        }
        catch (AdminResourceNotFoundException)
        {
            this._error = string.Format(Resources.CharacterNotFound, this.CharacterName);
            return;
        }
        catch (AdminOperationException ex)
        {
            this._error = ex.Message;
            return;
        }

        var isOnline = this._character.Presence == AccountPresence.Online;
        if (isOnline != wasOnline)
        {
            this._tab = isOnline ? Tab.Live : Tab.Place;
        }
    }

    private async Task OnChangedAsync(string name)
    {
        if (name != this.CharacterName)
        {
            // The parameter changes with the address, which loads the character again.
            this.NavigationManager.NavigateTo($"characters/{Uri.EscapeDataString(name)}", replace: true);
            return;
        }

        await this.LoadAsync().ConfigureAwait(true);
    }

    private async Task DisconnectAsync()
    {
        this._isProcessing = true;
        try
        {
            await this.Players.DisconnectAsync(this._character!.LoginName, default).ConfigureAwait(true);

            // The game server saves the account while the player leaves, which may take a moment.
            for (var attempt = 0; attempt < 10 && this._character?.Presence != AccountPresence.Offline; attempt++)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(500)).ConfigureAwait(true);
                await this.LoadAsync().ConfigureAwait(true);
            }
        }
        catch (AdminOperationException ex)
        {
            this.ToastService.ShowError(ex.Message);
        }
        finally
        {
            this._isProcessing = false;
        }
    }
}
