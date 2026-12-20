// <copyright file="PlugInDataDependencyException.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

/// <summary>
/// The exception which is thrown when plug-in data cannot be deleted because another installed plug-in depends on it.
/// </summary>
public sealed class PlugInDataDependencyException : InvalidOperationException
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PlugInDataDependencyException"/> class.
    /// </summary>
    /// <param name="plugInId">The plug-in whose data should be deleted.</param>
    /// <param name="dependents">The plug-in identifiers of the installed dependents.</param>
    public PlugInDataDependencyException(Guid plugInId, IReadOnlyCollection<Guid> dependents)
        : base($"The data of plug-in {plugInId} can't be deleted, because installed plug-ins depend on it: {string.Join(", ", dependents)}.")
    {
        this.PlugInId = plugInId;
        this.Dependents = dependents;
    }

    /// <summary>
    /// Gets the plug-in whose data should be deleted.
    /// </summary>
    public Guid PlugInId { get; }

    /// <summary>
    /// Gets the plug-in identifiers of the installed dependents.
    /// </summary>
    public IReadOnlyCollection<Guid> Dependents { get; }
}
