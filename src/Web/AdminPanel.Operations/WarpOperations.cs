// <copyright file="WarpOperations.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations;

using System.Text.Json.Nodes;
using System.Threading;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.AdminAuth;

/// <summary>Lists and changes the requirements of the warp list.</summary>
/// <param name="configurations">The active game configuration.</param>
/// <param name="writes">The shared configuration change service.</param>
/// <param name="executor">The authorization executor.</param>
/// <param name="persistence">The persistence provider.</param>
public sealed class WarpOperations(IDataSource<GameConfiguration> configurations, ConfigurationWriteOperations writes, AdminOperationExecutor executor, IPersistenceContextProvider persistence)
{
    /// <summary>Lists the warps.</summary>
    /// <param name="offset">The page offset.</param>
    /// <param name="limit">The page size.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The warps.</returns>
    [AdminOperation(AdminRole.Viewer)]
    public async ValueTask<JsonObject> ListAsync(int offset, int limit, CancellationToken cancellationToken)
    {
        AdminReadResult.ValidatePage(offset, limit);
        var warps = await this.GetWarpsAsync(cancellationToken).ConfigureAwait(false);
        return AdminReadResult.Page(warps.Skip(offset).Take(limit), warps.Count, offset, limit);
    }

    /// <summary>Previews or changes the price and the required level of a warp.</summary>
    /// <param name="warpId">The identifier of the warp.</param>
    /// <param name="costs">The price in Zen.</param>
    /// <param name="levelRequirement">The required character level.</param>
    /// <param name="apply">Whether to apply the preview.</param>
    /// <param name="confirmationToken">The preview token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The preview or applied change.</returns>
    [AdminOperation(AdminRole.Administrator, ReadOnly = false)]
    public async ValueTask<JsonObject> UpdateAsync(Guid warpId, int costs, int levelRequirement, bool apply, string? confirmationToken, CancellationToken cancellationToken)
    {
        await executor.RequireAsync(AdminRoles.Administrator, cancellationToken).ConfigureAwait(false);
        var maximumLevel = (await configurations.GetOwnerAsync(cancellationToken: cancellationToken).ConfigureAwait(false)).MaximumLevel;
        if (costs < 0 || levelRequirement < 0 || levelRequirement > maximumLevel)
        {
            throw new AdminOperationException($"The price can't be negative, and the level must be between 0 and {maximumLevel}.", AdminOperationErrorKind.InvalidInput);
        }

        var patch = new JsonObject { [nameof(WarpInfo.Costs)] = costs, [nameof(WarpInfo.LevelRequirement)] = levelRequirement };
        return await writes.UpdateTaskAsync("warps_update", nameof(WarpInfo), warpId, patch.ToJsonString(), apply, confirmationToken, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Gets all warps.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The warps in the order of the warp list.</returns>
    internal async ValueTask<IReadOnlyList<WarpEntry>> GetWarpsAsync(CancellationToken cancellationToken)
    {
        await executor.RequireAsync(AdminRoles.Viewer, cancellationToken).ConfigureAwait(false);
        using var read = new ConfigurationReadScope();
        await read.LoadAsync(persistence, configurations, cancellationToken).ConfigureAwait(false);
        return read.Configuration.WarpList
            .OrderBy(warp => warp.Index)
            .Select(warp => new WarpEntry(warp.GetId(), warp.Index, $"{warp.Name}", warp.Gate?.Map is { } map ? $"{map.Name}" : null, warp.Costs, warp.LevelRequirement, warp.IsWarpable, warp.Requirements.Count))
            .ToList();
    }
}
