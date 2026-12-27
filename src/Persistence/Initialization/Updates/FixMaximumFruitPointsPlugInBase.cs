// <copyright file="FixMaximumFruitPointsPlugInBase.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence.Initialization.CharacterClasses;
using MUnique.OpenMU.Persistence.Initialization.Properties;

/// <summary>
/// This update sets the calculation of the maximum fruit points of the magic gladiator and dark lord classes.
/// Before, these classes had the higher maximum of the other classes.
/// </summary>
public abstract class FixMaximumFruitPointsPlugInBase : UpdatePlugInBase
{
    /// <inheritdoc />
    public override string Name => PlugInResources.FixMaximumFruitPointsPlugIn_Name;

    /// <inheritdoc />
    public override string Description => PlugInResources.FixMaximumFruitPointsPlugIn_Description;

    /// <inheritdoc />
    /// <remarks>It lowers a limit of existing characters, so the server owner can decide.</remarks>
    public override bool IsMandatory => false;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2026, 12, 27, 0, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        foreach (var characterClass in gameConfiguration.CharacterClasses.Where(c => c.FruitCalculation == FruitCalculationStrategy.Default))
        {
            characterClass.FruitCalculation = (CharacterClassNumber)characterClass.Number switch
            {
                CharacterClassNumber.MagicGladiator or CharacterClassNumber.DuelMaster => FruitCalculationStrategy.MagicGladiator,
                CharacterClassNumber.DarkLord or CharacterClassNumber.LordEmperor => FruitCalculationStrategy.DarkLord,
                _ => FruitCalculationStrategy.Default,
            };
        }

        return ValueTask.CompletedTask;
    }
}
