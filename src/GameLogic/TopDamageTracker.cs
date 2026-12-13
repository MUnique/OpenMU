// <copyright file="TopDamageTracker.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using System.Collections.Concurrent;
using MUnique.OpenMU.GameLogic.Attributes;

/// <summary>
/// Remembers the damage which players deal to the monsters which opted in by <see cref="Track"/>, and finds the player who
/// gets the credit by damage instead of by the killing hit. Feed it from <see cref="PlugIns.IAttackableGotHitPlugIn"/>,
/// which runs before the kill is handled.
/// </summary>
/// <remarks>
/// Each tracked monster keeps a list of attackers with their total damage and the time of their last hit.
/// Monsters which aren't tracked aren't affected.
/// </remarks>
public sealed class TopDamageTracker
{
    private readonly ConcurrentDictionary<IAttackable, List<Entry>> _targets = new();
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Initializes a new instance of the <see cref="TopDamageTracker"/> class.
    /// </summary>
    /// <param name="settings">The settings.</param>
    /// <param name="timeProvider">The time provider.</param>
    public TopDamageTracker(TopDamageSettings settings, TimeProvider? timeProvider = null)
    {
        this.Settings = settings;
        this._timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <summary>
    /// Gets or sets the settings.
    /// </summary>
    public TopDamageSettings Settings { get; set; }

    /// <summary>
    /// Gets a value indicating whether no target is tracked.
    /// </summary>
    public bool IsEmpty => this._targets.IsEmpty;

    private DateTime UtcNow => this._timeProvider.GetUtcNow().UtcDateTime;

    /// <summary>
    /// Starts to remember the damage dealt to the target.
    /// </summary>
    /// <param name="target">The target.</param>
    public void Track(IAttackable target) => this._targets.TryAdd(target, []);

    /// <summary>
    /// Forgets the target and its attackers.
    /// </summary>
    /// <param name="target">The target.</param>
    public void Untrack(IAttackable target) => this._targets.TryRemove(target, out _);

    /// <summary>
    /// Forgets all targets.
    /// </summary>
    public void Clear() => this._targets.Clear();

    /// <summary>
    /// Adds the damage of a hit to the attacker's entry, if the target is tracked. A new attacker takes a free entry; when all
    /// are taken, the entries which no longer count are freed first, and without one the attacker isn't remembered.
    /// The total of an entry is capped at the maximum health of the target.
    /// </summary>
    /// <param name="target">The target.</param>
    /// <param name="attacker">The attacker; only players are remembered.</param>
    /// <param name="damage">The damage.</param>
    public void AddHit(IAttackable target, IAttacker attacker, uint damage)
    {
        if (attacker is not Player player || !this._targets.TryGetValue(target, out var entries))
        {
            return;
        }

        var maximum = (long)target.Attributes[Stats.MaximumHealth];
        var now = this.UtcNow;
        lock (entries)
        {
            var entry = entries.Find(e => e.Player == player);
            if (entry is null)
            {
                if (entries.Count >= this.Settings.MaximumAttackers)
                {
                    entries.RemoveAll(e => !this.Counts(e, target, now));
                    if (entries.Count >= this.Settings.MaximumAttackers)
                    {
                        return;
                    }
                }

                entry = new Entry(player);
                entries.Add(entry);
            }

            entry.Damage = Math.Min(entry.Damage + damage, maximum);
            entry.LastHit = now;
        }
    }

    /// <summary>
    /// Gets the player who dealt the most damage to the target: of the entries which still count, the highest total wins, the
    /// first one on a tie. A party counts by the sum of its members' entries and is represented by its member with the highest
    /// own damage.
    /// </summary>
    /// <param name="target">The target.</param>
    /// <returns>The player; <c>null</c> when no attacker counts.</returns>
    public Player? GetTopDamagePlayer(IAttackable target)
    {
        if (!this._targets.TryGetValue(target, out var entries))
        {
            return null;
        }

        var now = this.UtcNow;
        lock (entries)
        {
            var counting = entries.Where(e => this.Counts(e, target, now)).ToList();
            Player? winner = null;
            long best = 0;
            foreach (var entry in counting)
            {
                var (damage, representative) = this.Settings.IsPartyPooled && entry.Player.Party is { } party
                    ? GetPartyDamage(counting, party)
                    : (entry.Damage, entry.Player);
                if (damage > best)
                {
                    best = damage;
                    winner = representative;
                }
            }

            return winner;
        }
    }

    private static (long Damage, Player? Representative) GetPartyDamage(List<Entry> counting, Party party)
    {
        long sum = 0;
        long best = 0;
        Player? representative = null;
        foreach (var member in counting.Where(e => party.PartyList.Contains(e.Player)))
        {
            sum += member.Damage;
            if (member.Damage > best)
            {
                best = member.Damage;
                representative = member.Player;
            }
        }

        return (sum, representative);
    }

    /// <summary>
    /// An entry counts while its player is online, on the map of the target, at most <see cref="TopDamageSettings.MaximumDistance"/>
    /// cells away and hit it at most <see cref="TopDamageSettings.LastHitMaximumAge"/> ago.
    /// </summary>
    private bool Counts(Entry entry, IAttackable target, DateTime now)
    {
        var player = entry.Player;
        return player.IsConnected
               && now - entry.LastHit <= this.Settings.LastHitMaximumAge
               && player.CurrentMap is { } map && map == target.CurrentMap
               && (int)player.Position.EuclideanDistanceTo(target.Position) <= this.Settings.MaximumDistance;
    }

    private sealed class Entry(Player player)
    {
        public Player Player { get; } = player;

        public long Damage { get; set; }

        public DateTime LastHit { get; set; }
    }
}
