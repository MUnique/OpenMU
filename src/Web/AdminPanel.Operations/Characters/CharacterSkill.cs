// <copyright file="CharacterSkill.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Characters;

/// <summary>A skill which a character learned or can learn.</summary>
/// <param name="SkillId">The identifier of the skill.</param>
/// <param name="Number">The number of the skill.</param>
/// <param name="Name">The name of the skill.</param>
/// <param name="IsLearned">Whether the character learned the skill.</param>
/// <param name="Level">The level of a learned master skill.</param>
/// <param name="Tree">The name of the master skill tree, or null for other skills.</param>
/// <param name="Rank">The rank in the master skill tree.</param>
/// <param name="MinimumLevel">The level of the master skill when it's learned.</param>
/// <param name="MaximumLevel">The maximum level of the master skill.</param>
public sealed record CharacterSkill(Guid SkillId, short Number, string Name, bool IsLearned, int Level, string? Tree, byte Rank, byte MinimumLevel, byte MaximumLevel);
