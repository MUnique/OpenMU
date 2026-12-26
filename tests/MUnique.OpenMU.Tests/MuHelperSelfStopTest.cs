// <copyright file="MuHelperSelfStopTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.Reflection;
using MUnique.OpenMU.GameLogic.MuHelper;

/// <summary>
/// Tests for the case where the <see cref="MuHelper"/> stops itself from within its own payment loop.
/// </summary>
[TestFixture]
public class MuHelperSelfStopTest
{
    /// <summary>
    /// A helper which stopped itself, because it couldn't collect the fee, must not wait for itself:
    /// stopping it again must return, and it must be startable again.
    /// </summary>
    [Test]
    public async Task StopAfterSelfStopDoesNotHangAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var helper = player.MuHelper;
        var configuration = (MuHelperConfiguration)typeof(MuHelper)
            .GetField("_configuration", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(helper)!;

        // Nothing to collect, so the first payment tick stops the helper from within its loop.
        configuration.CostPerStage = new List<int>();
        configuration.PayInterval = TimeSpan.FromMilliseconds(20);
        configuration.MinLevel = 0;

        Assert.That(await helper.TryStartAsync().ConfigureAwait(false), Is.True);
        await Task.Delay(500).ConfigureAwait(false);

        await helper.StopAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);

        configuration.PayInterval = TimeSpan.FromMinutes(5);
        Assert.That(await helper.TryStartAsync().ConfigureAwait(false), Is.True);
        await helper.StopAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
    }
}
