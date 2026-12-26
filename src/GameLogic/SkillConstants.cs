// <copyright file="SkillConstants.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

/// <summary>
/// Numbers of skills which the game logic has to know, because it gets them from the client.
/// </summary>
internal static class SkillConstants
{
    /// <summary>
    /// The number of the ice skill which the ice chance of a crystal sword can apply instead of a
    /// physical hit.
    /// </summary>
    /// <remarks>
    /// The client sends the number as skill id, so it can't come from the game configuration. The
    /// effects of the skill do: they're read from the <see cref="DataModel.Configuration.Skill"/> with
    /// this number, so only the number itself is defined here.
    /// </remarks>
    internal const short Ice = 7;
}
