// <copyright file="CraftingPlan.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Items;

/// <summary>
/// Answers how many attempts a crafting recipe needs.
/// </summary>
/// <param name="Chance">The chance that one attempt succeeds.</param>
public readonly record struct CraftingPlan(double Chance)
{
    /// <summary>
    /// Gets the average number of attempts until the first success; <c>null</c>, if it never succeeds.
    /// </summary>
    public double? AverageAttempts => this.Chance > 0 ? 1.0 / this.Chance : null;

    /// <summary>
    /// Creates the plan for a success rate, by the rules with which the crafting is rolled.
    /// </summary>
    /// <param name="successPercent">The success rate in percent.</param>
    /// <returns>The plan.</returns>
    public static CraftingPlan Create(int successPercent) => new(Rand.GetChance(successPercent));

    /// <summary>
    /// Gets the number of attempts which are needed to succeed at least once with the given probability.
    /// </summary>
    /// <param name="probability">The probability, above 0 and below 1.</param>
    /// <returns>The number of attempts; <c>null</c>, if it never succeeds.</returns>
    public int? GetAttempts(double probability)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(probability, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(probability, 1);
        return this.Chance switch
        {
            <= 0 => null,
            >= 1 => 1,
            _ => Math.Max(1, (int)Math.Ceiling((Math.Log(1 - probability) / Math.Log(1 - this.Chance)) - 1e-9)),
        };
    }
}
