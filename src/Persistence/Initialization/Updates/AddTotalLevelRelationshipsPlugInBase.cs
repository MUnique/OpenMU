// <copyright file="AddTotalLevelRelationshipsPlugInBase.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.Attributes;

/// <summary>
/// This update adds the <see cref="Stats.TotalLevel"/> attribute and, to every character class, its relationships
/// to <see cref="Stats.Level"/> and <see cref="Stats.MasterLevel"/>, where they're missing. Databases which were
/// initialized before these existed don't have them, and the level requirements of items are held against the total level.
/// </summary>
public abstract class AddTotalLevelRelationshipsPlugInBase : UpdatePlugInBase
{
    /// <inheritdoc />
    public override string Name => Properties.PlugInResources.AddTotalLevelRelationshipsPlugInBase_Name;

    /// <inheritdoc />
    public override string Description => Properties.PlugInResources.AddTotalLevelRelationshipsPlugInBase_Description;

    /// <inheritdoc />
    public override bool IsMandatory => true;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        var totalLevel = GetOrAdd(context, gameConfiguration, Stats.TotalLevel);
        var level = GetOrAdd(context, gameConfiguration, Stats.Level);
        var masterLevel = GetOrAdd(context, gameConfiguration, Stats.MasterLevel);
        foreach (var characterClass in gameConfiguration.CharacterClasses)
        {
            AddIfMissing(context, characterClass, totalLevel, level);
            AddIfMissing(context, characterClass, totalLevel, masterLevel);
        }

        return ValueTask.CompletedTask;
    }

    private static AttributeDefinition GetOrAdd(IContext context, GameConfiguration gameConfiguration, AttributeDefinition definition)
    {
        if (gameConfiguration.Attributes.FirstOrDefault(a => a.Id == definition.Id) is { } existing)
        {
            return existing;
        }

        var attribute = context.CreateNew<AttributeDefinition>(definition.Id, definition.Designation, definition.Description);
        gameConfiguration.Attributes.Add(attribute);
        return attribute;
    }

    private static void AddIfMissing(IContext context, CharacterClass characterClass, AttributeDefinition target, AttributeDefinition input)
    {
        if (characterClass.AttributeCombinations.Any(r => r.TargetAttribute?.Id == target.Id && r.InputAttribute?.Id == input.Id))
        {
            return;
        }

        characterClass.AttributeCombinations.Add(context.CreateNew<AttributeRelationship>(
            target,
            1,
            input,
            InputOperator.Multiply,
            default(AttributeDefinition?),
            AggregateType.AddRaw));
    }
}
