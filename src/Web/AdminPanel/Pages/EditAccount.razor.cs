// <copyright file="EditAccount.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Pages;

using System.Threading;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Web.AdminPanel.Auth;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Properties;
using MUnique.OpenMU.Web.Shared.Components.Form;

/// <summary>
/// The edit page for account data.
/// </summary>
[Route("/edit-account/{accountId:guid}/{typeString}/{id:guid}")]
[Authorize(Policy = AdminPolicies.Operator)]
public partial class EditAccount : EditBase
{
    private readonly EditorSaveHandler _saveHandler;
    private Account? _account;
    private bool _isProcessing;

    /// <summary>
    /// Initializes a new instance of the <see cref="EditAccount"/> class.
    /// </summary>
    public EditAccount()
    {
        this._saveHandler = new EditorSaveHandler(() => this.InvokeAsync(this.SaveChangesAsync));
    }

    /// <summary>
    /// Gets or sets the identifier of the account which should be edited.
    /// </summary>
    [Parameter]
    public Guid AccountId { get; set; }

    /// <summary>
    /// Gets or sets the data source for account data.
    /// </summary>
    [Inject]
    public IDataSource<Account> AccountData { get; set; } = null!;

    /// <summary>
    /// Gets or sets the operations which protect the account against game sessions while it's edited.
    /// </summary>
    [Inject]
    public AccountEditOperations AccountEdit { get; set; } = null!;

    /// <summary>
    /// Gets or sets the operations for online players.
    /// </summary>
    [Inject]
    public PlayerWriteOperations Players { get; set; } = null!;

    /// <inheritdoc />
    protected override IDataSource EditDataSource => this.AccountData;

    /// <inheritdoc />
    protected override string SavePolicy => AdminPolicies.Operator;

    /// <summary>
    /// Gets the state of the account when its data was loaded.
    /// </summary>
    protected AccountEditState? State { get; private set; }

    /// <summary>
    /// Gets the closed <see cref="AutoForm{T}"/> type for the current <see cref="EditBase.Type"/>.
    /// </summary>
    protected Type? AutoFormType => this.Type is null ? null : typeof(AutoForm<>).MakeGenericType(this.Type);

    /// <summary>
    /// Gets the parameters for the <see cref="AutoForm{T}"/> component.
    /// </summary>
    protected Dictionary<string, object?> AutoFormParameters => new()
    {
        [nameof(AutoForm<object>.Model)] = this.Model,
        [nameof(AutoForm<object>.OnValidSubmit)] = EventCallback.Factory.Create(this, this.SaveChangesAsync),
        [nameof(AutoForm<object>.OnReload)] = EventCallback.Factory.Create(this, this.ReloadAsync),
        [nameof(AutoForm<object>.AdditionalActions)] = this.Model switch
        {
            Account account => this.GetAccountActions(account),
            Character character => this.GetCharacterActions(character),
            _ => null,
        },
    };

    private Account? BannedAccount
        => this._account is { } account && MUnique.OpenMU.GameLogic.AccountBan.IsBan(MUnique.OpenMU.GameLogic.AccountBan.GetEffectiveState(account, DateTime.UtcNow)) ? account : null;

    private string PresenceMessage => this.State switch
    {
        { Presence: AccountPresence.Online } state => string.Format(Resources.AccountIsOnline, state.LoginName, state.ServerId),
        { Presence: AccountPresence.OfflineLeveling } state => string.Format(Resources.AccountIsOfflineLeveling, state.LoginName, state.ServerId),
        { } state => string.Format(Resources.AccountIsUnavailable, state.LoginName),
        _ => string.Empty,
    };

    /// <inheritdoc />
    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync().ConfigureAwait(false);

        // The page is the only user of the data source, but the scope of the circuit would keep its data until the tab is closed.
        this.AccountData.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <inheritdoc />
    protected override async ValueTask LoadOwnerAsync(CancellationToken cancellationToken)
    {
        if (!this.RendererInfo.IsInteractive)
        {
            // The operations need the running circuit, which is absent during prerendering.
            throw new OperationCanceledException();
        }

        // The version must be older than the data, so that a change between both reads is noticed when saving.
        this.State = null;
        await this.AccountData.ForceDiscardChangesAsync().ConfigureAwait(true);
        this.State = await this.AccountEdit.GetStateAsync(this.AccountId, cancellationToken).ConfigureAwait(true);
        this._account = await this.AccountData.GetOwnerAsync(this.AccountId, cancellationToken).ConfigureAwait(true);
    }

    /// <inheritdoc />
    protected override async Task<bool> PersistAsync(IContext context)
    {
        if (this._account is not { } account || this.State is not { } state)
        {
            this.ToastService.ShowError(Resources.FailedByUninitializedContext);
            return false;
        }

        var (status, version) = await this.AccountEdit.SaveAsync(account, context, state.Version, $"{this.Type?.Name} {this.Id}", default).ConfigureAwait(true);
        if (status == AccountSaveStatus.ChangedMeanwhile)
        {
            this.ToastService.ShowError(Resources.AccountChangedMeanwhile);
            return false;
        }

        this.State = state with { Version = version };
        this.ToastService.ShowSuccess(status == AccountSaveStatus.Saved ? Resources.SavedChanges : Resources.NoChangesToSave);
        return true;
    }

    private async Task DisconnectAsync()
    {
        this._isProcessing = true;
        try
        {
            await this.Players.DisconnectAsync(this.State!.LoginName, default).ConfigureAwait(true);

            // The game server saves the account while the player leaves, which may take a moment.
            for (var attempt = 0; attempt < 10; attempt++)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(500)).ConfigureAwait(true);
                if ((await this.AccountEdit.GetStateAsync(this.AccountId, default).ConfigureAwait(true)).Presence == AccountPresence.Offline)
                {
                    break;
                }
            }

            await this.LoadAgainAsync().ConfigureAwait(true);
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

    private Task CheckAgainAsync() => this.LoadAgainAsync();

    private Task OnAccountDeletedAsync() => this.LeaveDiscardingChangesAsync("accounts");
}
