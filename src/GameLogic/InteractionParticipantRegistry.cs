// <copyright file="InteractionParticipantRegistry.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

/// <summary>
/// Holds the interactions of one player which have to be interrupted when the player dies or is
/// forcibly placed. The registry isolates a failing participant, so one broken interaction can't
/// stop the remaining ones from being cleaned up.
/// </summary>
internal sealed class InteractionParticipantRegistry
{
    private readonly List<IInteractionParticipant> _participants = [];
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="InteractionParticipantRegistry"/> class.
    /// </summary>
    /// <param name="logger">The logger of the owning player.</param>
    public InteractionParticipantRegistry(ILogger logger)
    {
        this._logger = logger;
    }

    /// <summary>
    /// Registers a participant. Registering the same participant twice is a no-op.
    /// </summary>
    /// <param name="participant">The participant.</param>
    public void Register(IInteractionParticipant participant)
    {
        lock (this._participants)
        {
            if (!this._participants.Contains(participant))
            {
                this._participants.Add(participant);
            }
        }
    }

    /// <summary>
    /// Unregisters a participant.
    /// </summary>
    /// <param name="participant">The participant.</param>
    public void Unregister(IInteractionParticipant participant)
    {
        lock (this._participants)
        {
            this._participants.Remove(participant);
        }
    }

    /// <summary>
    /// Notifies all registered participants, in registration order. A participant which throws is
    /// logged and skipped, so the remaining interactions are still interrupted.
    /// </summary>
    /// <param name="reason">The reason for the interruption.</param>
    /// <returns>A <see cref="ValueTask"/> representing the asynchronous operation.</returns>
    public async ValueTask NotifyInterruptedAsync(InteractionInterruption reason)
    {
        IInteractionParticipant[] snapshot;
        lock (this._participants)
        {
            if (this._participants.Count == 0)
            {
                return;
            }

            snapshot = this._participants.ToArray();
        }

        foreach (var participant in snapshot)
        {
            try
            {
                await participant.OnInteractionInterruptedAsync(reason).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                this._logger.LogError(
                    ex,
                    "Interaction participant {Participant} failed to handle {Reason}; continuing with the remaining participants.",
                    participant,
                    reason);
            }
        }
    }

    /// <summary>
    /// Removes all participants, e.g. when the owning player is disposed.
    /// </summary>
    public void Clear()
    {
        lock (this._participants)
        {
            this._participants.Clear();
        }
    }
}
