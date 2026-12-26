// <copyright file="DropRuleLock.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using System.Runtime.CompilerServices;
using System.Threading;

/// <summary>
/// The lock of the drop rules of a game configuration. Several game servers of a process can use the same instance of
/// the configuration, so all of their drop generators have to wait while its drop rules are changed.
/// </summary>
internal static class DropRuleLock
{
    private static readonly ConditionalWeakTable<GameConfiguration, ReaderWriterLockSlim> Locks = new();

    /// <summary>
    /// Runs a function while the drop rules can't be changed.
    /// </summary>
    /// <typeparam name="T">The type of the result.</typeparam>
    /// <param name="configuration">The configuration.</param>
    /// <param name="function">The function.</param>
    /// <returns>The result of the function.</returns>
    public static T Read<T>(GameConfiguration configuration, Func<T> function)
    {
        var rwLock = GetLock(configuration);
        rwLock.EnterReadLock();
        try
        {
            return function();
        }
        finally
        {
            rwLock.ExitReadLock();
        }
    }

    /// <summary>
    /// Runs an action which changes the drop rules, while nobody reads them.
    /// </summary>
    /// <param name="configuration">The configuration.</param>
    /// <param name="action">The action.</param>
    public static void Write(GameConfiguration configuration, Action action)
    {
        var rwLock = GetLock(configuration);
        rwLock.EnterWriteLock();
        try
        {
            action();
        }
        finally
        {
            rwLock.ExitWriteLock();
        }
    }

    // A drop generator can call itself again while it generates a drop, so the lock has to support recursion.
    private static ReaderWriterLockSlim GetLock(GameConfiguration configuration)
        => Locks.GetValue(configuration, static _ => new ReaderWriterLockSlim(LockRecursionPolicy.SupportsRecursion));
}
