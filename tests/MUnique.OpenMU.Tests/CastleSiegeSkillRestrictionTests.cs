// <copyright file="CastleSiegeSkillRestrictionTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.CastleSiege;
using MUnique.OpenMU.GameLogic.PlayerActions.Skills;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.Views.World;
using MUnique.OpenMU.Pathfinding;
using MUnique.OpenMU.PlugIns;
using AttributeRequirement = MUnique.OpenMU.Persistence.BasicModel.AttributeRequirement;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;
using Skill = MUnique.OpenMU.Persistence.BasicModel.Skill;

/// <summary>
/// Tests that the skills of the Castle Siege can only be used on the siege map during the battle.
/// </summary>
[TestFixture]
public class CastleSiegeSkillRestrictionTests
{
    private const short CrescentMoonSlash = 44;
    private const short Stun = 67;
    private const short Impale = 47;
    private const int ManaCost = 20;
    private const int InitialMana = 100;

    /// <summary>
    /// Tests that a targeted siege skill is only performed on the siege map during the battle.
    /// </summary>
    /// <param name="state">The state of the siege.</param>
    /// <param name="isOnSiegeMap">If set to <c>true</c>, the player is on the siege map.</param>
    /// <param name="isAllowed">If set to <c>true</c>, the skill should be performed.</param>
    [TestCase(CastleSiegeState.Start, true, true)]
    [TestCase(CastleSiegeState.Start, false, false)]
    [TestCase(CastleSiegeState.Ready, true, false)]
    [TestCase(CastleSiegeState.End, true, false)]
    public async ValueTask TargetedSkillAsync(CastleSiegeState state, bool isOnSiegeMap, bool isAllowed)
    {
        var player = await CreatePlayerAsync(state, isOnSiegeMap, CrescentMoonSlash, SkillType.DirectHit).ConfigureAwait(false);

        await new TargetedSkillDefaultPlugin().PerformSkillAsync(player, player, (ushort)CrescentMoonSlash).ConfigureAwait(false);

        AssertIsPerformed(player, isAllowed);
        Mock.Get(player.ViewPlugIns.GetPlugIn<IShowSkillAnimationPlugIn>()!)
            .Verify(v => v.ShowSkillAnimationAsync(It.IsAny<IAttacker>(), It.IsAny<IAttackable?>(), It.IsAny<MUnique.OpenMU.DataModel.Configuration.Skill>(), It.IsAny<bool>()), isAllowed ? Times.Once() : Times.Never());
    }

    /// <summary>
    /// Tests that an area siege skill is only performed on the siege map during the battle.
    /// </summary>
    /// <param name="state">The state of the siege.</param>
    /// <param name="isOnSiegeMap">If set to <c>true</c>, the player is on the siege map.</param>
    /// <param name="isAllowed">If set to <c>true</c>, the skill should be performed.</param>
    [TestCase(CastleSiegeState.Start, true, true)]
    [TestCase(CastleSiegeState.Start, false, false)]
    [TestCase(CastleSiegeState.Ready, true, false)]
    public async ValueTask AreaSkillAsync(CastleSiegeState state, bool isOnSiegeMap, bool isAllowed)
    {
        var player = await CreatePlayerAsync(state, isOnSiegeMap, Stun, SkillType.AreaSkillAutomaticHits).ConfigureAwait(false);

        await new AreaSkillAttackAction().AttackAsync(player, 0, (ushort)Stun, player.Position, 0).ConfigureAwait(false);

        AssertIsPerformed(player, isAllowed);
    }

    /// <summary>
    /// Tests that other skills can be used everywhere.
    /// </summary>
    [Test]
    public async ValueTask OtherSkillIsNotRestrictedAsync()
    {
        var player = await CreatePlayerAsync(CastleSiegeState.Ready, false, Impale, SkillType.DirectHit).ConfigureAwait(false);

        await new TargetedSkillDefaultPlugin().PerformSkillAsync(player, player, (ushort)Impale).ConfigureAwait(false);

        AssertIsPerformed(player, true);
    }

    /// <summary>
    /// Tests that the skill types of the siege are restricted as well, without having their number in the configuration.
    /// </summary>
    /// <param name="skillType">The type of the skill.</param>
    [TestCase(SkillType.CastleSiegeSkill)]
    [TestCase(SkillType.CastleSiegeSpecial)]
    public async ValueTask SiegeSkillTypeIsRestrictedAsync(SkillType skillType)
    {
        var player = await CreatePlayerAsync(CastleSiegeState.Ready, true, Impale, skillType).ConfigureAwait(false);

        await new TargetedSkillDefaultPlugin().PerformSkillAsync(player, player, (ushort)Impale).ConfigureAwait(false);

        AssertIsPerformed(player, false);
    }

