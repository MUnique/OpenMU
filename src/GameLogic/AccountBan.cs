// <copyright file="AccountBan.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using MUnique.OpenMU.DataModel.Entities;

/// <summary>
/// The rules about bans of accounts, which keep the state of an account and the details of its ban consistent.
/// </summary>
public static class AccountBan
{
    /// <summary>
    /// Determines whether a state means that the account can't log in.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <returns><c>true</c>, if it's a ban.</returns>
    public static bool IsBan(AccountState state) => state is AccountState.Banned or AccountState.TemporarilyBanned;

    /// <summary>
    /// Determines whether a temporary ban is over, although it's still stored.
    /// </summary>
    /// <param name="state">The stored state.</param>
    /// <param name="banUntil">The stored end of the ban.</param>
    /// <param name="utcNow">The current time.</param>
    /// <returns><c>true</c>, if the account has to be treated as a normal one.</returns>
    public static bool IsExpired(AccountState state, DateTime? banUntil, DateTime utcNow)
        => state == AccountState.TemporarilyBanned && banUntil <= utcNow;

    /// <summary>
    /// Gets the state of an account, considering that a temporary ban may be over.
    /// </summary>
    /// <param name="account">The account.</param>
    /// <param name="utcNow">The current time.</param>
    /// <returns>The effective state.</returns>
    public static AccountState GetEffectiveState(Account account, DateTime utcNow)
        => IsExpired(account.State, account.BanUntil, utcNow) ? AccountState.Normal : account.State;

    /// <summary>
    /// Sets the state of an account together with the details of the ban.
    /// </summary>
    /// <param name="account">The account.</param>
    /// <param name="state">The new state. The details are removed when it's no ban.</param>
    /// <param name="until">The end of a temporary ban; <c>null</c>, if somebody has to lift it.</param>
    /// <param name="reason">The reason.</param>
    /// <param name="issuer">The name of who issued the ban.</param>
    public static void Set(Account account, AccountState state, DateTime? until, string? reason, string? issuer)
    {
        var isBan = IsBan(state);
        account.State = state;
        account.BanUntil = state == AccountState.TemporarilyBanned ? until : null;
        account.BanReason = isBan ? reason : null;
        account.BannedBy = isBan ? issuer : null;
    }

    /// <summary>
    /// Sets the account back to normal, if its temporary ban is over.
    /// </summary>
    /// <param name="account">The account.</param>
    /// <param name="utcNow">The current time.</param>
    /// <returns><c>true</c>, if a ban was cleared.</returns>
    public static bool TryClearExpired(Account account, DateTime utcNow)
    {
        if (!IsExpired(account.State, account.BanUntil, utcNow))
        {
            return false;
        }

        Set(account, AccountState.Normal, null, null, null);
        return true;
    }
}
