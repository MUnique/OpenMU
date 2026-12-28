// <copyright file="FileDownloadExtensions.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Shared;

using System.IO;
using System.Text;
using Microsoft.JSInterop;

/// <summary>
/// Extensions which let the browser save generated text as a file.
/// </summary>
public static class FileDownloadExtensions
{
    private const string ModulePath = "./_content/MUnique.OpenMU.Web.Shared/Components/ExportImport/ExportImport.razor.js";

    /// <summary>
    /// Downloads a text as UTF-8 file. It starts with a byte order mark, so that spreadsheets recognize the encoding.
    /// </summary>
    /// <param name="jsRuntime">The JS runtime.</param>
    /// <param name="fileName">The suggested name of the file.</param>
    /// <param name="content">The content.</param>
    public static async ValueTask DownloadTextAsync(this IJSRuntime jsRuntime, string fileName, string content)
    {
        try
        {
            var module = await jsRuntime.InvokeAsync<IJSObjectReference>("import", ModulePath).ConfigureAwait(true);
            await using (module.ConfigureAwait(true))
            {
                // It's streamed in chunks, so that a large export doesn't have to fit into one message of the circuit.
                var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(content)).ToArray();
                using var stream = new DotNetStreamReference(new MemoryStream(bytes));
                await module.InvokeVoidAsync("downloadStream", fileName, stream).ConfigureAwait(true);
            }
        }
        catch (JSDisconnectedException)
        {
            // The browser is gone, so nobody waits for the file anymore. Other errors are reported by the callers.
        }
    }
}
