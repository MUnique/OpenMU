// <copyright file="Guild.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Pages;

using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Components;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Web.AdminPanel.Operations.Guilds;
using MUnique.OpenMU.Web.AdminPanel.Properties;
using MUnique.OpenMU.Web.AdminPanel.Services;
using MUnique.OpenMU.Web.Shared.Models;
using MUnique.OpenMU.Web.Shared.Services;

/// <summary>
/// Page which shows the details of a single guild, including its members.
/// </summary>
public partial class Guild : ComponentBase
{
    private static readonly GuildPosition[] AssignablePositions = [GuildPosition.NormalMember, GuildPosition.BattleMaster, GuildPosition.AssistantMaster];

    private GuildListItem? _guild;

    private IReadOnlyList<GuildMemberViewItem> _members = [];

    private bool _isLoading = true;

    private bool _isProcessing;

    private int _revision;

    private string _notice = string.Empty;

    private string _allianceGuildName = string.Empty;

    private string _rivalGuildName = string.Empty;

    private string _newMemberName = string.Empty;

    /// <summary>
    /// Gets or sets the persistent identifier of the guild.
    /// </summary>
    [Parameter]
    public Guid GuildId { get; set; }

    /// <summary>
    /// Gets or sets the guild service.
    /// </summary>
    [Inject]
    public IGuildService GuildService { get; set; } = null!;

    /// <summary>
    /// Gets or sets the loading overlay service.
    /// </summary>
    [Inject]
    public LoadingOverlayService LoadingService { get; set; } = null!;

    [Inject]
    private GuildWriteOperations Guilds { get; set; } = null!;

    [Inject]
    private ReviewedChangeRunner Runner { get; set; } = null!;

    [Inject]
    private NavigationManager NavigationManager { get; set; } = null!;

    private bool LeadsAlliance => this._guild is { } guild && guild.AllianceGuildId == guild.Id;

    /// <inheritdoc />
    protected override async Task OnParametersSetAsync()
    {
        await base.OnParametersSetAsync().ConfigureAwait(true);
        this._guild = null;
        this._members = [];
        await this.LoadAsync().ConfigureAwait(true);
    }

    private async Task LoadAsync()
    {
        using var loading = this.LoadingService.ShowLoadingIndicator();
        this._isLoading = this._guild is null;
        await this.InvokeAsync(this.StateHasChanged).ConfigureAwait(true);

        var guild = await this.GuildService.GetGuildAsync(this.GuildId).ConfigureAwait(true);
        this._members = guild is null ? [] : await this.GuildService.GetGuildMembersAsync(this.GuildId).ConfigureAwait(true);
        this._guild = guild;
        this._notice = guild?.Notice ?? string.Empty;
        this._isLoading = false;
        await this.InvokeAsync(this.StateHasChanged).ConfigureAwait(true);
    }

    private async Task<bool> RunAsync(string title, Func<string, bool, string?, ValueTask<JsonObject>> operation)
    {
        this._isProcessing = true;
        try
        {
            var name = this._guild!.Name;
            return await this.Runner.RunAsync(title, (apply, token) => operation(name, apply, token)).ConfigureAwait(true) is not null;
        }
        finally
        {
            this._isProcessing = false;
            this._revision++;
        }
    }

    private async Task ChangeAsync(string title, Func<string, bool, string?, ValueTask<JsonObject>> operation)
    {
        if (await this.RunAsync(title, operation).ConfigureAwait(true))
        {
            this._allianceGuildName = string.Empty;
            this._rivalGuildName = string.Empty;
            this._newMemberName = string.Empty;
            await this.LoadAsync().ConfigureAwait(true);
        }
    }

    private Task SaveNoticeAsync()
        => this.ChangeAsync(Resources.Notice, (guild, apply, token) => this.Guilds.ChangeNoticeAsync(guild, this._notice, apply, token, default));

    private Task AddMemberAsync()
        => this.ChangeAsync(Resources.AddMember, (guild, apply, token) => this.Guilds.AddMemberAsync(guild, this._newMemberName.Trim(), apply, token, default));

    private Task RemoveMemberAsync(GuildMemberViewItem member)
        => this.ChangeAsync(string.Format(Resources.RemoveMember, member.CharacterName), (guild, apply, token) => this.Guilds.RemoveMemberAsync(guild, member.CharacterName, apply, token, default));

    private Task TransferLeadershipAsync(GuildMemberViewItem member)
        => this.ChangeAsync(Resources.MakeGuildMaster, (guild, apply, token) => this.Guilds.TransferLeadershipAsync(guild, member.CharacterName, apply, token, default));

    private Task ChangePositionAsync(GuildMemberViewItem member, ChangeEventArgs args)
        => Enum.TryParse<GuildPosition>(args.Value as string, out var position)
            ? this.ChangeAsync(Resources.Position, (guild, apply, token) => this.Guilds.ChangePositionAsync(guild, member.CharacterName, position, apply, token, default))
            : Task.CompletedTask;

    private Task AddToAllianceAsync()
        => this.ChangeAsync(Resources.Alliance, (guild, apply, token) => this.Guilds.JoinAllianceAsync(guild, this._allianceGuildName.Trim(), apply, token, default));

    private Task LeaveAllianceAsync()
        => this.ChangeAsync(this.LeadsAlliance ? Resources.DissolveAlliance : Resources.LeaveAlliance, (guild, apply, token) => this.Guilds.LeaveAllianceAsync(guild, apply, token, default));

    private Task ChangeRivalryAsync(string rival, bool create)
        => this.ChangeAsync(create ? Resources.Rival : Resources.EndRivalry, (guild, apply, token) => this.Guilds.ChangeRivalryAsync(guild, rival, create, apply, token, default));

    private async Task DisbandAsync()
    {
        if (await this.RunAsync(Resources.DisbandGuild, (guild, apply, token) => this.Guilds.DisbandAsync(guild, apply, token, default)).ConfigureAwait(true))
        {
            this.NavigationManager.NavigateTo("guilds");
        }
    }
}