    /// <summary>
    /// Tests that the skills are restricted when the server has no Castle Siege at all.
    /// </summary>
    [Test]
    public async ValueTask SkillIsRestrictedWithoutSiegeAsync()
    {
        var gameContext = CreateGameContext(true);
        var player = await CreatePlayerAsync(gameContext, CrescentMoonSlash, SkillType.DirectHit).ConfigureAwait(false);

        await new TargetedSkillDefaultPlugin().PerformSkillAsync(player, player, (ushort)CrescentMoonSlash).ConfigureAwait(false);

        AssertIsPerformed(player, false);
    }

    /// <summary>
    /// Tests that the skills can be used everywhere when the server owner deactivated the plugin.
    /// </summary>
    [Test]
    public async ValueTask DeactivatedPlugInAllowsSkillAsync()
    {
        var gameContext = CreateGameContext(false);
        var player = await CreatePlayerAsync(gameContext, CrescentMoonSlash, SkillType.DirectHit).ConfigureAwait(false);

        await new TargetedSkillDefaultPlugin().PerformSkillAsync(player, player, (ushort)CrescentMoonSlash).ConfigureAwait(false);

        AssertIsPerformed(player, true);
    }

    private static void AssertIsPerformed(Player player, bool isPerformed)
    {
        Assert.That(player.Attributes![Stats.CurrentMana], Is.EqualTo(isPerformed ? InitialMana - ManaCost : InitialMana));
    }

    private static IGameContext CreateGameContext(bool isRestrictionActive)
        => GameContextTestHelper.CreateGameContext(
        [
            new PlugInConfiguration { TypeId = typeof(CastleSiegePlugIn).GUID, IsActive = true },
            new PlugInConfiguration { TypeId = typeof(CastleSiegeSkillRestrictionPlugIn).GUID, IsActive = isRestrictionActive },
        ]);

    private static async ValueTask<Player> CreatePlayerAsync(CastleSiegeState state, bool isOnSiegeMap, short skillNumber, SkillType skillType)
    {
        var gameContext = CreateGameContext(true);
        var siegeMap = new BasicModel.GameMapDefinition { Number = 30, TerrainData = new byte[ushort.MaxValue + 3] };
        gameContext.Configuration.Maps.Add(siegeMap);
        var configuration = new BasicModel.CastleSiegeConfiguration { Enabled = true, CastleSiegeMapDefinition = siegeMap };
        configuration.StateSchedule.Add(new BasicModel.CastleSiegeStateScheduleEntry { State = CastleSiegeState.Ready, DayOfWeek = DayOfWeek.Monday });
        configuration.StateSchedule.Add(new BasicModel.CastleSiegeStateScheduleEntry { State = CastleSiegeState.Start, DayOfWeek = DayOfWeek.Tuesday });
        gameContext.Configuration.CastleSiegeConfiguration = configuration;

        var plugIn = gameContext.PlugInManager.GetActivePlugInsOf<IPeriodicTaskPlugIn>().OfType<CastleSiegePlugIn>().Single();
        await plugIn.ExecuteTaskAsync(gameContext).ConfigureAwait(false);
        plugIn.GetContext(gameContext)!.CurrentState = state;

        var player = await CreatePlayerAsync(gameContext, skillNumber, skillType).ConfigureAwait(false);
        if (isOnSiegeMap)
        {
            player.SetCurrentMapSilently(new GameMap(siegeMap, TimeSpan.FromMinutes(1), 8));
        }

        return player;
    }

    private static async ValueTask<Player> CreatePlayerAsync(IGameContext gameContext, short skillNumber, SkillType skillType)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        player.Position = new Point(10, 10);
        player.Attributes![Stats.CurrentMana] = InitialMana;
        var skill = new Skill { Number = skillNumber, SkillType = skillType, Target = SkillTarget.Explicit, Range = 5 };
        skill.ConsumeRequirements.Add(new AttributeRequirement { Attribute = Stats.CurrentMana, MinimumValue = ManaCost });
        await player.SkillList!.AddLearnedSkillAsync(skill).ConfigureAwait(false);
        return player;
    }
}
