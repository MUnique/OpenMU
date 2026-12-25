// <copyright file="InboxSender.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Inbox;

using System.Globalization;
using System.Text;
using System.Threading;
using MUnique.OpenMU.GameLogic.PlugIns.ChatCommands;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;

/// <summary>
/// Puts items and money into the inboxes of characters, and announces them with a letter.
/// </summary>
public static class InboxSender
{
    /// <summary>
    /// The maximum size of the subject of a letter in bytes. It's given by the size of the field in the packet.
    /// </summary>
    internal const int MaximumLetterSubjectSize = 60;

    /// <summary>
    /// The attempts to add a parcel, when others add something to the same inbox at the same time.
    /// </summary>
    private const int MaximumAttempts = 5;

    /// <summary>
    /// Determines whether players can claim what's in their inbox, which isn't the case when the chat command is deactivated.
    /// </summary>
    /// <param name="configuration">The game configuration.</param>
    /// <returns><c>true</c>, if the players can claim it; otherwise, <c>false</c>.</returns>
    public static bool CanBeClaimed(GameConfiguration configuration)
    {
        return configuration.PlugInConfigurations.All(plugIn => plugIn.TypeId != typeof(ClaimChatCommandPlugIn).GUID || plugIn.IsActive);
    }

    /// <summary>
    /// Adds the parcel to the inbox of the character. It's saved together with the letter in one transaction, or not at all.
    /// </summary>
    /// <param name="persistenceContextProvider">The persistence context provider.</param>
    /// <param name="configuration">The game configuration.</param>
    /// <param name="parcel">The parcel.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The result; <c>null</c>, if the character doesn't exist.</returns>
    /// <remarks>
    /// It doesn't touch the data of the character, so it's safe no matter if the character is in the game.
    /// The letter has to be forwarded by the caller, to show it to a character in the game.
    /// </remarks>
    /// <exception cref="PersistenceConflictException">The parcel was rejected by the database, so nothing was saved.</exception>
    public static async ValueTask<InboxDelivery?> SendAsync(IPersistenceContextProvider persistenceContextProvider, GameConfiguration configuration, InboxParcel parcel, CancellationToken cancellationToken = default)
    {
        for (var attempt = 1; ; attempt++)
        {
            using var context = persistenceContextProvider.CreateNewPlayerContext(configuration);
            if (await context.GetInboxEntryNumberAsync(parcel.Reference, cancellationToken).ConfigureAwait(false) is { } existingNumber)
            {
                return new InboxDelivery(existingNumber, null);
            }

            var number = await context.GetNextInboxNumberAsync(parcel.CharacterId, cancellationToken).ConfigureAwait(false);
            var letter = CreateLetter(context, configuration, parcel, number);
            if (!await context.CanSaveLetterAsync(letter, cancellationToken).ConfigureAwait(false))
            {
                return null;
            }

            CreateEntry(context, parcel, number, letter.Id);
            try
            {
                await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                return new InboxDelivery(number, letter);
            }
            catch (PersistenceConflictException) when (attempt < MaximumAttempts)
            {
                // Another sender used the number or the reference in the meantime.
            }
        }
    }

    private static void CreateEntry(IContext context, InboxParcel parcel, int number, Guid letterId)
    {
        var entry = context.CreateNew<InboxEntry>();
        entry.CharacterId = parcel.CharacterId;
        entry.Number = number;
        entry.SenderName = GetSenderName(parcel);
        entry.Subject = parcel.Subject;
        entry.Reference = parcel.Reference;
        entry.LetterId = letterId;
        entry.CreatedAt = DateTime.UtcNow;
        entry.Attachments = context.CreateNew<ItemStorage>();
        entry.Attachments.Money = parcel.Money;
        foreach (var item in parcel.Items)
        {
            entry.Attachments.Items.Add(item.MakePersistent(context));
        }
    }

    private static LetterHeader CreateLetter(IContext context, GameConfiguration configuration, InboxParcel parcel, int number)
    {
        var header = context.CreateNew<LetterHeader>();
        header.LetterDate = DateTime.UtcNow;
        header.SenderName = GetSenderName(parcel);
        header.ReceiverName = parcel.CharacterName;
        header.Subject = Shorten(Localize(parcel, nameof(PlayerMessage.InboxLetterSubject), number, parcel.Subject));

        var body = context.CreateNew<LetterBody>();
        body.Header = header;
        body.Message = CreateMessage(parcel, number);

        // The client shows the sender next to the text. Without an appearance, it would show one with random equipment.
        body.SenderAppearance = context.CreateNew<AppearanceData>();
        body.SenderAppearance.CharacterClass = configuration.CharacterClasses.FirstOrDefault(characterClass => characterClass.CanGetCreated);
        return header;
    }

    private static string CreateMessage(InboxParcel parcel, int number)
    {
        var lines = new List<string>
        {
            Localize(parcel, nameof(PlayerMessage.InboxLetterGift), GetSenderName(parcel), parcel.Subject),
            string.Empty,
        };
        lines.AddRange(parcel.Items.Select(item => $"- {item.GetInboxName(parcel.Culture)}"));
        if (parcel.Money > 0)
        {
            lines.Add($"- {InboxExtensions.GetMoneyText(parcel.Money, parcel.Culture)}");
        }

        lines.Add(string.Empty);
        lines.Add(Localize(parcel, nameof(PlayerMessage.InboxLetterClaim), $"{ClaimChatCommandPlugIn.Command} {number}"));
        return string.Join('\n', lines);
    }

    private static string GetSenderName(InboxParcel parcel) => parcel.SenderName ?? Localize(parcel, nameof(PlayerMessage.InboxAdminSender));

    private static string Localize(InboxParcel parcel, string key, params object[] arguments)
        => string.Format(parcel.Culture, PlayerMessage.ResourceManager.GetString(key, parcel.Culture) ?? string.Empty, arguments);

    /// <summary>
    /// Shortens a subject to the size of its field in the packet, without cutting a character into pieces.
    /// </summary>
    private static string Shorten(string subject)
    {
        var result = new StringBuilder();
        var size = 0;
        foreach (var rune in subject.EnumerateRunes())
        {
            size += rune.Utf8SequenceLength;
            if (size > MaximumLetterSubjectSize)
            {
                break;
            }

            result.Append(rune.ToString());
        }

        return result.ToString();
    }
}
