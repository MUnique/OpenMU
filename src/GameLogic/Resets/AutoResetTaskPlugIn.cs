// <copyright file="AutoResetTaskPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Resets;

using System.Runtime.InteropServices;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Checks explicitly enrolled players in the current game context.
/// </summary>
[PlugIn]
[Guid("1b893ba8-1596-457b-83d4-5bdc38fb0486")]
[Display(Name = nameof(PlugInResources.AutoResetTaskPlugIn_Name), Description = nameof(PlugInResources.AutoResetTaskPlugIn_Description), ResourceType = typeof(PlugInResources))]
public sealed class AutoResetTaskPlugIn : IPeriodicTaskPlugIn
{
    /// <inheritdoc />
    public async ValueTask ExecuteTaskAsync(GameContext gameContext)
    {
        if (gameContext.FeaturePlugIns.GetPlugIn<AutoResetFeaturePlugIn>() is not { } feature)
        {
            return;
        }

        foreach (var player in await gameContext.GetPlayersAsync().ConfigureAwait(false))
        {
            try
            {
                await feature.CheckAsync(player).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                player.Logger.LogError(exception, "Automatic reset failed for {Player}", player);
            }
        }
    }

    /// <inheritdoc />
    public void ForceStart()
    {
        // Do not bypass the payment retry interval.
    }
}
