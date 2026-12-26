// <copyright file="PlugInOrderTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.PlugIns.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.Tests;

/// <summary>
/// Tests for <see cref="PlugInOrderAttribute"/>, which defines the order in which the plugins of a
/// point are executed.
/// </summary>
[TestFixture]
public class PlugInOrderTest
{
    /// <summary>
    /// Tests that the plugins are executed in ascending order, regardless of their registration order.
    /// </summary>
    [Test]
    public async ValueTask PlugInsAreExecutedInAscendingOrderAsync()
    {
        var proxy = CreateProxy();
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var args = new MyEventArgs();

        proxy.AddPlugIn(new LatePlugIn(), true);
        proxy.AddPlugIn(new DefaultPlugIn(), true);
        proxy.AddPlugIn(new EarlyPlugIn(), true);

        ((IExamplePlugIn)proxy).DoStuff(player, "test", args);

        Assert.That(args.Text, Is.EqualTo($"{nameof(EarlyPlugIn)};{nameof(DefaultPlugIn)};{nameof(LatePlugIn)};"));
    }

    /// <summary>
    /// Tests that the plugins with the same order keep the order in which they were registered.
    /// </summary>
    [Test]
    public async ValueTask PlugInsWithTheSameOrderKeepTheirRegistrationOrderAsync()
    {
        var proxy = CreateProxy();
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var args = new MyEventArgs();

        proxy.AddPlugIn(new FirstPlugIn(), true);
        proxy.AddPlugIn(new SecondPlugIn(), true);

        ((IExamplePlugIn)proxy).DoStuff(player, "test", args);

        Assert.That(args.Text, Is.EqualTo($"{nameof(FirstPlugIn)};{nameof(SecondPlugIn)};"));
    }

    private static IPlugInContainer<IExamplePlugIn> CreateProxy()
    {
        Assert.That(PlugInProxyRegistry.TryCreate<IExamplePlugIn>(new PlugInManager(null, NullLoggerFactory.Instance, null, null), out var proxy), Is.True);
        return proxy!;
    }

    /// <summary>
    /// A plugin which records its execution in <see cref="MyEventArgs.Text"/>.
    /// </summary>
    private abstract class RecordingPlugIn : IExamplePlugIn
    {
        /// <inheritdoc />
        public void DoStuff(Player player, string text, MyEventArgs args) => args.Text += $"{this.GetType().Name};";
    }

    /// <summary>
    /// A plugin which asks to run before the unmarked ones.
    /// </summary>
    [PlugInOrder(-100)]
    private sealed class EarlyPlugIn : RecordingPlugIn
    {
    }

    /// <summary>
    /// A plugin without an order.
    /// </summary>
    private sealed class DefaultPlugIn : RecordingPlugIn
    {
    }

    /// <summary>
    /// A plugin which asks to run after the unmarked ones.
    /// </summary>
    [PlugInOrder(100)]
    private sealed class LatePlugIn : RecordingPlugIn
    {
    }

    /// <summary>
    /// A plugin without an order, registered before <see cref="SecondPlugIn"/>.
    /// </summary>
    private sealed class FirstPlugIn : RecordingPlugIn
    {
    }

    /// <summary>
    /// A plugin without an order, registered after <see cref="FirstPlugIn"/>.
    /// </summary>
    private sealed class SecondPlugIn : RecordingPlugIn
    {
    }
}
