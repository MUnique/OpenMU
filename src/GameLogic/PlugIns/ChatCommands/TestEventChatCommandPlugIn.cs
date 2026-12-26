// <copyright file="TestEventChatCommandPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns.ChatCommands;

using System.Globalization;
using System.Runtime.InteropServices;
using MUnique.OpenMU.GameLogic.PlayerActions.MiniGames;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// A chat command plugin which handles the testevent command.
/// It moves the game master into a private test run of a mini game event, without a
/// ticket, and lets the event start after the given delay. Without an event level, the
/// level which matches the character is taken. See <see cref="StartMiniGameTestRunAction"/>.
/// </summary>
/// <example>
/// <c>/testevent ds</c> - Devil Square of the own level, starting in 2 minutes.
/// <c>/testevent bc 90s</c> - Blood Castle of the own level, starting in 90 seconds.
/// <c>/testevent ds 5 3</c> - Devil Square 3, starting in 5 minutes.
/// </example>
[Guid("0B6F0B8C-3C55-4C2E-9D8B-6C9E2A6B1F47")]
[PlugIn]
[Display(Name = nameof(PlugInResources.TestEventChatCommandPlugIn_Name), Description = nameof(PlugInResources.TestEventChatCommandPlugIn_Description), ResourceType = typeof(PlugInResources))]
[ChatCommandHelp(Command, typeof(Arguments), MinimumStatus)]
public class TestEventChatCommandPlugIn : ChatCommandPlugInBase<TestEventChatCommandPlugIn.Arguments>
{
    private const string Command = "/testevent";
    private const CharacterStatus MinimumStatus = CharacterStatus.GameMaster;

    private static readonly TimeSpan DefaultDelay = TimeSpan.FromMinutes(2);

    private static readonly Dictionary<string, MiniGameType> EventNames = new(StringComparer.OrdinalIgnoreCase)
    {
        { "ds", MiniGameType.DevilSquare },
        { "devilsquare", MiniGameType.DevilSquare },
        { "bc", MiniGameType.BloodCastle },
        { "bloodcastle", MiniGameType.BloodCastle },
        { "cc", MiniGameType.ChaosCastle },
        { "chaoscastle", MiniGameType.ChaosCastle },
        { "it", MiniGameType.IllusionTemple },
        { "illusiontemple", MiniGameType.IllusionTemple },
        { "dg", MiniGameType.Doppelganger },
        { "doppelganger", MiniGameType.Doppelganger },
        { "ig", MiniGameType.ImperialGuardian },
        { "imperialguardian", MiniGameType.ImperialGuardian },
    };

    private readonly StartMiniGameTestRunAction _action = new();

    /// <inheritdoc />
    public override string Key => Command;

    /// <inheritdoc />
    public override CharacterStatus MinCharacterStatusRequirement => MinimumStatus;

    /// <summary>
    /// Parses the delay until the event starts: a number of minutes (<c>2</c>, <c>2m</c>)
    /// or seconds (<c>90s</c>). An empty value is the default delay of two minutes.
    /// </summary>
    /// <param name="value">The value of the argument.</param>
    /// <param name="delay">The parsed delay.</param>
    /// <returns><c>true</c> if the value is a valid delay; otherwise, <c>false</c>.</returns>
    internal static bool TryParseDelay(string? value, out TimeSpan delay)
    {
        delay = DefaultDelay;
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        var text = value.Trim();
        var suffix = char.ToLowerInvariant(text[^1]);
        var unit = suffix == 's' ? TimeSpan.FromSeconds(1) : TimeSpan.FromMinutes(1);
        if (suffix is 's' or 'm')
        {
            text = text[..^1];
        }

        if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var amount))
        {
            return false;
        }

        delay = unit * amount;
        return delay <= StartMiniGameTestRunAction.MaximumTimeUntilStart;
    }

    /// <inheritdoc />
    protected override async ValueTask DoHandleCommandAsync(Player player, Arguments arguments)
    {
        if (arguments.EventName is not { } eventName || !EventNames.TryGetValue(eventName, out var miniGameType))
        {
            await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.TestRunUnknownEventFormat), arguments.EventName, "ds, bc, cc, it, dg, ig").ConfigureAwait(false);
            return;
        }

        if (!TryParseDelay(arguments.Delay, out var delay))
        {
            await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.TestRunInvalidDelayFormat), arguments.Delay, (int)StartMiniGameTestRunAction.MaximumTimeUntilStart.TotalMinutes).ConfigureAwait(false);
            return;
        }

        await this._action.TryStartAsync(player, miniGameType, arguments.Level > 0 ? arguments.Level : null, delay).ConfigureAwait(false);
    }

    /// <summary>
    /// Arguments for the test event chat command.
    /// </summary>
    public class Arguments : ArgumentsBase
    {
        /// <summary>
        /// Gets or sets the event: ds, bc, cc, it, dg or ig (or its full name, e.g. devilsquare).
        /// </summary>
        [Argument("event")]
        [ValidValues("ds", "bc", "cc", "it", "dg", "ig")]
        public string? EventName { get; set; }

        /// <summary>
        /// Gets or sets the delay until the event starts: minutes (2, 2m) or seconds (90s). Default: 2 minutes.
        /// </summary>
        [Argument("delay", false)]
        public string? Delay { get; set; }

        /// <summary>
        /// Gets or sets the event level, e.g. 3 for Devil Square 3. 0 or none takes the level which matches the character.
        /// </summary>
        [Argument("level", false)]
        public byte Level { get; set; }
    }
}
