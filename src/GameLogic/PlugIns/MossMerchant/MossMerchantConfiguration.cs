// <copyright file="MossMerchantConfiguration.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns.MossMerchant;

using System.ComponentModel;
using MUnique.OpenMU.GameLogic.PlugIns.PeriodicTasks;
using MUnique.OpenMU.Interfaces;

/// <summary>
/// The configuration of the <c>Moss the Gambler</c> merchant: its timetable, the price of a gamble and the rewards
/// per moss shop item, which only name the values that differ from the defaults.
/// </summary>
public class MossMerchantConfiguration : PeriodicTaskConfiguration
{
    /// <summary>
    /// The default price of one gamble. The client shows the price from its own item data, so its
    /// <c>buyPrice</c> has to match.
    /// </summary>
    public static readonly long DefaultPrice = 1_000_000;

    /// <summary>
    /// The monster number of the moss merchant NPC.
    /// </summary>
    public static readonly short DefaultMerchantNumber = 492;

    /// <summary>
    /// The default time which the merchant stays.
    /// </summary>
    public static readonly TimeSpan DefaultDuration = TimeSpan.FromMinutes(30);

    /// <summary>
    /// The default times at which the merchant appears.
    /// </summary>
    public static readonly IReadOnlyList<TimeOnly> DefaultTimetable = [new(2, 0), new(8, 0), new(14, 0), new(20, 0)];

    /// <summary>
    /// Gets the default message which is shown when the merchant appears, also if none is configured.
    /// </summary>
    public static LocalizedString DefaultStartMessage => LocalizedString.FromResource(() => PlugInResources.MossMerchantSchedule_StartMessage);

    /// <summary>
    /// Gets the default message which is shown when the merchant departs, also if none is configured.
    /// </summary>
    public static LocalizedString DefaultEndMessage => LocalizedString.FromResource(() => PlugInResources.MossMerchantSchedule_EndMessage);

    /// <summary>
    /// Gets or sets the monster number of the merchant; he is spawned by the spawn with the trigger
    /// <see cref="SpawnTrigger.ManuallyForEvent"/>.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.MossMerchantConfiguration_MerchantNumber_Name), Description = nameof(PlugInResources.MossMerchantConfiguration_MerchantNumber_Description), Order = 100)]
    public short MerchantNumber { get; set; } = DefaultMerchantNumber;

    /// <summary>
    /// Gets or sets the price of one gamble, regardless of the purchased moss item.
    /// </summary>
    /// <remarks>
    /// The client shows the price from its own item data, so the moss items need a matching <c>buyPrice</c>. This
    /// value and the rewards are edited in the collapsed "Rewards and price" section, not in the generic form.
    /// </remarks>
    [Browsable(false)]
    [Range(0, int.MaxValue)]
    public long Price { get; set; } = DefaultPrice;

    /// <summary>
    /// Gets or sets the default values of the rewards.
    /// </summary>
    [Browsable(false)]
    public MossRewardProfile Defaults { get; set; } = new();

    /// <summary>
    /// Gets or sets the reward groups, one for each item of the moss shop.
    /// </summary>
    [Browsable(false)]
    public IList<MossRewardGroup> RewardGroups { get; set; } = MossRewardDefaults.CreateRewardGroups();

    /// <summary>
    /// Gets the end of the appearance which is active at the specified time.
    /// </summary>
    /// <param name="utcNow">The current time, in UTC.</param>
    /// <param name="serverTimeZone">The time zone in which the times of the timetable are defined.</param>
    /// <returns>The end of the appearance, in UTC; or <see langword="null"/> if he doesn't appear at this time.</returns>
    public DateTime? GetActiveWindowEndUtc(DateTime utcNow, TimeZoneInfo serverTimeZone)
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utcNow, serverTimeZone));
        DateTime? latestEnd = null;

        // Yesterday as well, because an appearance can last over midnight.
        foreach (var date in new[] { today.AddDays(-1), today })
        {
            foreach (var time in this.Timetable)
            {
                var startUtc = TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(time, DateTimeKind.Unspecified), serverTimeZone);
                var endUtc = startUtc.Add(this.TaskDuration);
                if (startUtc <= utcNow && utcNow < endUtc && (latestEnd is null || endUtc > latestEnd))
                {
                    latestEnd = endUtc;
                }
            }
        }

        return latestEnd;
    }
}
