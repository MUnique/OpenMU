// <copyright file="WeaponBonusHelper.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.CharacterClasses;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.Attributes;

/// <summary>
/// Defines which damage bonus of the master skills applies to which equipped weapon type.
/// </summary>
internal static class WeaponBonusHelper
{
    /// <summary>
    /// Adds the missing relationships between the equipped weapon types and their damage bonuses to the character class.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="gameConfiguration">The game configuration.</param>
    /// <param name="characterClass">The character class.</param>
    public static void AddWeaponBonuses(IContext context, GameConfiguration gameConfiguration, CharacterClass characterClass)
    {
        switch ((CharacterClassNumber)characterClass.Number)
        {
            case CharacterClassNumber.DarkKnight or CharacterClassNumber.BladeKnight or CharacterClassNumber.BladeMaster:
                AddBonus(Stats.WeaponTypeBonusDamage, Stats.OneHandedSwordCount, Stats.OneHandedSwordBonusDamage);
                AddBonus(Stats.WeaponTypeBonusDamage, Stats.IsMaceEquipped, Stats.MaceBonusDamage);
                AddAverageOfBothWeapons();
                AddBonus(Stats.MasterSkillPhysBonusDmg, Stats.IsSpearEquipped, Stats.SpearBonusDamage);
                AddTwoHandedSwordBonuses();
                break;
            case CharacterClassNumber.MagicGladiator or CharacterClassNumber.DuelMaster:
                AddBonus(Stats.WeaponTypeBonusDamage, Stats.OneHandedSwordCount, Stats.OneHandedSwordBonusDamage);
                AddAverageOfBothWeapons();
                AddTwoHandedSwordBonuses();
                AddBonus(Stats.FinalDamageIncreasePvp, Stats.IsTwoHandedStaffEquipped, Stats.TwoHandedStaffMasteryBonusDamage);

                // Like IsOneHandedSwordEquipped, the count is "switched off" if a one-handed staff is equipped.
                // A factor alone would result in 1, so it needs a base value, too.
                AddRelationship(Stats.OneHandedSwordCount, 0, Stats.IsOneHandedStaffEquipped, InputOperator.ExponentiateByAttribute, AggregateType.Multiplicate);
                if (characterClass.BaseAttributeValues.All(v => v.Definition != Stats.OneHandedSwordCount))
                {
                    characterClass.BaseAttributeValues.Add(CharacterClassHelper.CreateConstValueAttribute(context, gameConfiguration, 0, Stats.OneHandedSwordCount));
                }

                break;
            case CharacterClassNumber.RageFighter or CharacterClassNumber.FistMaster:
                AddBonus(Stats.WeaponTypeBonusDamage, Stats.IsGloveWeaponEquipped, Stats.GloveWeaponBonusDamage);
                AddAverageOfBothWeapons();
                break;
            case CharacterClassNumber.DarkLord or CharacterClassNumber.LordEmperor:
                AddBonus(Stats.MasterSkillPhysBonusDmg, Stats.IsScepterEquipped, Stats.ScepterStrBonusDamage);
                AddBonus(Stats.FinalDamageIncreasePvp, Stats.IsScepterEquipped, Stats.ScepterMasteryBonusDamage);
                break;
            case CharacterClassNumber.FairyElf or CharacterClassNumber.MuseElf or CharacterClassNumber.HighElf:
                AddBonus(Stats.PhysicalDamageBonusBeforeBuffs, Stats.IsBowEquipped, Stats.BowStrBonusDamage);
                AddBonus(Stats.PhysicalDamageBonusBeforeBuffs, Stats.IsCrossBowEquipped, Stats.CrossBowStrBonusDamage);
                AddBonus(Stats.FinalDamageIncreasePvp, Stats.IsCrossBowEquipped, Stats.CrossBowMasteryBonusDamage);
                break;
            case CharacterClassNumber.DarkWizard or CharacterClassNumber.SoulMaster or CharacterClassNumber.GrandMaster:
                AddBonus(Stats.FinalDamageIncreasePvp, Stats.IsTwoHandedStaffEquipped, Stats.TwoHandedStaffMasteryBonusDamage);
                break;
            case CharacterClassNumber.Summoner or CharacterClassNumber.BloodySummoner or CharacterClassNumber.DimensionMaster:
                AddBonus(Stats.FinalDamageIncreasePvp, Stats.IsStickEquipped, Stats.StickMasteryBonusDamage);
                break;
            default:
                // Other classes have no weapon bonuses.
                break;
        }

        void AddTwoHandedSwordBonuses()
        {
            AddBonus(Stats.PhysicalDamageBonusBeforeBuffs, Stats.IsTwoHandedSwordEquipped, Stats.TwoHandedSwordStrBonusDamage);
            AddBonus(Stats.FinalDamageIncreasePvp, Stats.IsTwoHandedSwordEquipped, Stats.TwoHandedSwordMasteryBonusDamage);
        }

        // Each equipped weapon adds the bonus of its type. With a double wield, the sum is halved.
        void AddAverageOfBothWeapons()
        {
            AddRelationship(Stats.WeaponTypeBonusDamage, 0.5f, Stats.HasDoubleWield, InputOperator.ExponentiateByAttribute, AggregateType.Multiplicate);
            AddRelationship(Stats.MasterSkillPhysBonusDmg, 1, Stats.WeaponTypeBonusDamage, InputOperator.Multiply, AggregateType.AddRaw);
        }

        void AddBonus(AttributeDefinition target, AttributeDefinition weapon, AttributeDefinition bonus)
        {
            if (!Exists(target, bonus, weapon))
            {
                characterClass.AttributeCombinations.Add(CharacterClassHelper.CreateConditionalRelationship(context, gameConfiguration, target, weapon, bonus));
            }
        }

        void AddRelationship(AttributeDefinition target, float operand, AttributeDefinition input, InputOperator inputOperator, AggregateType aggregateType)
        {
            if (!Exists(target, input, null))
            {
                characterClass.AttributeCombinations.Add(CharacterClassHelper.CreateAttributeRelationship(context, gameConfiguration, target, operand, input, inputOperator, aggregateType));
            }
        }

        bool Exists(AttributeDefinition target, AttributeDefinition input, AttributeDefinition? operand)
            => characterClass.AttributeCombinations.Any(r => r.TargetAttribute == target && r.InputAttribute == input && r.OperandAttribute == operand);
    }
}
