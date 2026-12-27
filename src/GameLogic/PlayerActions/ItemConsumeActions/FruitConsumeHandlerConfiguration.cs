// <copyright file="FruitConsumeHandlerConfiguration.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.ItemConsumeActions;

using MUnique.OpenMU.DataModel.Composition;

/// <summary>
/// The configuration of the <see cref="FruitConsumeHandlerPlugIn"/>.
/// </summary>
public class FruitConsumeHandlerConfiguration
{
    /// <summary>
    /// Gets or sets the minimum character level to use a fruit.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.FruitConsumeHandlerConfiguration_MinimumLevel_Name))]
    [Range(1, int.MaxValue)]
    public int MinimumLevel { get; set; } = 10;

    /// <summary>
    /// Gets or sets the number of points which a fruit can add, with their chances.
    /// </summary>
    [MemberOfAggregate]
    [ScaffoldColumn(true)]
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.FruitConsumeHandlerConfiguration_AddedPoints_Name))]
    public ICollection<PointsChance> AddedPoints { get; set; } = new List<PointsChance>
    {
        new() { Points = 1, Weight = 70 },
        new() { Points = 2, Weight = 25 },
        new() { Points = 3, Weight = 6 },
    };

    /// <summary>
    /// Gets or sets the number of points which a fruit can remove, with their chances.
    /// </summary>
    [MemberOfAggregate]
    [ScaffoldColumn(true)]
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.FruitConsumeHandlerConfiguration_RemovedPoints_Name))]
    public ICollection<PointsChance> RemovedPoints { get; set; } = new List<PointsChance>
    {
        new() { Points = 1, Weight = 50 },
        new() { Points = 3, Weight = 25 },
        new() { Points = 5, Weight = 16 },
        new() { Points = 7, Weight = 7 },
        new() { Points = 9, Weight = 3 },
    };

    /// <summary>
    /// Gets or sets the number of used fruit points up to which a fruit always succeeds.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.FruitConsumeHandlerConfiguration_AlwaysSuccessfulPoints_Name))]
    [Range(0, int.MaxValue)]
    public int AlwaysSuccessfulPoints { get; set; } = 10;

    /// <summary>
    /// Gets or sets the success rates, depending on how many of the possible fruit points of the character are used.
    /// The points which always succeed don't count. The rate with the lowest matching limit applies.
    /// </summary>
    [MemberOfAggregate]
    [ScaffoldColumn(true)]
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.FruitConsumeHandlerConfiguration_SuccessRates_Name))]
    public ICollection<SuccessRate> SuccessRates { get; set; } = new List<SuccessRate>
    {
        new() { UsedPointsBelowPercent = 10, SuccessPercent = 90 },
        new() { UsedPointsBelowPercent = 30, SuccessPercent = 80 },
        new() { UsedPointsBelowPercent = 50, SuccessPercent = 70 },
        new() { UsedPointsBelowPercent = 80, SuccessPercent = 60 },
    };

    /// <summary>
    /// Gets or sets the success rate in percent when no entry of <see cref="SuccessRates"/> applies anymore.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.FruitConsumeHandlerConfiguration_MinimumSuccessPercent_Name))]
    [Range(0, 100)]
    public int MinimumSuccessPercent { get; set; } = 50;

    /// <summary>
    /// Selects one of the entries by their weights.
    /// </summary>
    /// <param name="chances">The possible points with their chances.</param>
    /// <param name="randomizer">The function which returns a random value from 0 to the exclusive maximum which is passed to it.</param>
    /// <returns>The selected points, or 1 if there is no entry with a chance.</returns>
    internal static byte SelectPoints(IEnumerable<PointsChance> chances, Func<int, int> randomizer)
    {
        var possible = chances.Where(c => c.Weight > 0 && c.Points > 0).ToList();
        if (possible.Count == 0)
        {
            return 1;
        }

        var random = randomizer(possible.Sum(c => c.Weight));
        foreach (var chance in possible)
        {
            random -= chance.Weight;
            if (random < 0)
            {
                return chance.Points;
            }
        }

        return possible[^1].Points;
    }

    /// <summary>
    /// Gets the success rate in percent.
    /// </summary>
    /// <param name="usedPoints">The number of fruit points which the character already used.</param>
    /// <param name="maximumPoints">The maximum number of fruit points of the character.</param>
    /// <returns>The success rate in percent.</returns>
    internal int GetSuccessPercent(int usedPoints, int maximumPoints)
    {
        var countedPoints = usedPoints - this.AlwaysSuccessfulPoints;
        if (countedPoints <= 0)
        {
            return 100;
        }

        return this.SuccessRates
            .Where(rate => (long)countedPoints * 100 < (long)maximumPoints * rate.UsedPointsBelowPercent)
            .MinBy(rate => rate.UsedPointsBelowPercent)?.SuccessPercent
            ?? this.MinimumSuccessPercent;
    }

    /// <summary>
    /// A number of points with its chance.
    /// </summary>
    public class PointsChance
    {
        /// <summary>
        /// Gets or sets the number of points.
        /// </summary>
        [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.FruitConsumeHandlerConfiguration_PointsChance_Points_Name))]
        [Range(1, byte.MaxValue)]
        public byte Points { get; set; } = 1;

        /// <summary>
        /// Gets or sets the weight. The chance is this weight divided by the sum of all weights.
        /// </summary>
        [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.FruitConsumeHandlerConfiguration_PointsChance_Weight_Name))]
        [Range(0, 1_000_000)]
        public int Weight { get; set; }
    }

    /// <summary>
    /// A success rate which applies up to a part of the possible fruit points.
    /// </summary>
    public class SuccessRate
    {
        /// <summary>
        /// Gets or sets the percentage of the possible fruit points, below which this rate applies.
        /// </summary>
        [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.FruitConsumeHandlerConfiguration_SuccessRate_UsedPointsBelowPercent_Name))]
        [Range(0, 100)]
        public int UsedPointsBelowPercent { get; set; }

        /// <summary>
        /// Gets or sets the success rate in percent.
        /// </summary>
        [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.FruitConsumeHandlerConfiguration_SuccessRate_SuccessPercent_Name))]
        [Range(0, 100)]
        public int SuccessPercent { get; set; }
    }
}
