// <copyright file="CastleSiegeSkillRequirementTests.cs" company="MUnique">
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
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Pathfinding;
using MUnique.OpenMU.PlugIns;
using AttributeRequirement = MUnique.OpenMU.Persistence.BasicModel.AttributeRequirement;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;
using Skill = MUnique.OpenMU.Persistence.BasicModel.Skill;

/// <summary>
/// Tests that the skills of the Castle Siege can only be used on the siege map during the battle,
/// and some of them only with a certain position in a participating guild.
/// </summary>
[TestFixture]
public class CastleSiegeSkillRequirementTests
{
    private const short CrescentMoonSlash = 44;
    private const short Stun = 67;
    private const short Impale = 47;
    private const uint SiegeGuildId = 1;
    private const uint OtherGuildId = 2;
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
        var (player, _, _) = await CreatePlayerAsync(state, isOnSiegeMap, CrescentMoonSlash, SkillType.DirectHit).ConfigureAwait(false);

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
        var (player, _, _) = await CreatePlayerAsync(state, isOnSiegeMap, Stun, SkillType.AreaSkillAutomaticHits).ConfigureAwait(false);

        await new AreaSkillAttackAction().AttackAsync(player, 0, (ushort)Stun, player.Position, 0).ConfigureAwait(false);

        AssertIsPerformed(player, isAllowed);
    }

    /// <summary>
    /// Tests that other skills can be used everywhere.
    /// </summary>
    [Test]
    public async ValueTask OtherSkillIsNotRestrictedAsync()
    {
        var (player, _, _) = await CreatePlayerAsync(CastleSiegeState.Ready, false, Impale, SkillType.DirectHit).ConfigureAwait(false);

        await new TargetedSkillDefaultPlugin().PerformSkillAsync(player, player, (ushort)Impale).ConfigureAwait(false);

        AssertIsPerformed(player, true);
    }

    /// <summary>
    /// Tests that the player gets and loses the attribute when the battle starts and ends while being on the siege map.
    /// </summary>
    [Test]
    public async ValueTask AttributeFollowsStateOfSiegeAsync()
    {
        var (player, context, _) = await CreatePlayerAsync(CastleSiegeState.Ready, true, CrescentMoonSlash, SkillType.DirectHit).ConfigureAwait(false);
        Assert.That(player.Attributes![Stats.IsSiegeOccupant], Is.EqualTo(0));

        context.CurrentState = CastleSiegeState.Start;
        Assert.That(player.Attributes[Stats.IsSiegeOccupant], Is.EqualTo(1));

        context.CurrentState = CastleSiegeState.End;
        Assert.That(player.Attributes[Stats.IsSiegeOccupant], Is.EqualTo(0));
    }

    /// <summary>
    /// Tests that the player loses the attribute when leaving the siege map, gets it again when returning,
    /// and that a repeated entering doesn't add it twice.
    /// </summary>
    [Test]
    public async ValueTask AttributeFollowsMapOfPlayerAsync()
    {
        var (player, context, map) = await CreatePlayerAsync(CastleSiegeState.Start, true, CrescentMoonSlash, SkillType.DirectHit).ConfigureAwait(false);
        context.TrackPlayer(player, map);
        Assert.That(player.Attributes![Stats.IsSiegeOccupant], Is.EqualTo(1));

        await map.RemoveAsync(player).ConfigureAwait(false);
        Assert.That(player.Attributes[Stats.IsSiegeOccupant], Is.EqualTo(0));

        await map.AddAsync(player).ConfigureAwait(false);
        Assert.That(player.Attributes[Stats.IsSiegeOccupant], Is.EqualTo(1));
    }

    /// <summary>
    /// Tests that a player who is on the siege map already gets the attribute when the server starts during the battle.
    /// </summary>
    [Test]
    public async ValueTask PlayerOnMapBeforeInitializationAsync()
    {
        var gameContext = CreateGameContext();
        var siegeMap = AddSiegeConfiguration(gameContext);
        var player = await CreatePlayerAsync(gameContext, CrescentMoonSlash, SkillType.DirectHit).ConfigureAwait(false);
        await gameContext.AddPlayerAsync(player).ConfigureAwait(false);
        var map = (await gameContext.GetMapAsync((ushort)siegeMap.Number).ConfigureAwait(false))!;
        player.SetCurrentMapSilently(map);

        var context = await InitializeSiegeAsync(gameContext).ConfigureAwait(false);
        context.CurrentState = CastleSiegeState.Start;

        Assert.That(player.Attributes![Stats.IsSiegeOccupant], Is.EqualTo(1));
    }

    /// <summary>
    /// Tests that the attributes of the guild positions follow the guild status of the player.
    /// </summary>
    [Test]
    public async ValueTask AttributesFollowGuildPositionAsync()
    {
        var player = await CreatePlayerAsync(CreateGameContext(), CrescentMoonSlash, SkillType.DirectHit).ConfigureAwait(false);
        Assert.That(DescribePosition(player), Is.EqualTo("0 0 0"));

        player.GuildStatus = new GuildMemberStatus(SiegeGuildId, GuildPosition.GuildMaster);
        Assert.That(DescribePosition(player), Is.EqualTo("1 1 0"));

        player.GuildStatus = new GuildMemberStatus(SiegeGuildId, GuildPosition.AssistantMaster);
        Assert.That(DescribePosition(player), Is.EqualTo("0 1 0"));

        player.GuildStatus = new GuildMemberStatus(SiegeGuildId, GuildPosition.BattleMaster);
        Assert.That(DescribePosition(player), Is.EqualTo("0 0 1"));

        player.GuildStatus = new GuildMemberStatus(SiegeGuildId, GuildPosition.NormalMember);
        Assert.That(DescribePosition(player), Is.EqualTo("0 0 0"));

        player.GuildStatus = new GuildMemberStatus(SiegeGuildId, GuildPosition.GuildMaster);
        player.GuildStatus = null;
        Assert.That(DescribePosition(player), Is.EqualTo("0 0 0"));
    }

    /// <summary>
    /// Tests that only players of a guild which takes part in the siege are participants, as long as they are on the siege map.
    /// </summary>
    /// <param name="guildId">The id of the guild of the player.</param>
    /// <param name="expected">The expected value of the attribute.</param>
    [TestCase(SiegeGuildId, 1)]
    [TestCase(OtherGuildId, 0)]
    public async ValueTask ParticipantAttributeAsync(uint guildId, int expected)
    {
        var (player, context, map) = await CreatePlayerAsync(CastleSiegeState.Start, true, CrescentMoonSlash, SkillType.DirectHit).ConfigureAwait(false);
        AddSiegeGuild(context);
        player.GuildStatus = new GuildMemberStatus(guildId, GuildPosition.NormalMember);

        await context.SynchronizePlayerJoinSideAsync(player).ConfigureAwait(false);
        Assert.That(player.Attributes![Stats.IsSiegeParticipant], Is.EqualTo(expected));

        await map.RemoveAsync(player).ConfigureAwait(false);
        Assert.That(player.Attributes[Stats.IsSiegeParticipant], Is.EqualTo(0));
    }

    /// <summary>
    /// Tests that a skill which is reserved for battle masters is refused when a normal member sends it during the battle.
    /// </summary>
    /// <param name="guildId">The id of the guild of the player.</param>
    /// <param name="position">The position of the player in the guild.</param>
    /// <param name="isAllowed">If set to <c>true</c>, the skill should be performed.</param>
    [TestCase(SiegeGuildId, GuildPosition.NormalMember, false)]
    [TestCase(SiegeGuildId, GuildPosition.GuildMaster, false)]
    [TestCase(SiegeGuildId, GuildPosition.BattleMaster, true)]
    [TestCase(OtherGuildId, GuildPosition.BattleMaster, false)]
    public async ValueTask SkillOfBattleMasterAsync(uint guildId, GuildPosition position, bool isAllowed)
    {
        var (player, context, _) = await CreatePlayerAsync(CastleSiegeState.Start, true, Stun, SkillType.AreaSkillAutomaticHits).ConfigureAwait(false);
        var requirements = player.SkillList!.GetSkill((ushort)Stun)!.Skill!.Requirements;
        requirements.Add(new AttributeRequirement { Attribute = Stats.IsSiegeParticipant, MinimumValue = 1 });
        requirements.Add(new AttributeRequirement { Attribute = Stats.IsGuildBattleMaster, MinimumValue = 1 });
        AddSiegeGuild(context);
        player.GuildStatus = new GuildMemberStatus(guildId, position);
        await context.SynchronizePlayerJoinSideAsync(player).ConfigureAwait(false);

        await new AreaSkillAttackAction().AttackAsync(player, 0, (ushort)Stun, player.Position, 0).ConfigureAwait(false);

        AssertIsPerformed(player, isAllowed);
    }

    private static void AddSiegeGuild(CastleSiegeContext context) => context.AddSelectedGuild(new CastleSiegeGuildParticipant
    {
        GuildId = SiegeGuildId,
        PersistentGuildId = Guid.NewGuid(),
        GuildName = "Attackers",
        Side = CastleSiegeJoinSide.Attack1,
        IsAllianceMaster = true,
    });

    private static string DescribePosition(Player player)
        => $"{player.Attributes![Stats.IsGuildMaster]} {player.Attributes[Stats.IsGuildCommander]} {player.Attributes[Stats.IsGuildBattleMaster]}";

    private static void AssertIsPerformed(Player player, bool isPerformed)
    {
        Assert.That(player.Attributes![Stats.CurrentMana], Is.EqualTo(isPerformed ? InitialMana - ManaCost : InitialMana));
    }

    private static GameContext CreateGameContext()
        => (GameContext)GameContextTestHelper.CreateGameContext(
        [
            new PlugInConfiguration { TypeId = typeof(CastleSiegePlugIn).GUID, IsActive = true },
        ]);

    private static GameMapDefinition AddSiegeConfiguration(IGameContext gameContext)
    {
        var siegeMap = new BasicModel.GameMapDefinition { Number = 30, TerrainData = new byte[ushort.MaxValue + 3] };
        gameContext.Configuration.Maps.Add(siegeMap);
        var configuration = new BasicModel.CastleSiegeConfiguration { Enabled = true, CastleSiegeMapDefinition = siegeMap };
        configuration.StateSchedule.Add(new BasicModel.CastleSiegeStateScheduleEntry { State = CastleSiegeState.Ready, DayOfWeek = DayOfWeek.Monday });
        configuration.StateSchedule.Add(new BasicModel.CastleSiegeStateScheduleEntry { State = CastleSiegeState.Start, DayOfWeek = DayOfWeek.Tuesday });
        gameContext.Configuration.CastleSiegeConfiguration = configuration;
        return siegeMap;
    }

    private static async ValueTask<CastleSiegeContext> InitializeSiegeAsync(IGameContext gameContext)
    {
        var plugIn = gameContext.PlugInManager.GetActivePlugInsOf<IPeriodicTaskPlugIn>().OfType<CastleSiegePlugIn>().Single();
        await plugIn.ExecuteTaskAsync(gameContext).ConfigureAwait(false);
        return plugIn.GetContext(gameContext)!;
    }

    private static async ValueTask<(Player Player, CastleSiegeContext Context, GameMap SiegeMap)> CreatePlayerAsync(CastleSiegeState state, bool isOnSiegeMap, short skillNumber, SkillType skillType)
    {
        var gameContext = CreateGameContext();
        var siegeMap = AddSiegeConfiguration(gameContext);
        var context = await InitializeSiegeAsync(gameContext).ConfigureAwait(false);
        context.CurrentState = state;

        var player = await CreatePlayerAsync(gameContext, skillNumber, skillType).ConfigureAwait(false);
        var map = (await gameContext.GetMapAsync((ushort)siegeMap.Number).ConfigureAwait(false))!;
        if (isOnSiegeMap)
        {
            player.SetCurrentMapSilently(map);
            await map.AddAsync(player).ConfigureAwait(false);
        }

        return (player, context, map);
    }

    private static async ValueTask<Player> CreatePlayerAsync(IGameContext gameContext, short skillNumber, SkillType skillType)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        player.Position = new Point(10, 10);
        player.Attributes![Stats.CurrentMana] = InitialMana;
        var skill = new Skill { Number = skillNumber, SkillType = skillType, Target = SkillTarget.Explicit, Range = 5 };
        skill.ConsumeRequirements.Add(new AttributeRequirement { Attribute = Stats.CurrentMana, MinimumValue = ManaCost });
        if (skillNumber != Impale)
        {
            skill.Requirements.Add(new AttributeRequirement { Attribute = Stats.IsSiegeOccupant, MinimumValue = 1 });
        }

        await player.SkillList!.AddLearnedSkillAsync(skill).ConfigureAwait(false);
        return player;
    }
}
