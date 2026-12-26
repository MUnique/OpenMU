// <copyright file="CharacterPanel.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Components.Characters;

using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Components;
using MUnique.OpenMU.Web.AdminPanel.Operations.Characters;
using MUnique.OpenMU.Web.AdminPanel.Services;

/// <summary>
/// The base of the panels which run tasks on a character.
/// </summary>
public abstract class CharacterPanel : ComponentBase
{
    /// <summary>
    /// Gets or sets the character.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public CharacterDetails Character { get; set; } = null!;

    /// <summary>
    /// Gets or sets the callback which is invoked with the name of the character after it was changed.
    /// </summary>
    [Parameter]
    public EventCallback<string> Changed { get; set; }

    /// <summary>
    /// Gets or sets the runner which reviews the changes.
    /// </summary>
    [Inject]
    protected ReviewedChangeRunner Runner { get; set; } = null!;

    /// <summary>
    /// Gets a value indicating whether a change is running.
    /// </summary>
    protected bool IsProcessing { get; private set; }

    /// <summary>
    /// Previews, reviews and applies an operation.
    /// </summary>
    /// <param name="title">The title of the review.</param>
    /// <param name="operation">The operation, see <see cref="ReviewedChangeRunner.RunAsync"/>.</param>
    /// <param name="newName">The new name of the character, if the operation changes it.</param>
    /// <returns><c>true</c>, if the operation was applied.</returns>
    protected async Task<bool> RunAsync(string title, Func<bool, string?, ValueTask<JsonObject>> operation, string? newName = null)
    {
        this.IsProcessing = true;
        try
        {
            if (await this.Runner.RunAsync(title, operation).ConfigureAwait(true) is null)
            {
                return false;
            }

            await this.Changed.InvokeAsync(newName ?? this.Character.Name).ConfigureAwait(true);
            return true;
        }
        finally
        {
            this.IsProcessing = false;
        }
    }
}
