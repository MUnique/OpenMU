// <copyright file="JsInteropExtensions.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Shared;

using System.Threading;
using Microsoft.JSInterop;

/// <summary>
/// Extensions for JavaScript calls which don't fail when the browser is gone.
/// </summary>
/// <remarks>
/// The browser can disappear at any time, e.g. when the user closes the tab or loses the connection.
/// An unhandled exception of such a call would end the circuit. Errors of the script itself
/// (<see cref="JSException"/>) are still thrown, because they're faults which should be noticed.
/// </remarks>
public static class JsInteropExtensions
{
    /// <summary>
    /// Imports a JavaScript module.
    /// </summary>
    /// <param name="jsRuntime">The JS runtime.</param>
    /// <param name="modulePath">The path of the module.</param>
    /// <returns>The module; <see langword="null"/>, if the browser is gone.</returns>
    public static ValueTask<IJSObjectReference?> ImportModuleAsync(this IJSRuntime jsRuntime, string modulePath)
    {
        return jsRuntime.InvokeIfConnectedAsync<IJSObjectReference>("import", modulePath);
    }

    /// <summary>
    /// Asks the user a question with the confirmation dialog of the browser.
    /// </summary>
    /// <param name="jsRuntime">The JS runtime.</param>
    /// <param name="question">The question.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><see langword="true"/>, if the user confirmed; <see langword="false"/>, if not, or if there was no answer.</returns>
    public static async ValueTask<bool> ConfirmAsync(this IJSRuntime jsRuntime, string question, CancellationToken cancellationToken = default)
    {
        try
        {
            // Without a token of the caller, the default timeout of the runtime applies.
            return cancellationToken.CanBeCanceled
                ? await jsRuntime.InvokeAsync<bool>("window.confirm", cancellationToken, [question]).ConfigureAwait(false)
                : await jsRuntime.InvokeAsync<bool>("window.confirm", [question]).ConfigureAwait(false);
        }
        catch (Exception ex) when (IsBrowserUnavailable(ex))
        {
            return false;
        }
    }

    /// <summary>
    /// Calls a function which returns a value.
    /// </summary>
    /// <typeparam name="TValue">The type of the value. Use a nullable type to recognize a missing answer.</typeparam>
    /// <param name="jsRuntime">The JS runtime.</param>
    /// <param name="identifier">The identifier of the function.</param>
    /// <param name="args">The arguments.</param>
    /// <returns>The returned value; the default value, if the browser is gone.</returns>
    public static async ValueTask<TValue?> InvokeIfConnectedAsync<TValue>(this IJSRuntime jsRuntime, string identifier, params object?[] args)
    {
        try
        {
            return await jsRuntime.InvokeAsync<TValue?>(identifier, args).ConfigureAwait(false);
        }
        catch (Exception ex) when (IsBrowserUnavailable(ex))
        {
            return default;
        }
    }

    /// <inheritdoc cref="InvokeIfConnectedAsync{TValue}(IJSRuntime,string,object?[])"/>
    /// <param name="jsObject">The JS object, e.g. a module.</param>
    /// <param name="identifier">The identifier of the function.</param>
    /// <param name="args">The arguments.</param>
    public static async ValueTask<TValue?> InvokeIfConnectedAsync<TValue>(this IJSObjectReference jsObject, string identifier, params object?[] args)
    {
        try
        {
            return await jsObject.InvokeAsync<TValue?>(identifier, args).ConfigureAwait(false);
        }
        catch (Exception ex) when (IsBrowserUnavailable(ex))
        {
            return default;
        }
    }

    /// <summary>
    /// Calls a function which doesn't return a value.
    /// </summary>
    /// <param name="jsRuntime">The JS runtime.</param>
    /// <param name="identifier">The identifier of the function.</param>
    /// <param name="args">The arguments.</param>
    /// <returns><see langword="true"/>, if the function was called; <see langword="false"/>, if the browser is gone.</returns>
    public static async ValueTask<bool> InvokeVoidIfConnectedAsync(this IJSRuntime jsRuntime, string identifier, params object?[] args)
    {
        try
        {
            await jsRuntime.InvokeVoidAsync(identifier, args).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (IsBrowserUnavailable(ex))
        {
            return false;
        }
    }

    /// <inheritdoc cref="InvokeVoidIfConnectedAsync(IJSRuntime,string,object?[])"/>
    /// <param name="jsObject">The JS object, e.g. a module.</param>
    /// <param name="identifier">The identifier of the function.</param>
    /// <param name="args">The arguments.</param>
    public static async ValueTask<bool> InvokeVoidIfConnectedAsync(this IJSObjectReference jsObject, string identifier, params object?[] args)
    {
        try
        {
            await jsObject.InvokeVoidAsync(identifier, args).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (IsBrowserUnavailable(ex))
        {
            return false;
        }
    }

    /// <summary>
    /// Determines whether the browser is gone or didn't answer in time.
    /// </summary>
    private static bool IsBrowserUnavailable(Exception exception)
        => exception is JSDisconnectedException or OperationCanceledException or ObjectDisposedException;
}
