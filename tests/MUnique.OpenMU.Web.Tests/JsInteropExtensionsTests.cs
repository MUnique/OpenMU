// <copyright file="JsInteropExtensionsTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests;

using System.Threading;
using Microsoft.JSInterop;
using MUnique.OpenMU.Web.Shared;

/// <summary>
/// Tests for the <see cref="JsInteropExtensions"/>.
/// </summary>
[TestFixture]
public class JsInteropExtensionsTests
{
    private static readonly Exception[] UnavailableBrowserExceptions =
    [
        new JSDisconnectedException("disconnected"),
        new TaskCanceledException(),
        new ObjectDisposedException("circuit"),
    ];

    /// <summary>
    /// Tests that the calls return their default values when the browser is gone.
    /// </summary>
    /// <param name="exception">The exception which is thrown by the runtime.</param>
    [TestCaseSource(nameof(UnavailableBrowserExceptions))]
    public async Task ReturnsDefaultWhenBrowserIsUnavailableAsync(Exception exception)
    {
        var js = new StubJsObject(_ => throw exception);
        Assert.That(await ((IJSRuntime)js).ConfirmAsync("?").ConfigureAwait(false), Is.False);
        Assert.That(await js.ImportModuleAsync("module.js").ConfigureAwait(false), Is.Null);
        Assert.That(await ((IJSRuntime)js).InvokeVoidIfConnectedAsync("f").ConfigureAwait(false), Is.False);
        Assert.That(await ((IJSObjectReference)js).InvokeVoidIfConnectedAsync("f").ConfigureAwait(false), Is.False);
        Assert.That(await ((IJSRuntime)js).InvokeIfConnectedAsync<int?>("f").ConfigureAwait(false), Is.Null);
        Assert.That(await ((IJSObjectReference)js).InvokeIfConnectedAsync<int?>("f").ConfigureAwait(false), Is.Null);
    }

    /// <summary>
    /// Tests that errors of the script are not swallowed.
    /// </summary>
    [Test]
    public void ScriptErrorsAreThrown()
    {
        var js = new StubJsObject(_ => throw new JSException("faulty script"));
        Assert.ThrowsAsync<JSException>(async () => await ((IJSRuntime)js).ConfirmAsync("?").ConfigureAwait(false));
        Assert.ThrowsAsync<JSException>(async () => await ((IJSObjectReference)js).InvokeVoidIfConnectedAsync("f").ConfigureAwait(false));
        Assert.ThrowsAsync<JSException>(async () => await ((IJSObjectReference)js).InvokeIfConnectedAsync<int?>("f").ConfigureAwait(false));
    }

    /// <summary>
    /// Tests that the results and arguments are passed through.
    /// </summary>
    [Test]
    public async Task ResultsArePassedThroughAsync()
    {
        object?[]? receivedArgs = null;
        var js = new StubJsObject(args =>
        {
            receivedArgs = args;
            return 42;
        });

        Assert.That(await ((IJSObjectReference)js).InvokeIfConnectedAsync<int?>("f", 1, "a").ConfigureAwait(false), Is.EqualTo(42));
        Assert.That(receivedArgs, Is.EqualTo(new object[] { 1, "a" }));

        var confirming = new StubJsObject(_ => true);
        Assert.That(await ((IJSRuntime)confirming).ConfirmAsync("?").ConfigureAwait(false), Is.True);
        using var cts = new CancellationTokenSource();
        Assert.That(await ((IJSRuntime)confirming).ConfirmAsync("?", cts.Token).ConfigureAwait(false), Is.True);
        Assert.That(confirming.LastIdentifier, Is.EqualTo("window.confirm"));
        Assert.That(confirming.LastCancellationToken, Is.EqualTo(cts.Token));
        Assert.That(await ((IJSObjectReference)new StubJsObject(_ => null)).InvokeVoidIfConnectedAsync("f").ConfigureAwait(false), Is.True);
    }

    private sealed class StubJsObject(Func<object?[]?, object?> call) : IJSRuntime, IJSObjectReference
    {
        public string? LastIdentifier { get; private set; }

        public CancellationToken LastCancellationToken { get; private set; }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => this.InvokeAsync<TValue>(identifier, CancellationToken.None, args);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            this.LastIdentifier = identifier;
            this.LastCancellationToken = cancellationToken;
            return ValueTask.FromResult((TValue)call(args)!);
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
