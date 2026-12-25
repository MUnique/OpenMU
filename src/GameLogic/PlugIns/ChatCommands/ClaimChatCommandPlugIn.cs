// <copyright file="ClaimChatCommandPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns.ChatCommands;

using System.Globalization;
using System.Runtime.InteropServices;
using MUnique.OpenMU.GameLogic.Inbox;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// A chat command which lists what waits in the inbox of the character, and moves it to the inventory.
/// </summary>
[Guid("CF328147-6CC1-4B2C-A166-111077B46F1C")]
[PlugIn]
[Display(Name = nameof(PlugInResources.ClaimChatCommandPlugIn_Name), Description = nameof(PlugInResources.ClaimChatCommandPlugIn_Description), ResourceType = typeof(PlugInResources))]
[ChatCommandHelp(Command, typeof(ClaimChatCommandPlugIn.Arguments), CharacterStatus.Normal)]
public class ClaimChatCommandPlugIn : ChatCommandPlugInBase<ClaimChatCommandPlugIn.Arguments>, ISupportCustomConfiguration<ClaimChatCommandPlugIn.ClaimCommandConfiguration>, ISupportDefaultCustomConfiguration
{
    /// <summary>
    /// The command.
    /// </summary>
    internal const string Command = "/claim";

    private const string AllEntries = "all";

    /// <inheritdoc />
    public override string Key => Command;

    /// <inheritdoc />
    public override CharacterStatus MinCharacterStatusRequirement => CharacterStatus.Normal;

    /// <inheritdoc />
    public ClaimCommandConfiguration? Configuration { get; set; }

    /// <inheritdoc />
    public object CreateDefaultConfig() => new ClaimCommandConfiguration();

    /// <inheritdoc />
    protected override async ValueTask DoHandleCommandAsync(Player player, Arguments arguments)
    {
        // The list and the letters show the number with this prefix, so it's accepted, too.
        var entry = arguments.Entry?.TrimStart('#');
        if (string.IsNullOrEmpty(entry))
        {
            var entriesListed = this.Configuration?.EntriesListed ?? new ClaimCommandConfiguration().EntriesListed;
            await player.ShowInboxAsync(entriesListed).ConfigureAwait(false);
        }
        else if (entry.Equals(AllEntries, StringComparison.OrdinalIgnoreCase))
        {
            await player.ClaimInboxAsync(null).ConfigureAwait(false);
        }
        else if (int.TryParse(entry, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
        {
            await player.ClaimInboxAsync(number).ConfigureAwait(false);
        }
        else
        {
            await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.InboxClaimUsage)).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// The configuration of the command.
    /// </summary>
    public class ClaimCommandConfiguration
    {
        /// <summary>
        /// Gets or sets the number of entries which are listed.
        /// </summary>
        [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.ClaimCommandConfiguration_EntriesListed_Name), Description = nameof(PlugInResources.ClaimCommandConfiguration_EntriesListed_Description))]
        public int EntriesListed { get; set; } = 10;
    }

    /// <summary>
    /// The arguments of the command.
    /// </summary>
    public class Arguments : ArgumentsBase
    {
        /// <summary>
        /// Gets or sets the number of the entry, or "all". Without it, the entries are listed.
        /// </summary>
        [Argument("entry", false)]
        public string? Entry { get; set; }
    }
}
