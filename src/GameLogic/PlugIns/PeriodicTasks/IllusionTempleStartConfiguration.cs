// <copyright file="IllusionTempleStartConfiguration.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns.PeriodicTasks;

/// <summary>
/// The Illusion temple start configuration.
/// </summary>
public class IllusionTempleStartConfiguration : MiniGameStartConfiguration
{
    /// <summary>
    /// Gets the default configuration for Illusion Temple.
    /// </summary>
    public static IllusionTempleStartConfiguration Default =>
        new()
        {
            PreStartMessageDelay = TimeSpan.Zero,
            EntranceOpenedMessage = "Illusion Temple entrance is open and closes in {0} minute(s).",
            EntranceClosedMessage = "Illusion Temple entrance closed.",
            TaskDuration = TimeSpan.FromMinutes(15),
            Timetable = GenerateTimeSequence(TimeSpan.FromHours(4), startLimit: new TimeOnly(3, 30)).ToList(),
        };
}