// <copyright file="PlugInDataOrphanDeletionBlockedException.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

/// <summary>
/// Is thrown when orphaned plug-in data must not be deleted because an external plug-in assembly could not be loaded.
/// </summary>
/// <remarks>
/// The data of a plug-in whose assembly failed to load looks orphaned even though the plug-in is still installed.
/// Deleting it would remove live data, so deletion is blocked until the assemblies load again.
/// </remarks>
public sealed class PlugInDataOrphanDeletionBlockedException : InvalidOperationException
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PlugInDataOrphanDeletionBlockedException"/> class.
    /// </summary>
    /// <param name="failedAssemblies">The external assemblies which could not be loaded.</param>
    public PlugInDataOrphanDeletionBlockedException(IReadOnlyCollection<string> failedAssemblies)
        : base($"Orphaned plug-in data cannot be deleted because external plug-in assemblies could not be loaded: {string.Join(", ", failedAssemblies)}. Fix the assemblies and restart the server first.")
    {
        this.FailedAssemblies = failedAssemblies;
    }

    /// <summary>
    /// Gets the external assemblies which could not be loaded.
    /// </summary>
    public IReadOnlyCollection<string> FailedAssemblies { get; }
}
