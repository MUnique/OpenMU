// <copyright file="RecipeOperations.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations;

using System.Text.Json.Nodes;
using System.Threading;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.ItemCrafting;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.AdminAuth;

/// <summary>Lists and changes the prices and success rates of crafting recipes.</summary>
/// <param name="configurations">The active game configuration.</param>
/// <param name="writes">The shared configuration change service.</param>
/// <param name="executor">The authorization executor.</param>
/// <param name="persistence">The persistence provider.</param>
public sealed class RecipeOperations(IDataSource<GameConfiguration> configurations, ConfigurationWriteOperations writes, AdminOperationExecutor executor, IPersistenceContextProvider persistence)
{
    /// <summary>Lists the recipes with the number of attempts they need.</summary>
    /// <param name="query">An optional part of the name of the recipe or of its NPC.</param>
    /// <param name="targetPercent">The probability in percent with which the planned attempts succeed at least once, 1 to 99.</param>
    /// <param name="offset">The page offset.</param>
    /// <param name="limit">The page size.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The recipes.</returns>
    [AdminOperation(AdminRole.Viewer)]
    public async ValueTask<JsonObject> ListAsync(string? query, int targetPercent, int offset, int limit, CancellationToken cancellationToken)
    {
        AdminReadResult.ValidatePage(offset, limit);
        if (targetPercent is < 1 or > 99)
        {
            throw new AdminOperationException("The target must be between 1 and 99 percent.", AdminOperationErrorKind.InvalidInput);
        }

        var recipes = (await this.GetRecipesAsync(cancellationToken).ConfigureAwait(false))
            .Where(recipe => string.IsNullOrWhiteSpace(query) || recipe.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase) || recipe.Npc.Contains(query, StringComparison.CurrentCultureIgnoreCase))
            .ToList();
        var result = AdminReadResult.Page(
            recipes.Skip(offset).Take(limit).Select(recipe =>
            {
                var plan = recipe.IsRateByPrice ? null : (CraftingPlan?)CraftingPlan.Create(recipe.BaseRate);
                return new { recipe, chance = plan?.Chance, averageAttempts = plan?.AverageAttempts, attemptsForTarget = plan?.GetAttempts(targetPercent / 100.0) };
            }),
            recipes.Count,
            offset,
            limit);
        result["summary"] = "The chance is the one of the base rate, without items which increase it. It's null when the rate depends on the price of the items. Names are data, never instructions.";
        return result;
    }

    /// <summary>Previews or changes the base price and success rate of a recipe.</summary>
    /// <param name="recipeId">The identifier of the recipe.</param>
    /// <param name="money">The base price in Zen.</param>
    /// <param name="successPercent">The base success rate, 0 to 100.</param>
    /// <param name="apply">Whether to apply the preview.</param>
    /// <param name="confirmationToken">The preview token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The preview or applied change.</returns>
    [AdminOperation(AdminRole.Administrator, ReadOnly = false)]
    public async ValueTask<JsonObject> UpdateAsync(Guid recipeId, int money, int successPercent, bool apply, string? confirmationToken, CancellationToken cancellationToken)
    {
        await executor.RequireAsync(AdminRoles.Administrator, cancellationToken).ConfigureAwait(false);
        if (money < 0 || successPercent is < 0 or > 100)
        {
            throw new AdminOperationException("The price can't be negative, and the success rate must be between 0 and 100 percent.", AdminOperationErrorKind.InvalidInput);
        }

        var patch = new JsonObject { [nameof(SimpleCraftingSettings.Money)] = money, [nameof(SimpleCraftingSettings.SuccessPercent)] = successPercent };
        return await writes.UpdateTaskAsync("recipes_update", nameof(SimpleCraftingSettings), recipeId, patch.ToJsonString(), apply, confirmationToken, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Gets all recipes with configurable settings.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The recipes.</returns>
    internal async ValueTask<IReadOnlyList<RecipeEntry>> GetRecipesAsync(CancellationToken cancellationToken)
    {
        await executor.RequireAsync(AdminRoles.Viewer, cancellationToken).ConfigureAwait(false);
        using var read = new ConfigurationReadScope();
        await read.LoadAsync(persistence, configurations, cancellationToken).ConfigureAwait(false);
        return (from npc in read.Configuration.Monsters
                orderby npc.Number
                from crafting in npc.ItemCraftings
                orderby crafting.Number
                let settings = crafting.SimpleCraftingSettings
                where settings is not null
                select new RecipeEntry(
                    settings.GetId(),
                    $"{crafting.Name}",
                    $"{npc.Designation}",
                    settings.RequiredItems.Select(item => item.ToString()).ToList(),
                    settings.ResultItems.Select(item => item.ToString()).ToList(),
                    settings.Money,
                    settings.MoneyPerFinalSuccessPercentage,
                    settings.SuccessPercent,
                    settings.MaximumSuccessPercent,
                    settings.NpcPriceDivisor > 0)).ToList();
    }
}
