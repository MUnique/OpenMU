// <copyright file="CharacterClassInitialization.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Version095d;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.Initialization.CharacterClasses;
using MUnique.OpenMU.Persistence.Initialization.Properties;

/// <summary>
/// Initialization of character classes data for Version 0.95d.
/// </summary>
/// <remarks>
/// The client of this version already supports the second classes of the dark wizard, dark knight and fairy elf,
/// which are reached by the quests of Sevina the Priestess.
/// </remarks>
internal class CharacterClassInitialization : Initialization.CharacterClasses.CharacterClassInitialization
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CharacterClassInitialization"/> class.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="gameConfiguration">The game configuration.</param>
    public CharacterClassInitialization(IContext context, GameConfiguration gameConfiguration)
        : base(context, gameConfiguration)
    {
    }

    /// <inheritdoc />
    protected override bool UseClassicPvp => true;

    /// <inheritdoc />
    public override void Initialize()
    {
        this.CreateDarkKnight(CharacterClassNumber.DarkKnight, LocalizedString.FromResource(() => CharacterClassNames.DarkKnight), false, this.CreateBladeKnight(), true);
        this.CreateDarkWizard(CharacterClassNumber.DarkWizard, LocalizedString.FromResource(() => CharacterClassNames.DarkWizard), false, this.CreateSoulMaster(), true);
        this.CreateFairyElf(CharacterClassNumber.FairyElf, LocalizedString.FromResource(() => CharacterClassNames.FairyElf), false, this.CreateMuseElf(), true);
        this.CreateMagicGladiator(CharacterClassNumber.MagicGladiator, LocalizedString.FromResource(() => CharacterClassNames.MagicGladiator), false, null, true);
    }

    /// <summary>
    /// Adds the second classes to an existing configuration, which only has the first classes.
    /// </summary>
    /// <returns>The added second classes. A second class which already exists isn't added again.</returns>
    internal IReadOnlyList<CharacterClass> AddSecondClasses()
    {
        var result = new List<CharacterClass>();
        void Add(CharacterClassNumber firstClassNumber, CharacterClassNumber secondClassNumber, Func<CharacterClass> createSecondClass)
        {
            if (this.GameConfiguration.CharacterClasses.FirstOrDefault(c => c.Number == (byte)firstClassNumber) is not { } firstClass
                || this.GameConfiguration.CharacterClasses.Any(c => c.Number == (byte)secondClassNumber))
            {
                return;
            }

            var secondClass = createSecondClass();
            secondClass.HomeMap = firstClass.HomeMap;
            firstClass.NextGenerationClass = secondClass;
            result.Add(secondClass);
        }

        Add(CharacterClassNumber.DarkKnight, CharacterClassNumber.BladeKnight, this.CreateBladeKnight);
        Add(CharacterClassNumber.DarkWizard, CharacterClassNumber.SoulMaster, this.CreateSoulMaster);
        Add(CharacterClassNumber.FairyElf, CharacterClassNumber.MuseElf, this.CreateMuseElf);
        return result;
    }

    private CharacterClass CreateBladeKnight() => this.CreateDarkKnight(CharacterClassNumber.BladeKnight, LocalizedString.FromResource(() => CharacterClassNames.BladeKnight), false, null, false);

    private CharacterClass CreateSoulMaster() => this.CreateDarkWizard(CharacterClassNumber.SoulMaster, LocalizedString.FromResource(() => CharacterClassNames.SoulMaster), false, null, false);

    private CharacterClass CreateMuseElf() => this.CreateFairyElf(CharacterClassNumber.MuseElf, LocalizedString.FromResource(() => CharacterClassNames.MuseElf), false, null, false);
}
