// <copyright file="ReviewedChangeRunner.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Services;

using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.Web.AdminPanel.Components;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Properties;
using MUnique.OpenMU.Web.Shared.Components.Modal;
using MUnique.OpenMU.Web.Shared.Components.Toast;

/// <summary>
/// Runs operations which need a preview: it shows what changes, and applies exactly that when the user confirms it.
/// </summary>
/// <param name="modalService">The modal service.</param>
/// <param name="toastService">The toast service.</param>
/// <param name="logger">The logger.</param>
public sealed class ReviewedChangeRunner(IModalService modalService, IToastService toastService, ILogger<ReviewedChangeRunner> logger)
{
    /// <summary>
    /// Previews, reviews and applies one operation.
    /// </summary>
    /// <param name="title">The title of the review.</param>
    /// <param name="operation">The operation. It returns a preview when its first argument is <c>false</c>,
    /// and applies the preview with the given confirmation token when it's <c>true</c>.</param>
    /// <returns>The result of the operation; <c>null</c>, if it wasn't applied.</returns>
    public async Task<JsonObject?> RunAsync(string title, Func<bool, string?, ValueTask<JsonObject>> operation)
        => (await this.RunAllAsync(title, [operation]).ConfigureAwait(true))?.Single();

    /// <summary>
    /// Previews several operations, reviews them together and applies them one after another.
    /// </summary>
    /// <param name="title">The title of the review.</param>
    /// <param name="operations">The operations.</param>
    /// <param name="captions">The captions of the operations, which tell the user what each of them changes.</param>
    /// <returns>The results of the operations; <c>null</c>, if not all of them were applied.</returns>
    public async Task<IReadOnlyList<JsonObject>?> RunAllAsync(string title, IReadOnlyList<Func<bool, string?, ValueTask<JsonObject>>> operations, IReadOnlyList<string>? captions = null)
    {
        var results = new List<JsonObject>();
        try
        {
            var previews = new List<JsonObject>();
            foreach (var operation in operations)
            {
                previews.Add(await operation(false, null).ConfigureAwait(true));
            }

            var parameters = new ModalParameters();
            parameters.Add(nameof(ChangeReview.Previews), previews);
            parameters.Add(nameof(ChangeReview.Captions), captions ?? []);
            if ((await modalService.Show<ChangeReview>(title, parameters).Result.ConfigureAwait(true)).Data is not true)
            {
                return null;
            }

            for (var i = 0; i < operations.Count; i++)
            {
                results.Add(await operations[i](true, previews[i]["confirmationToken"]!.GetValue<string>()).ConfigureAwait(true));
            }

            toastService.ShowSuccess(Resources.SavedChanges);
            return results;
        }
        catch (AdminOperationException ex)
        {
            toastService.ShowError(results.Count == 0 ? ex.Message : string.Format(Resources.ChangesPartlyApplied, results.Count, operations.Count, ex.Message));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "An unexpected error occurred while applying a reviewed change.");
            toastService.ShowError(string.Format(Resources.UnexpectedErrorOccurred, ex.Message));
        }

        return null;
    }
}
