// <copyright file="EditorSaveHandler.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Shared.Components.Form;

/// <summary>
/// A cascading value of an edit page whose data must not be saved directly through its persistence context,
/// e.g. because the page has to make sure first that no game server holds the data.
/// </summary>
/// <param name="saveAsync">The function which saves the pending changes of the page.</param>
public sealed class EditorSaveHandler(Func<Task> saveAsync)
{
    /// <summary>
    /// Saves the pending changes of the page.
    /// </summary>
    public Task SaveAsync() => saveAsync();
}
