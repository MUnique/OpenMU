// <copyright file="Player.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using System;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Threading;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.GuildWar;
using MUnique.OpenMU.GameLogic.MiniGames;
using MUnique.OpenMU.GameLogic.MuHelper;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.Pet;
using MUnique.OpenMU.GameLogic.PlayerActions;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;
using MUnique.OpenMU.GameLogic.PlayerActions.Skills;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.Views;
using MUnique.OpenMU.GameLogic.Views.Character;
using MUnique.OpenMU.GameLogic.Views.Guild;
using MUnique.OpenMU.GameLogic.Views.Inventory;
using MUnique.OpenMU.GameLogic.Views.MuHelper;
using MUnique.OpenMU.GameLogic.Views.NPC;
using MUnique.OpenMU.GameLogic.Views.Quest;
using MUnique.OpenMU.GameLogic.Views.World;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Pathfinding;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.PlugIns;
using Nito.AsyncEx;

/// <summary>
/// The base implementation of a player.
/// </summary>
public class Player : AsyncDisposable, IBucketMapObserver, IAttackable, IAttacker, ITrader, IPartyMember, IRotatable, IHasBucketInformation, ISupportWalk, IMovable, ILoggerOwner<Player>
{
    private static readonly MagicEffectDefinition GMEffect = new GameMasterMagicEffectDefinition
    {
        InformObservers = true,
        Name = "GM MARK",
        Number = 28,
        StopByDeath = false,
    };

    private readonly PlayerExperience _experience;

    /// <summary>
    /// Serializes context mutations done by this player's action handlers against the periodic and
    /// disconnect progress saves, which run on an independent timer flow. See
    /// <see cref="RunPersistenceExclusiveAsync{T}"/>.
    /// </summary>
    private readonly PlayerPersistence _persistence;

    private readonly PlayerMovement _movement;

    private readonly PlayerSummon _summon;

    private readonly PlayerMapTransitions _mapTransitions;

    private readonly PlayerStorages _storages;

    private readonly PlayerCombat _combat;

    private readonly PlayerItemDurability _itemDurability;

    private readonly PlayerAppearanceData _appearanceData;

    private readonly ObserverToWorldViewAdapter _observerToWorldViewAdapter;

    private readonly Lazy<MuHelper.MuHelper> _muHelperLazy;

    private readonly MapPowerUps _mapPowerUps = new();

    private readonly AccountAttributeGrantPowerUps _accountAttributeGrantPowerUps = new();

    private readonly RespawnCoordinator _respawnCoordinator;

    private Character? _selectedCharacter;

    private ICustomPlugInContainer<IViewPlugIn>? _viewPlugIns;

    private DateTime _lastRegenerate = DateTime.UtcNow;

    private PlayerVitals? _vitals;

    /// <summary>
    /// The fraction of a second which elapsed since the last regeneration, but wasn't subtracted from
    /// <see cref="Character.StateRemainingSeconds"/> yet, because it only counts in whole seconds.
    /// </summary>
    private double _heroStateSecondsRemainder;

    private GameMap? _currentMap;

    private IDisposable? _accountLoggingScope;

    private Account? _account;

    private GuildMemberStatus? _guildStatus;

    private GuildPositionAttributes? _guildPositionAttributes;

    /// <summary>
    /// The login name with which this player is registered at the login server, until it's released.
    /// </summary>
    private string? _loginServerRegistration;

    /// <summary>
    /// The UTC ticks of the last time the client reported that it's alive, or 0, if it didn't yet.
    /// </summary>
    private long _lastAliveReportTicks;

    private SkillHitValidator? _skillHitValidator;

    private IPetCommandManager? _petCommandManager;

    private Lazy<ComboStateMachine>? _comboStateLazy;

    /// <summary>
    /// Initializes a new instance of the <see cref="Player" /> class.
    /// </summary>di
    /// <param name="gameContext">The game context.</param>
    public Player(IGameContext gameContext)
    {
        this.GameContext = gameContext;
        this.Logger = gameContext.LoggerFactory.CreateLogger<Player>();
        this.PersistenceContext = this.GameContext.PersistenceContextProvider.CreateNewPlayerContext(gameContext.Configuration);
        this._persistence = new PlayerPersistence(this);
        this._experience = new PlayerExperience(this);
        this._movement = new PlayerMovement(this);
        this._summon = new PlayerSummon(this);
        this._storages = new PlayerStorages(this);
        this._mapTransitions = new PlayerMapTransitions(this, this._movement, this._summon);
        this._respawnCoordinator = new RespawnCoordinator(this, this._mapTransitions);
        this._combat = new PlayerCombat(this, this._summon, this._respawnCoordinator, this._mapTransitions);
        this._itemDurability = new PlayerItemDurability(this);

        this.MagicEffectList = new MagicEffectsList(this);
        this._appearanceData = new PlayerAppearanceData(this);
        this.PlayerState.StateChanged += async args =>
        {
            // The game context counts its players first, so that the plugins already see the new numbers.
            this.GameContext.OnPlayerStateChanged(this, args.PreviousState, args.CurrentStateState);
            await (this.GameContext.PlugInManager.GetPlugInPoint<IPlayerStateChangedPlugIn>()?.PlayerStateChangedAsync(this, args.PreviousState, args.CurrentStateState) ?? ValueTask.CompletedTask).ConfigureAwait(false);
        };
        this.PlayerState.StateChanges += async args => await (this.GameContext.PlugInManager.GetPlugInPoint<IPlayerStateChangingPlugIn>()?.PlayerStateChangingAsync(this, args) ?? ValueTask.CompletedTask).ConfigureAwait(false);
        this._observerToWorldViewAdapter = new ObserverToWorldViewAdapter(this, this.InfoRange);
        this._muHelperLazy = new Lazy<MuHelper.MuHelper>(() => new MuHelper.MuHelper(this));
        this.Culture = CultureInfo.CurrentCulture;
    }

    /// <summary>
    /// Occurs when the player has or got disconnected from the game.
    /// </summary>
    public event AsyncEventHandler<Player>? PlayerDisconnected;

    /// <summary>
    /// Occurs when the player entered the world with his selected character.
    /// </summary>
    public event AsyncEventHandler<Player>? PlayerEnteredWorld;

    /// <summary>
    /// Occurs when the player has been logged in, so that its <see cref="Account"/> is known.
    /// </summary>
    public event AsyncEventHandler<Player>? PlayerLoggedIn;

    /// <summary>
    /// Occurs when the player left the world with his selected character.
    /// </summary>
    public event AsyncEventHandler<Player>? PlayerLeftWorld;

    /// <summary>
    /// Occurs when the player entered the map with his selected character.
    /// </summary>
    public event EventHandler<(Player, GameMap)>? PlayerEnteredMap;

    /// <summary>
    /// Occurs when the player left the map with his selected character.
    /// </summary>
    public event EventHandler<(Player, GameMap)>? PlayerLeftMap;

    /// <summary>
    /// Occurs when the player picked up an item.
    /// </summary>
    public event AsyncEventHandler<(Player, ILocateable)>? PlayerPickedUpItem;

    /// <summary>
    /// Occurs when this instance died.
    /// </summary>
    public event EventHandler<DeathInformation>? Died;

    /// <inheritdoc />
    ILogger ILoggerOwner.Logger => this.Logger;

    /// <inheritdoc />
    public ILogger<Player> Logger { get; protected set; }

    /// <inheritdoc />
    public bool CanWalkOnSafezone => true;

    /// <inheritdoc />
    public bool IsWalking => this._movement.IsWalking;

    /// <inheritdoc />
    public TimeSpan StepDelay => this._movement.StepDelay;

    /// <inheritdoc />
    public Point WalkTarget => this._movement.WalkTarget;

    /// <summary>
    /// Gets a value indicating whether this instance is invisible to other players.
    /// </summary>
    public bool IsInvisible => this.Attributes?[Stats.IsInvisible] > 0;

    /// <inheritdoc />
    public bool IsTemplatePlayer => this.Account?.IsTemplate is true;

    /// <summary>
    /// Gets the culture setting of the player.
    /// </summary>
    public CultureInfo Culture { get; internal set; }

    /// <summary>
    /// Gets the skill hit validator.
    /// </summary>
    public SkillHitValidator SkillHitValidator => this._skillHitValidator ??= new SkillHitValidator(
        this.Logger,
        this.GameContext.PlugInManager,
        configuration: this.GameContext.FeaturePlugIns.GetPlugIn<SpeedHackDetectPlugIn>()?.Configuration);

    /// <inheritdoc/>
    public int Money
    {
        get
        {
            return this.SelectedCharacter?.Inventory?.Money ?? 0;
        }

        set
        {
            if (this.SelectedCharacter is null)
            {
                return;
            }

            this.SelectedCharacter.ThrowNotInitializedProperty(this.SelectedCharacter.Inventory is null, nameof(this.SelectedCharacter.Inventory));

            if (this.SelectedCharacter != null && this.SelectedCharacter.Inventory.Money != value)
            {
                this.SelectedCharacter.Inventory.Money = value;
                _ = this.InvokeViewPlugInAsync<IUpdateMoneyPlugIn>(p => p.UpdateMoneyAsync());
            }
        }
    }

    /// <summary>
    /// Gets the persistence context.
    /// </summary>
    public IPlayerContext PersistenceContext { get; }

    /// <inheritdoc/>
    public ushort Id { get; set; }

    /// <summary>
    /// Gets or sets a custom login result to override the default when login fails.
    /// </summary>
    public Views.Login.LoginResult? LoginResultOverride { get; set; }

    /// <summary>
    /// Gets the point in time (UTC) when the client of this player reported the last time that it's alive,
    /// e.g. by its periodic ping, while the player is in the world. It's <c>null</c>, if the client didn't report
    /// it since the player entered the world, e.g. because it doesn't support it, or because this player has no
    /// client at all.
    /// </summary>
    public DateTime? LastAliveReport => Interlocked.Read(ref this._lastAliveReportTicks) is var ticks and > 0
        ? new DateTime(ticks, DateTimeKind.Utc)
        : null;

    /// <inheritdoc cref="IPartyMember" />
    public string Name => this.SelectedCharacter?.Name ?? string.Empty;

    /// <inheritdoc/>
    public int Level => (int)(this.Attributes?[Stats.Level] ?? 0);

    /// <summary>
    /// Gets the selected character.
    /// </summary>
    public Character? SelectedCharacter => this._selectedCharacter;

    /// <summary>
    /// Gets or sets the pose of the currently selected character.
    /// </summary>
    public CharacterPose Pose
    {
        get
        {
            return this._selectedCharacter?.Pose ?? default;
        }

        set
        {
            if (this._selectedCharacter is not { } character || character.Pose == value)
            {
                return;
            }

            character.Pose = value;
            this._appearanceData.RaiseAppearanceChanged();
        }
    }

    /// <summary>
    /// Gets or sets the account.
    /// </summary>
    public Account? Account
    {
        get
        {
            return this._account;
        }
        set
        {
            if (this._account != value)
            {
                this._account = value;
                this._accountLoggingScope?.Dispose();
                if (this._account is { } account)
                {
                    this._accountLoggingScope = this.Logger.BeginScope("Account: {Name}", this._account.LoginName);
                    this.IsVaultLocked = !string.IsNullOrWhiteSpace(this._account.VaultPassword);
                    this.Culture = CultureInfo.GetCultures(CultureTypes.AllCultures)
                        .FirstOrDefault(cu => cu.TwoLetterISOLanguageName == account.LanguageIsoCode
                                              || cu.ThreeLetterISOLanguageName == account.LanguageIsoCode)
                        ?? CultureInfo.CurrentCulture;
                    this.LogInvalidVaultItems();
                }
            }
        }
    }

    /// <summary>
    /// Gets the magic effect list.
    /// </summary>
    public MagicEffectsList MagicEffectList { get; }

    /// <summary>
    /// Gets the Monster of the current opened Monster dialog.
    /// </summary>
    public NonPlayerCharacter? OpenedNpc { get; internal set; }

    /// <summary>
    /// Gets the active dialog session, if any.
    /// </summary>
    public DialogSession? DialogSession { get; internal set; }

    /// <inheritdoc/>
    public StateMachine PlayerState { get; } = new(GameLogic.PlayerState.Initial);

    /// <inheritdoc/>
    public TradeSession? TradeSession { get; set; }

    /// <inheritdoc/>
    public ITrader? TradingPartner => this.TradeSession?.GetPartner(this);

    /// <inheritdoc/>
    public int TradingMoney { get; set; }

    /// <summary>
    /// Gets or sets the duel room in which the player is currently fighting or spectating.
    /// </summary>
    public DuelRoom? DuelRoom { get; set; }

    /// <inheritdoc/>
    public GameMap? CurrentMap
    {
        get
        {
            return this._currentMap;
        }

        internal set
        {
            if (this._currentMap != value)
            {
                if (this._currentMap is { } oldMap)
                {
                    this.RaisePlayerLeftMap(oldMap);
                }

                this._currentMap = value;
                if (this.SelectedCharacter is { } selectedCharacter && value is not null)
                {
                    selectedCharacter.CurrentMap = value?.Definition;
                }

                this.GameContext.PlugInManager?.GetPlugInPoint<IAttackableMovedPlugIn>()?.AttackableMoved(this);

                if (this._currentMap is { } newMap)
                {
                    if (this.Attributes is { } attributes)
                    {
                        attributes[Stats.NearbyPartyMemberCount] = 0;
                    }

                    this.RaisePlayerEnteredMap(newMap);
                }
            }
        }
    }

    /// <inheritdoc/>
    public ISet<IWorldObserver> Observers { get; } = new HashSet<IWorldObserver>();

    /// <inheritdoc/>
    public AsyncReaderWriterLock ObserverLock { get; } = new();

    /// <inheritdoc/>
    public IPartyMember? LastPartyRequester { get; private set; }

    /// <summary>
    /// Gets or sets the last guild requester.
    /// </summary>
    public Player? LastGuildRequester { get; set; }

    /// <summary>
    /// Gets or sets the player who sent a pending alliance request to this player.
    /// </summary>
    public (Player? Player, GuildRelationshipType RelationshipType, GuildRelationshipRequestType RequestType) PendingAllianceRequest { get; set; }

    /// <summary>
    /// Gets or sets the guild war context.
    /// </summary>
    public GuildWarContext? GuildWarContext { get; set; }

    /// <summary>
    /// Gets the skill list.
    /// </summary>
    public ISkillList? SkillList { get; private set; }

    /// <inheritdoc />
    public ComboStateMachine? ComboState => this.Attributes?[Stats.IsSkillComboAvailable] > 0 ? this._comboStateLazy?.Value : null;

    /// <summary>
    /// Gets the player summon.
    /// </summary>
    public (Monster, INpcIntelligence)? Summon => this._summon.Current;

    /// <inheritdoc/>
    public GuildMemberStatus? GuildStatus
    {
        get
        {
            return this._guildStatus;
        }

        set
        {
            this._guildStatus = value;
            this._guildPositionAttributes?.SetPosition(value?.Position);
        }
    }

    /// <summary>
    /// Gets or sets the gens membership of the selected character.
    /// It's <c>null</c>, if the character never joined a gens.
    /// </summary>
    public GensMember? GensMember { get; set; }

    /// <inheritdoc/>
    public Direction Rotation { get; set; }

    /// <inheritdoc/>
    public Party? Party { get; set; }

    /// <inheritdoc/>
    public bool IsConnected => !this.PlayerState.CurrentState.IsDisconnectedOrFinished();

    /// <inheritdoc/>
    public bool IsAlive { get; set; }

    /// <inheritdoc/>
    public bool IsTeleporting { get; internal set; }

    /// <inheritdoc/>
    public DeathInformation? LastDeath { get; private set; }

    /// <inheritdoc/>
    public Point Position
    {
        get
        {
            return new(this.SelectedCharacter?.PositionX ?? 0, this.SelectedCharacter?.PositionY ?? 0);
        }

        set
        {
            if (this.Position != value && this.SelectedCharacter is { } character)
            {
                character.PositionX = value.X;
                character.PositionY = value.Y;
                this.GameContext.PlugInManager?.GetPlugInPoint<IAttackableMovedPlugIn>()?.AttackableMoved(this);
            }
        }
    }

    /// <summary>
    /// Gets or sets Position with a randomized shim.
    /// </summary>
    public Point RandomPosition
    {
        get => this._currentMap!.Terrain.GetRandomCoordinate(this.Position, 1);

        set => this.Position = this._currentMap!.Terrain.GetRandomCoordinate(value, 1);
    }

    /// <inheritdoc/>
    public uint MaximumHealth => (uint)(this.Attributes?[Stats.MaximumHealth] ?? 0);

    /// <inheritdoc/>
    public uint CurrentHealth => (uint)(this.Attributes?[Stats.CurrentHealth] ?? 0);

    /// <summary>
    /// Gets or sets a value indicating whether this player is online as a friend and shown as online in its friends friendlists.
    /// </summary>
    public bool OnlineAsFriend { get; set; } = true;

    /// <inheritdoc cref="IWorldObserver"/>
    public ICustomPlugInContainer<IViewPlugIn> ViewPlugIns => this._viewPlugIns ??= this.CreateViewPlugInContainer();

    /// <inheritdoc/>
    public IInventoryStorage? Inventory => this._storages.Inventory;

    /// <inheritdoc/>
    public IStorage? TemporaryStorage => this._storages.TemporaryStorage;

    /// <summary>
    /// Gets or sets the vault.
    /// </summary>
    public IStorage? Vault
    {
        get => this._storages.Vault;

        set => this._storages.Vault = value;
    }

    /// <summary>
    /// Gets or sets a value indicating whether the vault of the player is currently locked by a pin.
    /// </summary>
    public bool IsVaultLocked { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the cash shop is opened by the player.
    /// </summary>
    public bool IsCashShopOpen { get; set; }

    /// <summary>
    /// Gets the shop storage.
    /// </summary>
    public IShopStorage? ShopStorage => this._storages.ShopStorage;

    /// <inheritdoc/>
    public BackupItemStorage? BackupInventory
    {
        get => this._storages.BackupInventory;

        set => this._storages.BackupInventory = value;
    }

    /// <summary>
    /// Gets or sets the deserialized MU Helper player settings.
    /// </summary>
    public IMuHelperSettings? MuHelperSettings { get; set; }

    /// <summary>
    /// Gets the appearance data.
    /// </summary>
    public IAppearanceData AppearanceData => this._appearanceData;

    /// <summary>
    /// Gets the game context.
    /// </summary>
    public IGameContext GameContext { get; }

    /// <summary>
    /// Gets the expected client serial configured for the endpoint accepting this connection.
    /// </summary>
    public ReadOnlyMemory<byte> ExpectedClientSerial { get; init; }

    /// <inheritdoc/>
    public IList<Bucket<ILocateable>> ObservingBuckets => this._observerToWorldViewAdapter.ObservingBuckets;

    /// <inheritdoc/>
    public int InfoRange => this.GameContext.Configuration.InfoRange;

    /// <inheritdoc/>
    IAttributeSystem IAttackable.Attributes => this.Attributes!;

    /// <inheritdoc/>
    IAttributeSystem IAttacker.Attributes => this.Attributes!;

    /// <summary>
    /// Gets the attribute system.
    /// </summary>
    public ItemAwareAttributeSystem? Attributes { get; private set; }

    /// <inheritdoc/>
    public Bucket<ILocateable>? NewBucket { get; set; }

    /// <inheritdoc/>
    public Bucket<ILocateable>? OldBucket { get; set; }

    /// <summary>
    /// Gets or sets the mini-game, which the player has currently entered.
    /// </summary>
    public MiniGameContext? CurrentMiniGame { get; set; }

    /// <summary>
    /// Gets the size of the inventory of the current player.
    /// </summary>
    public byte InventorySize
    {
        get
        {
            if (this.SelectedCharacter is not { } selectedCharacter)
            {
                return 0;
            }

            return (byte)InventoryConstants.GetInventorySize(selectedCharacter.InventoryExtensions);
        }
    }

    /// <summary>
    /// Gets the pet command manager.
    /// </summary>
    public IPetCommandManager? PetCommandManager
    {
        get
        {
            if (this._petCommandManager is null
                && this.Inventory?.GetItem(InventoryConstants.RightHandSlot) is { } pet && pet.IsTrainablePet())
            {
                // Since the Raven is currently the only pet that can attack, we directly use it.
                // However, in the future we might use a factory as a strategy plugin here which creates the command manager
                // depending on the actual pet.
                this._petCommandManager = new RavenCommandManager(this, pet);
            }

            return this._petCommandManager;
        }
    }

    /// <summary>
    /// Gets the last attacked target.
    /// </summary>
    public WeakReference<IAttackable?> LastAttackedTarget { get; } = new(null);

    /// <summary>
    /// Gets or sets the last requested player store.
    /// </summary>
    public WeakReference<Player>? LastRequestedPlayerStore { get; set; }

    /// <summary>
    /// Gets or sets the cancellation token source for the targeted skills with channeling.
    /// </summary>
    public SkillCancellationTokenSource? SkillCancelTokenSource { get; set; }

    /// <summary>
    /// Gets the mu helper.
    /// </summary>
    public MuHelper.MuHelper MuHelper => this._muHelperLazy.Value;

    /// <summary>
    /// Gets or sets the cooldown timestamp until no further potion can be consumed.
    /// </summary>
    public DateTime PotionCooldownUntil { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Gets or sets the timestamp of when the shield hiatus was last accrued.
    /// </summary>
    public DateTime LastShieldRecoveryHiatusAccrual { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Gets the vitals of the character which is in the game, i.e. its current values.
    /// </summary>
    internal PlayerVitals Vitals => this._vitals ?? throw this.NotInGameException();

    /// <summary>
    /// Gets the active pending party invitation, if any.
    /// </summary>
    internal PartyInvitation? PendingPartyInvitation { get; private set; }

    /// <summary>
    /// Gets a value indicating whether a death, respawn, or forced placement already owns this life
    /// and is closing or blocking new interactions. A player without vitals is blocked too, because
    /// it is not in the game and must not start an interaction.
    /// </summary>
    internal bool IsInteractionBlocked => this._vitals is not { } vitals
        || this._respawnCoordinator.IsForcedPlacementInProgress
        || vitals.IsDeathOwned
        || !this.IsAlive;

    /// <summary>
    /// Gets the phase of the current life, as owned by the respawn coordinator.
    /// </summary>
    internal LifeState CurrentLifeState => this._respawnCoordinator.CurrentLifeState;

    /// <summary>
    /// Gets a value indicating whether opening the player store after entering the game is supported by this instance.
    /// </summary>
    protected virtual bool IsPlayerStoreOpeningAfterEnterSupported => true;

    /// <summary>
    /// Sets the account of the player after a successful login and notifies the subscribers
    /// of <see cref="PlayerLoggedIn"/>.
    /// </summary>
    /// <param name="account">The account of the player.</param>
    /// <returns>The async task.</returns>
    public async ValueTask SetAccountAsync(Account account)
    {
        this.Account = account;
        await this.PlayerLoggedIn.SafeInvokeAsync(this).ConfigureAwait(false);
    }

    /// <summary>
    /// Remembers that the client of this player reported that it's alive, if the player is in the world.
    /// </summary>
    /// <remarks>
    /// Outside of the world, it's not remembered, because not every client reports it there. E.g. the web client
    /// only sends its ping while a character is in the world - a player which waits at the character selection
    /// would otherwise be considered as lost.
    /// </remarks>
    public void ReportAlive()
    {
        if (this.SelectedCharacter is null)
        {
            return;
        }

        Interlocked.Exchange(ref this._lastAliveReportTicks, DateTime.UtcNow.Ticks);
    }

    /// <summary>
    /// Remembers that the login server accepted the login of this player with the specified login name.
    /// </summary>
    /// <remarks>
    /// It's remembered right when the login server accepted it, before the account is assigned, so that
    /// the registration is released at the login server even when the player disconnects in between.
    /// Otherwise, the account would stay registered as connected, and every further login would be rejected.
    /// </remarks>
    /// <param name="loginName">The login name.</param>
    public void SetLoginServerRegistration(string loginName)
    {
        Volatile.Write(ref this._loginServerRegistration, loginName);
    }

    /// <summary>
    /// Releases the registration of this player at the login server. The returned login name has to be logged off there.
    /// </summary>
    /// <returns>The login name with which this player was registered at the login server, or <c>null</c>, if it isn't registered (anymore).
    /// Each registration is returned only once, so it's logged off only once.</returns>
    public string? ReleaseLoginServerRegistration()
    {
        return Interlocked.Exchange(ref this._loginServerRegistration, null);
    }

    /// <summary>
    /// Sets the selected character.
    /// </summary>
    /// <param name="character">The character.</param>
    public async ValueTask SetSelectedCharacterAsync(Character? character)
    {
        if (this._selectedCharacter == character)
        {
            return;
        }

        if (character is null)
        {
            if (this._muHelperLazy.IsValueCreated)
            {
                await this._muHelperLazy.Value.StopAsync().ConfigureAwait(false);
            }

            this.RemovePetCommandManager();
            this.LastAttackedTarget.SetTarget(null);
            this._comboStateLazy = null;

            this._appearanceData.RaiseAppearanceChanged();

            await this.PlayerLeftWorld.SafeInvokeAsync(this).ConfigureAwait(false);

            this.ReleaseSkillList();

            // A spectator leaving the world must not cancel the duel it was watching.
            if (this.DuelRoom is { State: DuelState.DuelStarted } duelRoom && duelRoom.IsDuelist(this))
            {
                await duelRoom.CancelDuelAsync().ConfigureAwait(false);
                if (!duelRoom.IsInCurrentMap
                    && this.GameContext.Configuration.DuelConfiguration?.Exit is { } exit)
                {
                    // Without this, the player would log in at the duel arena again.
                    // A duel in the current map took place where the player wants to stay.
                    await this._mapTransitions.PlaceAtGateAsync(exit).ConfigureAwait(false);
                }
            }

            this.DuelRoom = null;

            // A request to this player can't be answered anymore once the character left the world.
            this.PendingAllianceRequest = default;

            this._selectedCharacter = null;
        }
        else
        {
            this._selectedCharacter = character;
            if (this._account is { } enteredAccount)
            {
                enteredAccount.LastSeenDate = DateTime.UtcNow;
            }

            await this.OnPlayerEnteredWorldAsync().ConfigureAwait(false);
            await this.PlayerEnteredWorld.SafeInvokeAsync(this).ConfigureAwait(false);

            this._appearanceData.RaiseAppearanceChanged();
        }
    }

    /// <summary>
    /// Will be called when an item has been picked up by a player.
    /// </summary>
    /// <param name="item">The item that the player has picked up.</param>
    public async ValueTask OnPickedUpItemAsync(ILocateable item)
    {
        if (this.PlayerPickedUpItem is { } eventHandler)
        {
            await eventHandler((this, item)).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public ValueTask KillInstantlyAsync() => this._combat.KillInstantlyAsync();

    /// <inheritdoc/>
    public ValueTask<HitInfo?> AttackByAsync(IAttacker attacker, SkillEntry? skill, bool isCombo, double damageFactor = 1.0, bool? isFinalStreakHit = null)
        => this._combat.AttackByAsync(attacker, skill, isCombo, damageFactor, isFinalStreakHit);

    /// <inheritdoc/>
    public ValueTask ApplyPoisonDamageAsync(IAttacker initialAttacker, uint damage)
        => this._combat.ApplyPoisonDamageAsync(initialAttacker, damage);

    /// <inheritdoc/>
    public ValueTask ApplyDamageAsync(IAttacker attacker, uint damage, DamageAttributes damageAttributes = DamageAttributes.Undefined)
        => this._combat.ApplyDamageAsync(attacker, damage, damageAttributes);

    /// <summary>
    /// Teleports this player to the specified target with the specified skill animation.
    /// </summary>
    /// <param name="target">The target.</param>
    /// <param name="teleportSkill">The teleport skill.</param>
    public Task TeleportAsync(Point target, Skill teleportSkill) => this._mapTransitions.TeleportAsync(target, teleportSkill);

    /// <summary>
    /// Teleports this player to the specified target map and point.
    /// </summary>
    /// <param name="targetMap">The target map for teleportation.</param>
    /// <param name="targetPoint">The target coordinate in the target map.</param>
    public Task TeleportToMapAsync(GameMap targetMap, Point targetPoint) => this._mapTransitions.TeleportToMapAsync(targetMap, targetPoint);

    /// <summary>
    /// Is called after the player killed a <see cref="Monster"/>.
    /// Adds recovered mana and health to the player attributes.
    /// </summary>
    public ValueTask AfterKilledMonsterAsync() => this._combat.AfterKilledMonsterAsync();

    /// <summary>
    /// Resets the appearance cache.
    /// </summary>
    public void OnAppearanceChanged() => this._appearanceData.RaiseAppearanceChanged();

    /// <summary>
    /// Moves the player to the specified gate.
    /// </summary>
    /// <param name="gate">The gate to which the player should be moved.</param>
    public ValueTask WarpToAsync(ExitGate gate) => this._mapTransitions.WarpToAsync(gate);

    /// <summary>
    /// Moves the player to the safe zone.
    /// </summary>
    public ValueTask WarpToSafezoneAsync() => this._mapTransitions.WarpToSafezoneAsync();

    /// <summary>
    /// Respawns the player to the specified gate.
    /// </summary>
    /// <param name="gate">The gate at which the player should be respawned.</param>
    /// <returns><c>true</c> if the player was placed at the gate; otherwise, <c>false</c>.</returns>
    public virtual async ValueTask<bool> RespawnAtAsync(ExitGate gate)
    {
        if (this._vitals is { IsDeathOwned: true })
        {
            // A dead player which is moved by a feature like Castle Siege still has to start its next
            // life. A plain placement would clear the pending respawn token without reviving it.
            // Only a completed respawn means that the player is at the requested gate; a deferred
            // attempt is retried with the same gate by the coordinator.
            return await this._respawnCoordinator
                .RespawnAfterDeathAsync(gate)
                .ConfigureAwait(false) == RespawnResult.Completed;
        }

        return await this._mapTransitions.RespawnAtAsync(gate).ConfigureAwait(false);
    }

    /// <summary>
    /// Signals that the game client of the player is ready after a map change (data has been loaded etc.).
    /// In this event, the player enters the game map on the server side and interacts with the other objects.
    /// </summary>
    /// <remarks>
    /// This method is called after the client sent us the F3 12 packet, or after
    /// the player entered the game.
    /// </remarks>
    public ValueTask ClientReadyAfterMapChangeAsync() => this._mapTransitions.ClientReadyAfterMapChangeAsync();

    /// <summary>
    /// Adds experience points after killing the target object.
    /// </summary>
    /// <param name="killedObject">The killed object.</param>
    /// <returns>The gained experience.</returns>
    public ValueTask<int> AddExpAfterKillAsync(IAttackable killedObject) => this._experience.AddAfterKillAsync(killedObject);

    /// <summary>
    /// Calculates the amount of experience gained after a kill, without applying it to the character.
    /// </summary>
    /// <param name="killedObject">The killed monster.</param>
    /// <returns>The calculated experience amount.</returns>
    public ValueTask<int> CalculateExpAfterKillAsync(IAttackable killedObject) => this._experience.CalculateAfterKillAsync(killedObject);

    /// <summary>
    /// Adds the master experience to the current character.
    /// </summary>
    /// <param name="experience">The experience that should be added.</param>
    /// <param name="killedObject">The killed object that caused the experience gain.</param>
    public ValueTask AddMasterExperienceAsync(int experience, IAttackable? killedObject) => this._experience.AddMasterExperienceAsync(experience, killedObject);

    /// <summary>
    /// Adds the experience to the current character.
    /// </summary>
    /// <param name="experience">The experience that should be added.</param>
    /// <param name="killedObject">The killed object that caused the experience gain.</param>
    public ValueTask AddExperienceAsync(int experience, IAttackable? killedObject) => this._experience.AddExperienceAsync(experience, killedObject);

    /// <summary>
    /// Moves the player to the specified coordinate.
    /// </summary>
    /// <param name="target">The target.</param>
    public ValueTask MoveAsync(Point target) => this._movement.MoveAsync(target);

    /// <summary>
    /// Walks to the specified target coordinates using the specified steps.
    /// </summary>
    /// <param name="target">The target.</param>
    /// <param name="steps">The steps.</param>
    public ValueTask WalkToAsync(Point target, Memory<WalkingStep> steps) => this._movement.WalkToAsync(target, steps);

    /// <inheritdoc />
    public ValueTask<int> GetDirectionsAsync(Memory<Direction> directions) => this._movement.GetDirectionsAsync(directions);

    /// <inheritdoc />
    public ValueTask<int> GetStepsAsync(Memory<WalkingStep> steps) => this._movement.GetStepsAsync(steps);

    /// <inheritdoc />
    public ValueTask StopWalkingAsync() => this._movement.StopWalkingAsync();

    /// <summary>
    /// Ends a running walk early, at the position the game client reports it stopped at.
    /// </summary>
    /// <param name="stopPoint">The position the client reports it stopped the walk at.</param>
    public ValueTask StopWalkAtAsync(Point stopPoint) => this._movement.StopWalkAtAsync(stopPoint);

    /// <summary>
    /// Regenerates the attributes specified in <see cref="Stats.IntervalRegenerationAttributes"/>.
    /// </summary>
    public async Task RegenerateAsync()
    {
        try
        {
            if (this.Attributes is not { } attributes || !this.TryGetVitals(out _))
            {
                return;
            }

            var now = DateTime.UtcNow;
            foreach (var r in Stats.IntervalRegenerationAttributes)
            {
                if ((r.EnablerAttribute is { } enabler && attributes[enabler] < 1)
                    || (r.HiatusAttribute is { } hiatus && attributes[hiatus] < r.HiatusThreshold))
                {
                    continue;
                }

                var factor = 0f;
                var interval = r.Interval;
                if (attributes[Stats.IsResting] > 0)
                {
                    interval = r.IntervalResting;

                    if (r.CurrentAttribute == Stats.CurrentMana)
                    {
                        // Mana recovery while resting is on top of regular recovery
                        factor += (float)((now - this._lastRegenerate) / r.Interval);
                    }
                }

                factor += (float)((now - this._lastRegenerate) / interval);

                await this.RestoreAsync(
                    r.CurrentAttribute,
                    ((attributes[r.MaximumAttribute] * attributes[r.RegenerationMultiplier]) + attributes[r.AbsoluteAttribute]) * factor).ConfigureAwait(false);

                // this.Logger.LogDebug($"Regenerated {r.CurrentAttribute} with elapsed time {now - this._lastRegenerate} and factor {factor}");
            }

            await this.RegenerateHeroStateAsync().ConfigureAwait(false);
        }
        catch (InvalidOperationException)
        {
            // May happen after a character disconnected in the meantime.
        }
        catch (Exception ex)
        {
            this.Logger.LogError(ex, "Unexpected error when regenerating.");
        }
        finally
        {
            this._lastRegenerate = DateTime.UtcNow;
        }
    }

    /// <summary>
    /// Disconnects the player from the game. Remote connections will be closed and data will be saved.
    /// </summary>
    public async ValueTask DisconnectAsync()
    {
        await this.CloseTradeIfNeededAsync().ConfigureAwait(false);
        if (await this.PlayerState.TryAdvanceToAsync(GameLogic.PlayerState.Disconnected).ConfigureAwait(false))
        {
            try
            {
                try
                {
                    await this.InternalDisconnectAsync().ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    // The subscribers below are what take the player out of the game context's player
                    // list - and, for a remote player, dispose it. A teardown which throws half way
                    // must not skip them: the state machine has already left the state this method
                    // needs to advance from, so no later call can raise the event again. The player
                    // would stay in the list, counting towards the server's maximum player count and
                    // keeping its whole object graph alive, until the process restarts.
                    this.Logger.LogError(ex, "Error while disconnecting player {Player}; continuing the teardown.", this);

                    // Saving is the LAST step of the regular teardown (see RemoveFromGameAsync), so
                    // the throw above may well have skipped it. Without a save, continuing would turn
                    // the failure into silent data loss: the caller sees a successful logout, disposes
                    // this instance, and the next session loads the character from the database -
                    // rolled back to its last periodic save.
                    try
                    {
                        await this.SaveProgressAsync().ConfigureAwait(false);
                    }
                    catch (Exception saveException)
                    {
                        this.Logger.LogError(saveException, "Couldn't save the progress of player {Player} after its teardown failed.", this);
                    }
                }

                if (this.PlayerDisconnected is { } disconnectedEventHandler)
                {
                    this.PlayerDisconnected = null;

                    // One by one instead of awaiting the multicast delegate: invoking a multicast
                    // ValueTask delegate awaits only the LAST subscriber's task, so the earlier ones
                    // (the removal from the game context's player list) would run unobserved and
                    // possibly still be in flight while the last one (which disposes a remote player)
                    // executes. Isolating each subscriber also keeps one failing handler from skipping
                    // the others - the handler list is already dropped, so nothing could re-run them.
                    foreach (var subscriber in disconnectedEventHandler.GetInvocationList())
                    {
                        try
                        {
                            await ((AsyncEventHandler<Player>)subscriber)(this).ConfigureAwait(false);
                        }
                        catch (Exception ex)
                        {
                            this.Logger.LogError(ex, "A PlayerDisconnected subscriber of player {Player} failed.", this);
                        }
                    }
                }
            }
            finally
            {
                await this.PlayerState.TryAdvanceToAsync(GameLogic.PlayerState.Finished).ConfigureAwait(false);
            }
        }
    }

    /// <inheritdoc/>
    public async ValueTask AddObserverAsync(IWorldObserver observer)
    {
        if (this.IsInvisible && observer != this)
        {
            return;
        }

        using var l = await this.ObserverLock.WriterLockAsync().ConfigureAwait(false);
        this.Observers.Add(observer);
        if (this.Party is not null
            && observer is Player observingPlayer
            && observingPlayer.Party == this.Party
            && observingPlayer.Attributes is { } attributes)
        {
            attributes[Stats.NearbyPartyMemberCount]++;
        }
    }

    /// <inheritdoc/>
    public async ValueTask RemoveObserverAsync(IWorldObserver observer)
    {
        using var l = await this.ObserverLock.WriterLockAsync().ConfigureAwait(false);
        this.Observers.Remove(observer);
        if (this.Party is not null
            && observer is Player observingPlayer
            && observingPlayer.Party == this.Party
            && observingPlayer.Attributes is { } attributes)
        {
            attributes[Stats.NearbyPartyMemberCount]--;
        }
    }

    /// <inheritdoc/>
    public ValueTask LocateableAddedAsync(ILocateable item)
    {
        return this._observerToWorldViewAdapter.LocateableAddedAsync(item);
    }

    /// <inheritdoc/>
    public ValueTask LocateableRemovedAsync(ILocateable item)
    {
        return this._observerToWorldViewAdapter.LocateableRemovedAsync(item);
    }

    /// <inheritdoc/>
    public ValueTask LocateablesOutOfScopeAsync(IEnumerable<ILocateable> oldObjects)
    {
        return this._observerToWorldViewAdapter.LocateablesOutOfScopeAsync(oldObjects);
    }

    /// <inheritdoc/>
    public ValueTask NewLocateablesInScopeAsync(IEnumerable<ILocateable> newObjects)
    {
        return this._observerToWorldViewAdapter.NewLocateablesInScopeAsync(newObjects);
    }

    /// <summary>
    /// Determines whether the player complies with the <see cref="Skill.Requirements"/> of a skill, so that it can use it.
    /// </summary>
    /// <param name="skill">The skill.</param>
    /// <returns><c>true</c>, if the player complies with the requirements; Otherwise, <c>false</c>.</returns>
    public bool CompliesRequirements(Skill skill)
    {
        return !skill.Requirements
            .Where(r => r.Target is AttributeRequirementTarget.Usage or AttributeRequirementTarget.Both)
            .Any(r => r.MinimumValue > this.Attributes![r.Attribute]);
    }

    /// <summary>
    /// Determines whether the player complies with the requirements to learn the specified skill.
    /// </summary>
    /// <param name="skill">The skill.</param>
    /// <returns><c>true</c>, if the player complies with the learning requirements; Otherwise, <c>false</c>.</returns>
    public bool CompliesRequirementsForLearning(Skill skill)
    {
        return !skill.Requirements
            .Where(r => r.Target is AttributeRequirementTarget.Learning or AttributeRequirementTarget.Both)
            .Any(r => r.MinimumValue > this.Attributes![r.Attribute]);
    }

    /// <summary>
    /// Tries to consume the <see cref="Skill.ConsumeRequirements"/> of a skill.
    /// </summary>
    /// <param name="skillEntry">The skill entry of the skill which should get performed.</param>
    /// <returns>
    ///     <c>True</c>, if the <see cref="Skill.ConsumeRequirements"/> and <see cref="Skill.Requirements"/>
    ///     are being met, and the <see cref="Skill.ConsumeRequirements"/> have been consumed; Otherwise, <c>false</c>.
    /// </returns>
    public async ValueTask<bool> TryConsumeForSkillAsync(SkillEntry skillEntry)
    {
        if (skillEntry.Skill is not { } skill)
        {
            return false;
        }

        if (!this.CompliesRequirements(skill))
        {
            return false;
        }

        if (skill.ConsumeRequirements.Any(r => this.GetRequiredValue(r, skillEntry) > this.Attributes![r.Attribute]))
        {
            return false;
        }

        foreach (var requirement in skill.ConsumeRequirements)
        {
            this.Attributes![requirement.Attribute] -= this.GetRequiredValue(requirement, skillEntry);
        }

        return true;
    }

    /// <summary>
    /// Creates a summoned monster for the player.
    /// </summary>
    /// <param name="definition">The definition.</param>
    /// <exception cref="InvalidOperationException">Can't add the player summon for a player which isn't spawned yet.</exception>
    public ValueTask CreateSummonedMonsterAsync(MonsterDefinition definition) => this._summon.CreateAsync(definition);

    /// <summary>
    /// Notifies the player object that the summoned monster died.
    /// </summary>
    public void SummonDied() => this._summon.OnDied();

    /// <summary>
    /// Removes the player summon.
    /// </summary>
    public ValueTask RemoveSummonAsync() => this._summon.RemoveAsync();

    /// <summary>
    /// Removes the pet command manager.
    /// </summary>
    public void RemovePetCommandManager()
    {
        this._petCommandManager?.Dispose();
        this._petCommandManager = null;
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        string accountName = string.Empty;
        string characterName = string.Empty;
        if (this.Account != null)
        {
            accountName = this.Account.LoginName;
            if (this._selectedCharacter != null)
            {
                characterName = this._selectedCharacter.Name;
            }
        }

        return $"Account: [{accountName}], Character:[{characterName}]";
    }

    /// <summary>
    /// Resets the pet behavior.
    /// </summary>
    public async ValueTask ResetPetBehaviorAsync()
    {
        if (this.PetCommandManager is { } petCommandManager)
        {
            await petCommandManager.SetBehaviourAsync(PetBehaviour.Idle, null).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Decreases the dark raven durability after it has attacked.
    /// </summary>
    /// <remarks>
    /// A raven's durability only decreases after it attacks, or if it's the target of a fenrir skill effect.
    /// In other words, it's more like a weapon than a pet.
    /// </remarks>
    /// <param name="damage">The damage dealt.</param>
    public ValueTask DecreaseRavenDurabilityAfterHitAsync(float damage) => this._itemDurability.DecreaseRavenDurabilityAfterHitAsync(damage);

    /// <summary>
    /// Decreases an item's durability and raises the <see cref="InventoryStorage.EquippedItemsChanged"/> event, if justified.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="decrement">The decrement.</param>
    public ValueTask DecreaseItemDurabilityAsync(Item item, double decrement) => this._itemDurability.DecreaseItemDurabilityAsync(item, decrement);

    /// <summary>
    /// Clears <see cref="OpenedNpc"/> and ends any active <see cref="DialogSession"/>.
    /// </summary>
    public void ClearOpenedNpc()
    {
        var npc = this.OpenedNpc;
        this.DialogSession?.TryEnd();
        this.DialogSession = null;
        this.OpenedNpc = null;
        this.Vault = null;

        if (npc?.Definition.ItemCraftings?.Count > 0)
        {
            // The backup only guards an open crafting dialog. Kept beyond, a disconnect would roll the
            // inventory back to the moment the dialog was opened.
            this.BackupInventory = null;
        }
    }

    /// <summary>
    /// Returns the items which are still in the temporary storage (the tray of a crafting NPC)
    /// to the inventory and tells the client about it. Without the update, the client keeps
    /// showing neither the tray nor the inventory slots until the next login.
    /// </summary>
    public async ValueTask ReturnTemporaryStorageItemsAsync()
    {
        if (await this.TryReturnTemporaryStorageItemsAsync().ConfigureAwait(false))
        {
            await this.InvokeViewPlugInAsync<IUpdateInventoryListPlugIn>(p => p.UpdateInventoryListAsync()).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Removes the player from the game and saves its state.
    /// </summary>
    public async ValueTask RemoveFromGameAsync()
    {
        if (this.Party is { } party)
        {
            // Only reserve the slot for a reconnection when the auto-rejoin feature is enabled.
            if (this.GameContext.PlugInManager.IsPlugInActive(typeof(PartyAutoRejoinPlugIn)))
            {
                await party.LeaveTemporarilyAsync(this).ConfigureAwait(false);
            }
            else
            {
                await party.KickMySelfAsync(this).ConfigureAwait(false);
            }
        }

        await this.HandleMoveToNextSafezoneAsync().ConfigureAwait(false);

        await this._mapTransitions.RemoveFromCurrentMapAsync().ConfigureAwait(false);

        // The player always observes itself, so leaving the map doesn't remove it from its own
        // observed objects. Without clearing them, entering the world again (e.g. after going back
        // to the character selection) wouldn't show the player to itself as a new player in scope.
        await this._observerToWorldViewAdapter.ClearObservingObjectsListAsync().ConfigureAwait(false);

        await this._storages.RestoreTemporaryStorageItemsAsync().ConfigureAwait(false);

        // A trade can't continue without this character; cancel it for the partner and restore its
        // items. This happens after the storage restore above, so an in-progress trade still counts
        // as one while its backup is restored.
        await this.CloseTradeIfNeededAsync().ConfigureAwait(false);

        this.ClearOpenedNpc();
        this.ClearPartyInvitation();

        await this.SetSelectedCharacterAsync(null).ConfigureAwait(false);

        // The client may stop to report that it's alive when it leaves the world, see ReportAlive.
        Interlocked.Exchange(ref this._lastAliveReportTicks, 0);

        await this.MagicEffectList.ClearAllEffectsAsync().ConfigureAwait(false);

        if (this._account is { } leavingAccount)
        {
            leavingAccount.LastSeenDate = DateTime.UtcNow;
        }

        try
        {
            await this.SaveProgressAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            this.Logger.LogError(ex, "Couldn't save when leaving the game. Player: {player}", this);
        }
    }

    /// <summary>
    /// Saves the progress of the player.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Success of the save operation.</returns>
    public ValueTask<bool> SaveProgressAsync(CancellationToken cancellationToken = default)
        => this._persistence.SaveProgressAsync(cancellationToken);

    /// <summary>
    /// Runs the given operation while holding this player's persistence lock, so that context
    /// mutations and progress saves for the player never run concurrently.
    /// See <see cref="PlayerPersistence"/> for the rationale and the lock ordering invariant.
    /// </summary>
    /// <typeparam name="T">The result type of the operation.</typeparam>
    /// <param name="operation">The operation to run exclusively.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The result of the operation.</returns>
    public ValueTask<T> RunPersistenceExclusiveAsync<T>(Func<ValueTask<T>> operation, CancellationToken cancellationToken = default)
        => this._persistence.RunExclusiveAsync(operation, cancellationToken);

    /// <summary>
    /// Runs the given operation while holding this player's persistence lock.
    /// See <see cref="PlayerPersistence"/> for the rationale.
    /// </summary>
    /// <param name="operation">The operation to run exclusively.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A value task which completes when the operation completed.</returns>
    public ValueTask RunPersistenceExclusiveAsync(Func<ValueTask> operation, CancellationToken cancellationToken = default)
        => this._persistence.RunExclusiveAsync(operation, cancellationToken);

    /// <summary>
    /// Applies a class change of the selected character, which happened while it's in the game (quest
    /// evolution), to the running attribute system. The system is built with the class of the moment of
    /// entering the game, so without this a fresh master class would have no Master Level stat and no
    /// master points per level up until the next login: the master level-ups would be lost silently.
    /// Only the stat attributes and the base values are applied; the attribute combinations of the new
    /// class follow with the next login.
    /// </summary>
    /// <param name="previousClass">The character class before the change.</param>
    public void ApplyCharacterClassChange(CharacterClass previousClass)
    {
        if (this.SelectedCharacter is not { CharacterClass: { } newClass } character
            || this.Attributes is not { } attributes
            || ReferenceEquals(previousClass, newClass))
        {
            return;
        }

        this.AddMissingStatAttributes();
        foreach (var statAttribute in character.Attributes)
        {
            attributes.TryAddStatAttribute(statAttribute);
        }

        foreach (var oldValue in previousClass.BaseAttributeValues
                     .Where(o => !newClass.BaseAttributeValues.Any(n => n.Definition == o.Definition && n.Value == o.Value))
                     .ToList())
        {
            attributes.RemoveElement(oldValue, oldValue.Definition);
        }

        foreach (var newValue in newClass.BaseAttributeValues
                     .Where(n => !previousClass.BaseAttributeValues.Any(o => o.Definition == n.Definition && o.Value == n.Value))
                     .ToList())
        {
            attributes.AddElement(newValue, newValue.Definition);
        }

        this.Logger.LogInformation(
            "Character {Name} changed class in the game from {Previous} to {New}; master level {MasterLevel}, master points per level up {Points}.",
            character.Name,
            previousClass.Name,
            newClass.Name,
            attributes[Stats.MasterLevel],
            attributes[Stats.MasterPointsPerLevelUp]);
    }

    /// <summary>
    /// Gets the vitals of the character, if it is still in the game.
    /// </summary>
    /// <remarks>
    /// The attribute system and the vitals are released together when the character leaves the game.
    /// A delayed continuation, e.g. the remaining steps of a potion, can outlive that release, so it
    /// must not read <see cref="Attributes"/> alone to decide whether the vitals are still usable.
    /// </remarks>
    /// <param name="vitals">The vitals, if the character is still in the game.</param>
    /// <returns><c>true</c>, if the character is still in the game; otherwise, <c>false</c>.</returns>
    internal bool TryGetVitals([NotNullWhen(true)] out PlayerVitals? vitals)
    {
        vitals = this._vitals;
        return vitals is not null;
    }

    /// <summary>
    /// Gets the vitals and the attributes of this player, if it is still in the game. Both are released
    /// together, so a single check is enough.
    /// </summary>
    /// <param name="vitals">The vitals, if the character is still in the game.</param>
    /// <param name="attributes">The attributes, if the character is still in the game.</param>
    /// <returns><c>true</c>, if the character is still in the game; otherwise, <c>false</c>.</returns>
    internal bool TryGetInGame([NotNullWhen(true)] out PlayerVitals? vitals, [NotNullWhen(true)] out IAttributeSystem? attributes)
    {
        vitals = this._vitals;
        attributes = this.Attributes;
        return vitals is not null && attributes is not null;
    }

    /// <summary>
    /// Opens a new <see cref="DialogSession"/> for the specified NPC, ending any previous session.
    /// </summary>
    /// <param name="npc">The NPC.</param>
    /// <param name="expectedState">The player state expected while the dialog is open.</param>
    /// <returns>The newly created <see cref="DialogSession"/>.</returns>
    internal DialogSession BeginDialog(NonPlayerCharacter npc, State expectedState)
    {
        this.DialogSession?.TryEnd();
        var session = new DialogSession(this, npc, expectedState);
        this.DialogSession = session;
        this.OpenedNpc = npc;
        this.RegisterInteractionParticipant(session);
        return session;
    }

    /// <summary>
    /// Starts a new <see cref="PartyInvitation"/> from the specified requester, ending any previous invitation.
    /// </summary>
    /// <param name="requester">The inviting player.</param>
    /// <returns>The newly created <see cref="PartyInvitation"/>.</returns>
    internal PartyInvitation BeginPartyInvitation(Player requester)
    {
        this.PendingPartyInvitation?.TryEnd();
        var invitation = new PartyInvitation(this, requester);
        this.PendingPartyInvitation = invitation;
        this.LastPartyRequester = requester;
        this.RegisterInteractionParticipant(invitation);
        requester.RegisterInteractionParticipant(invitation);
        return invitation;
    }

    /// <summary>
    /// Clears <see cref="LastPartyRequester"/> and ends any active <see cref="PendingPartyInvitation"/>.
    /// </summary>
    internal void ClearPartyInvitation()
    {
        this.PendingPartyInvitation?.TryEnd();
        this.PendingPartyInvitation = null;
        this.LastPartyRequester = null;
    }

    /// <summary>
    /// Returns the items which are still in the temporary storage (the tray of a crafting NPC)
    /// to the inventory without notifying the client.
    /// </summary>
    /// <returns><c>true</c>, if items have been moved; <c>false</c> otherwise.</returns>
    internal ValueTask<bool> TryReturnTemporaryStorageItemsAsync() => this._storages.TryReturnTemporaryStorageItemsAsync();

    /// <summary>
    /// Applies the health which this player pays for a hit it dealt, e.g. a skill's toll, and lets it
    /// die when the cost took the last health.
    /// </summary>
    /// <param name="amount">The health which the player pays.</param>
    internal ValueTask ApplyHealthTollAsync(float amount) => this._combat.ApplyHealthTollAsync(amount);

    /// <summary>
    /// Restores the specified current value by the amount, publishing the change. A no-op when the
    /// vitals are no longer available.
    /// </summary>
    /// <param name="currentAttribute">The current value, e.g. <see cref="Stats.CurrentHealth"/>.</param>
    /// <param name="amount">The amount to add.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    internal ValueTask RestoreAsync(AttributeDefinition currentAttribute, double amount)
        => this.ApplyVitalsAsync(vitals => vitals.Restore(currentAttribute, amount));

    /// <summary>
    /// Restores the specified current value by the amount, limited to whole points, publishing the
    /// change. A no-op when the vitals are no longer available.
    /// </summary>
    /// <param name="currentAttribute">The current value, e.g. <see cref="Stats.CurrentHealth"/>.</param>
    /// <param name="amount">The amount to add.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    internal ValueTask RestoreWholePointsAsync(AttributeDefinition currentAttribute, double amount)
        => this.ApplyVitalsAsync(vitals => vitals.RestoreWholePoints(currentAttribute, amount));

    /// <summary>
    /// Scales the specified current value by the factor, publishing the change. A no-op when the
    /// vitals are no longer available.
    /// </summary>
    /// <param name="currentAttribute">The current value, e.g. <see cref="Stats.CurrentHealth"/>.</param>
    /// <param name="factor">The factor to apply.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    internal ValueTask ScaleAsync(AttributeDefinition currentAttribute, float factor)
        => this.ApplyVitalsAsync(vitals => vitals.Scale(currentAttribute, factor));

    /// <summary>
    /// Reduces the specified current value by the amount, publishing the change. A no-op when the
    /// vitals are no longer available.
    /// </summary>
    /// <param name="currentAttribute">The current value, e.g. <see cref="Stats.CurrentMana"/>.</param>
    /// <param name="amount">The amount to subtract.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    internal ValueTask ReduceAsync(AttributeDefinition currentAttribute, double amount)
        => this.ApplyVitalsAsync(vitals => vitals.Reduce(currentAttribute, amount));

    /// <summary>
    /// Sets the current values of the regeneration attributes to their maximum values and publishes the changes.
    /// </summary>
    /// <returns>A task representing the asynchronous operation.</returns>
    internal ValueTask SetReclaimableAttributesToMaximumAsync()
    {
        if (!this.TryGetVitals(out var vitals))
        {
            return ValueTask.CompletedTask;
        }

        if (vitals.IsDeathOwned)
        {
            // Setting the values to their maximums would make the character look alive while its
            // death is still owned, so hits would be rejected and restores ignored. Refuse instead
            // of leaving that inconsistent state behind.
            this.Logger.LogDebug("Ignored setting the current values of {Player} to their maximums while its death is still owned.", this);
            return ValueTask.CompletedTask;
        }

        return this.PublishStatChangesAsync(vitals.SetToMaximums());
    }

    /// <summary>
    /// Sends the changes which were collected while the attribute notifications were deferred, one
    /// after another. A failing update is logged and doesn't stop the next one.
    /// </summary>
    /// <param name="changes">The changed attributes.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    internal ValueTask PublishStatChangesAsync(IReadOnlyList<IAttribute> changes)
    {
        return changes.Count == 0 ? ValueTask.CompletedTask : this.PublishStatChangesCoreAsync(changes);
    }

    /// <summary>
    /// Applies an operation to the vitals and publishes the attributes it changed. A no-op when the
    /// vitals are no longer available, e.g. because a delayed continuation outlived the game.
    /// </summary>
    /// <param name="operation">The operation to apply.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    internal async ValueTask ApplyVitalsAsync(Func<PlayerVitals, IReadOnlyList<IAttribute>> operation)
    {
        if (!this.TryGetVitals(out var vitals))
        {
            return;
        }

        await this.PublishStatChangesAsync(operation(vitals)).ConfigureAwait(false);
    }

    /// <summary>
    /// Sets the current map without raising the enter/leave map events, when the player is
    /// removed from the game.
    /// </summary>
    /// <param name="map">The map.</param>
    internal void SetCurrentMapSilently(GameMap? map)
    {
        this._currentMap = map;
    }

    /// <summary>
    /// Disposes the cancellation token source of a pending respawn after a death, because the
    /// player is respawning now.
    /// </summary>
    internal void ClearRespawnAfterDeathToken()
    {
        this._respawnCoordinator.ClearCurrentLifeToken();
    }

    /// <summary>
    /// Registers an interaction participant to be cleaned up when this player dies or is forcibly placed.
    /// </summary>
    /// <param name="participant">The participant.</param>
    internal void RegisterInteractionParticipant(IInteractionParticipant participant)
    {
        this._respawnCoordinator.RegisterParticipant(participant);
    }

    /// <summary>
    /// Unregisters an interaction participant.
    /// </summary>
    /// <param name="participant">The participant.</param>
    internal void UnregisterInteractionParticipant(IInteractionParticipant participant)
    {
        this._respawnCoordinator.UnregisterParticipant(participant);
    }

    /// <summary>
    /// Places the player at the specified gate as part of a forced placement which owns resources that
    /// have to be committed under the player state transition lock.
    /// </summary>
    /// <param name="gate">The target gate.</param>
    /// <param name="plan">The placement plan with its callbacks.</param>
    /// <returns><c>true</c> if the player was placed at the gate; otherwise, <c>false</c>.</returns>
    internal ValueTask<bool> RespawnWithPreparationAsync(ExitGate gate, ForcedPlacementPlan plan)
        => this._mapTransitions.RespawnWithPreparationAsync(gate, plan);

    /// <summary>
    /// Schedules the respawn of the current life after a death. It doesn't wait for the respawn.
    /// </summary>
    internal void ScheduleRespawnAfterDeath()
        => this._respawnCoordinator.ScheduleRespawnAfterDeath();

    /// <summary>
    /// Closes any active interactions and prepares the player for forced placement.
    /// </summary>
    /// <param name="plan">The placement plan, including the callbacks which have to run under the state transition lock.</param>
    /// <returns><c>true</c> if the player entered <see cref="PlayerState.ChangingMap"/>; otherwise, <c>false</c>.</returns>
    internal ValueTask<bool> PrepareForForcedPlacementAsync(ForcedPlacementPlan plan)
        => this._respawnCoordinator.PrepareForForcedPlacementAsync(plan);

    /// <summary>
    /// Advances the player from <see cref="PlayerState.ChangingMap"/> to <see cref="PlayerState.EnteredWorld"/>
    /// and restores liveness if no death owns this life.
    /// </summary>
    /// <returns><c>true</c> if the player entered the world; otherwise, <c>false</c>.</returns>
    internal async ValueTask<bool> EnterWorldAfterMapChangeAsync()
    {
        if (!await this.PlayerState.TryAdvanceToAsync(GameLogic.PlayerState.EnteredWorld).ConfigureAwait(false))
        {
            return false;
        }

        if (!this.Vitals.IsDeathOwned)
        {
            this.IsAlive = true;
        }

        return true;
    }

    /// <summary>
    /// Completes any pending death or deferred respawn after a map change finishes.
    /// </summary>
    internal ValueTask CompleteMapChangeDeathAsync() => this._respawnCoordinator.CompleteMapChangeDeathAsync();

    /// <summary>
    /// Completes a lethal hit that was deferred while changing map.
    /// </summary>
    /// <param name="killer">The killer, if any.</param>
    /// <param name="death">The death information.</param>
    internal async ValueTask CompletePendingDeathAsync(IAttacker? killer, DeathInformation? death)
    {
        if (death is not null)
        {
            this.RecordDeath(death);
        }

        await this._combat.CompletePendingDeathAsync(killer).ConfigureAwait(false);
    }

    /// <summary>
    /// Records the death of this player, so that the death event names the killer and the final hit.
    /// </summary>
    /// <param name="death">The information about the death.</param>
    internal void RecordDeath(DeathInformation death)
    {
        this.LastDeath = death;
    }

    /// <summary>
    /// Forgets the recorded death, because it couldn't be announced and a later hit has to retry it.
    /// </summary>
    internal void ForgetDeath()
    {
        this.LastDeath = null;
    }

    /// <summary>
    /// Raises the <see cref="Died"/> event for a death which was already announced.
    /// </summary>
    /// <param name="deathInformation">The information about the death.</param>
    internal void RaiseDied(DeathInformation deathInformation)
    {
        this.Died?.Invoke(this, deathInformation);
    }

    /// <summary>
    /// Clears the list of the objects which are observed by this player.
    /// </summary>
    internal ValueTask ClearObservingObjectsListAsync()
    {
        return this._observerToWorldViewAdapter.ClearObservingObjectsListAsync();
    }

    /// <summary>
    /// Gets the gate at which the player is spawned, e.g. after its death.
    /// </summary>
    /// <returns>The spawn gate.</returns>
    internal ValueTask<ExitGate> GetSpawnGateOfCurrentMapAsync()
    {
        return this._mapTransitions.GetSpawnGateOfCurrentMapAsync();
    }

    /// <inheritdoc />
    protected override async ValueTask DisposeAsyncCore()
    {
        // A disposed player must never stay reachable from the game context: it would keep counting
        // towards the server's maximum player count (which turns real clients away) and keep its whole
        // object graph alive. The regular teardown removes it through the PlayerDisconnected event, but
        // a player which is disposed WITHOUT having been disconnected - a login or spawn which failed
        // after the player was already added to the game - never raises that event, and the fields
        // below drop the handler which could still do it. Removing here is the last line of defense,
        // and it is idempotent, so it does nothing on the regular path.
        try
        {
            await this.GameContext.RemovePlayerAsync(this).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // Must not abort the rest of the disposal - the remaining resources have to be released.
            this.Logger.LogError(ex, "Error while removing player {Player} from the game context during disposal.", this);
        }

        await this._muHelperLazy.DisposeIfCreatedAsync().ConfigureAwait(false);

        this._petCommandManager?.Dispose();
        this._petCommandManager = null;
        this.LastAttackedTarget.SetTarget(null);

        this.PersistenceContext.Dispose();
        await this._mapTransitions.RemoveFromCurrentMapAsync().ConfigureAwait(false);
        await this._observerToWorldViewAdapter.ClearObservingObjectsListAsync().ConfigureAwait(false);
        this._observerToWorldViewAdapter.Dispose();
        this._movement.Dispose();
        await this.MagicEffectList.DisposeAsync().ConfigureAwait(false);
        this.ReleaseSkillList();
        this.ReleaseAttributeSystem();
        await this._respawnCoordinator.DisposeAsync().ConfigureAwait(false);
        (this._viewPlugIns as IDisposable)?.Dispose();

        this.PlayerDisconnected = null;
        this.PlayerEnteredWorld = null;
        this.PlayerLeftWorld = null;
        this.PlayerPickedUpItem = null;

        await base.DisposeAsyncCore().ConfigureAwait(false);
    }

    /// <summary>
    /// Is called, when <see cref="DisconnectAsync"/> is called.
    /// </summary>
    protected virtual async ValueTask InternalDisconnectAsync()
    {
        await this.RemoveFromGameAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Creates the view plugin container.
    /// </summary>
    /// <returns>The created view plugin container.</returns>
    protected virtual ICustomPlugInContainer<IViewPlugIn> CreateViewPlugInContainer()
    {
        throw new NotImplementedException("CreateViewPlugInContainer must be overwritten in derived classes.");
    }

    /// <summary>
    /// Cancels a trade which is still in progress, so that the partner doesn't stay stuck.
    /// </summary>
    private async ValueTask CloseTradeIfNeededAsync()
    {
        // A trade request which wasn't answered yet has a session, too, and would keep the partner stuck.
        if (this.TradeSession is { } tradeSession)
        {
            await tradeSession.CancelIfNotEndedAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Handles the move to next safezone logic after death or disconnect.
    /// </summary>
    private async ValueTask HandleMoveToNextSafezoneAsync()
    {
        bool moveToNextSafezone = false;

        if (await this._respawnCoordinator.CancelPendingRespawnAsync().ConfigureAwait(false))
        {
            moveToNextSafezone = true;
        }

        if (this.CurrentMiniGame is { } miniGame)
        {
            if (this.PlayerState.CurrentState.IsDisconnectedOrFinished())
            {
                // The connection got lost, so the player may come back while the game is still running.
                miniGame.RememberDisconnectedPlayer(this);
            }

            moveToNextSafezone = true;
        }

        if (this.DuelRoom is { IsInCurrentMap: false })
        {
            moveToNextSafezone = true;
        }

        if (moveToNextSafezone)
        {
            await this.WarpToSafezoneAsync().ConfigureAwait(false);
        }
    }

    private async ValueTask RegenerateHeroStateAsync()
    {
        // A newly created character has no hero state yet, so there is nothing to count down.
        if (this._selectedCharacter is not { } currentCharacter
            || currentCharacter.State is HeroState.Normal or HeroState.New)
        {
            this._heroStateSecondsRemainder = 0;
            return;
        }

        // Only whole seconds are subtracted and the fraction is kept for the next tick. Rounding each tick
        // made the countdown depend on the recovery interval, e.g. at 500 ms it never counted down at all.
        var elapsedSeconds = DateTime.UtcNow.Subtract(this._lastRegenerate).TotalSeconds + this._heroStateSecondsRemainder;
        var elapsedWholeSeconds = Math.Floor(elapsedSeconds);
        this._heroStateSecondsRemainder = elapsedSeconds - elapsedWholeSeconds;
        currentCharacter.StateRemainingSeconds -= (int)elapsedWholeSeconds;
        if (currentCharacter.StateRemainingSeconds > 0)
        {
            return;
        }

        // The time is up, so the state falls back one step towards the normal state. Killed monsters may
        // have pushed the remaining time below zero, so the surplus is carried over to the next step.
        var surplusSeconds = -currentCharacter.StateRemainingSeconds;
        if (currentCharacter.State > HeroState.Normal)
        {
            currentCharacter.State--;
        }
        else
        {
            currentCharacter.State++;
        }

        if (currentCharacter.State == HeroState.Normal)
        {
            currentCharacter.StateRemainingSeconds = 0;
            currentCharacter.PlayerKillCount = 0;
        }
        else
        {
            var stateDuration = currentCharacter.State > HeroState.Normal ? this.GameContext.Configuration.PlayerKillerStateDuration : this.GameContext.Configuration.HeroStateDuration;

            // May still be below zero, if the surplus exceeds this step as well. Then the next tick steps down again.
            currentCharacter.StateRemainingSeconds = (int)stateDuration.TotalSeconds - surplusSeconds;
        }

        await this.ForEachWorldObserverAsync<IUpdateCharacterHeroStatePlugIn>(p => p.UpdateCharacterHeroStateAsync(this), true).ConfigureAwait(false);
    }

    /// <summary>
    /// Limits the remaining time of the hero state to the longest time which the current state can
    /// legitimately have. Characters of servers which ran with the formerly broken countdown can have
    /// a remaining time which grew by all the time they spent online.
    /// </summary>
    private void LimitHeroStateRemainingTime()
    {
        if (this._selectedCharacter is not { } character
            || character.State is HeroState.Normal or HeroState.New)
        {
            return;
        }

        var maximumSeconds = character.State switch
        {
            // Every kill after the one which reached the 2nd stage adds another state duration on top.
            HeroState.PlayerKiller2ndStage => (int)this.GameContext.Configuration.PlayerKillerStateDuration.TotalSeconds * Math.Max(character.PlayerKillCount - 2, 1),
            > HeroState.Normal => (int)this.GameContext.Configuration.PlayerKillerStateDuration.TotalSeconds,
            _ => (int)this.GameContext.Configuration.HeroStateDuration.TotalSeconds,
        };

        if (character.StateRemainingSeconds > maximumSeconds)
        {
            this.Logger.LogInformation(
                "Limited the remaining hero state time of character {CharacterName} ({HeroState}) from {RemainingSeconds} to {MaximumSeconds} seconds.",
                character.Name,
                character.State,
                character.StateRemainingSeconds,
                maximumSeconds);
            character.StateRemainingSeconds = maximumSeconds;
        }
    }

    private SkillComboDefinition? DetermineComboDefinition()
    {
        var characterClass = this.SelectedCharacter!.CharacterClass;

        while (characterClass is { })
        {
            if (characterClass.ComboDefinition is { } comboDefinition)
            {
                return comboDefinition;
            }

            // Check previous class.
            characterClass = this.GameContext.Configuration.CharacterClasses.FirstOrDefault(c => c.NextGenerationClass == characterClass);
        }

        return null;
    }

    private void RaisePlayerEnteredMap(GameMap map)
    {
        this.PlayerEnteredMap?.Invoke(this, (this, map));
        if (this.Attributes is { } attributes)
        {
            this._mapPowerUps.Apply(map.Definition, attributes);
        }
    }

    private void RaisePlayerLeftMap(GameMap map)
    {
        this._mapPowerUps.Remove();
        this.PlayerLeftMap?.Invoke(this, (this, map));
    }

    /// <summary>
    /// Moves the character to an active map, if its current map is inactive, so that
    /// it doesn't enter a map which is not available in the game anymore.
    /// The target is the safezone map of the inactive map, or the home map of the character class,
    /// or any other active map, see <see cref="GameMapDefinitionExtensions.GetActiveSpawnMap"/>.
    /// </summary>
    /// <param name="character">The character.</param>
    private void MoveOutOfInactiveMap(Character character)
    {
        if (character.CurrentMap is not { IsActive: false } inactiveMap)
        {
            return;
        }

        var targetMap = this.GameContext.Configuration.GetActiveSpawnMap(inactiveMap.SafezoneMap, character.CharacterClass?.HomeMap);
        if (targetMap?.GetSafezoneGate() is not { } spawnGate)
        {
            this.Logger.LogWarning("Character {character} is on the inactive map {map}, but there is no active map to move it to.", character, inactiveMap);
            return;
        }

        this.Logger.LogInformation("Character {character} is on the inactive map {map}, moving it to {targetMap}.", character, inactiveMap, targetMap);
        character.CurrentMap = targetMap;
        var spawnPoint = spawnGate.GetRandomPoint();
        character.PositionX = spawnPoint.X;
        character.PositionY = spawnPoint.Y;
    }

    /// <summary>
    /// Moves the character to the safezone of a mini game map, if it was saved on one and doesn't
    /// rejoin a running game. E.g. the winners of the Illusion Temple stay on its map until they close the
    /// result dialog; a character which left the game there would otherwise log in on the empty event map.
    /// </summary>
    /// <param name="character">The character.</param>
    private void MoveOutOfMiniGameMap(Character character)
    {
        if (character.CurrentMap is not { } map
            || this.GameContext.Configuration.MiniGameDefinitions?.Any(definition => Equals(definition.Entrance?.Map, map)) is not true)
        {
            return;
        }

        var targetMap = this.GameContext.Configuration.GetActiveSpawnMap(map.SafezoneMap, character.CharacterClass?.HomeMap);
        if (targetMap?.GetSafezoneGate() is not { } spawnGate)
        {
            this.Logger.LogWarning("Character {character} is on the mini game map {map}, but there is no safezone to move it to.", character, map);
            return;
        }

        this.Logger.LogInformation("Character {character} is on the mini game map {map} without a running game, moving it to {targetMap}.", character, map, targetMap);
        character.CurrentMap = targetMap;
        var spawnPoint = spawnGate.GetRandomPoint();
        character.PositionX = spawnPoint.X;
        character.PositionY = spawnPoint.Y;
    }

    /// <summary>
    /// Creates the exception for an operation which needs a character in the game, but there is none.
    /// </summary>
    /// <returns>The exception.</returns>
    private InvalidOperationException NotInGameException() => new("The character is not in the game.");

    /// <summary>
    /// Releases the attribute system of the character which was in the game.
    /// </summary>
    /// <remarks>
    /// Its power-ups wrap elements of the game configuration (item options, item base values, map
    /// power-ups), which live as long as the server. Until they are disposed, the configuration keeps
    /// the attribute system and, through its event handlers, this whole player alive.
    /// </remarks>
    private void ReleaseAttributeSystem()
    {
        this._mapPowerUps.Remove();
        this._accountAttributeGrantPowerUps.Remove();
        if (this.Attributes is { } attributes)
        {
            // The ammunition amount of some classes is a stat attribute, which belongs to the character.
            attributes.GetOrCreateAttribute(Stats.AmmunitionAmount).ValueChanged -= this.OnAmmunitionAmountChanged;
            attributes.Dispose();
        }

        this._vitals = null;
    }

    /// <summary>
    /// Releases the skill list of the character which was in the game, including the power-ups of its passive skills.
    /// </summary>
    private void ReleaseSkillList()
    {
        (this.SkillList as IDisposable)?.Dispose();
        this.SkillList = null;
    }

    /// <summary>
    /// Adds the missing stat attributes, e.g., after the character class has been changed outside the game.
    /// </summary>
    private void AddMissingStatAttributes()
    {
        if (this.SelectedCharacter is not { CharacterClass: { } characterClass } character)
        {
            throw new InvalidOperationException($"The character {this.SelectedCharacter} has no assigned character class.");
        }

        this.RemoveStatAttributesWithoutDefinition(character);
        this.RemoveDuplicateStatAttributes(character);

        // A class stat without an attribute would be saved as a stat without a definition. This happens
        // when a running server applies a data update whose attribute isn't in its cached configuration yet.
        if (characterClass.StatAttributes.Any(a => a.Attribute is null))
        {
            this.Logger.LogWarning(
                "The character class '{CharacterClass}' has stat attributes without an attribute definition; they're not added to character '{Character}'. Restart the server after installing data updates.",
                characterClass,
                character.Name);
        }

        this.PersistenceContext.AddMissingStats(character, characterClass);
    }

    /// <summary>
    /// Removes stat attributes without a definition. They have no meaning, and an attribute system
    /// can't hold them, so the character would be unable to enter the game at all.
    /// </summary>
    /// <param name="character">The character.</param>
    private void RemoveStatAttributesWithoutDefinition(Character character)
    {
        var invalid = character.Attributes.Where(a => a.Definition is null).ToList();
        if (invalid.Count == 0)
        {
            return;
        }

        invalid.ForEach(attribute => character.Attributes.Remove(attribute));
        this.Logger.LogWarning(
            "Removed {Count} stat attribute(s) without a definition of character '{Character}'.",
            invalid.Count,
            character.Name);
    }

    /// <summary>
    /// Removes stat attributes which are assigned to the character more than once, keeping the one with
    /// the highest value. An attribute system holds exactly one attribute per definition, so a duplicate
    /// would make the character unable to enter the game at all.
    /// </summary>
    /// <param name="character">The character.</param>
    private void RemoveDuplicateStatAttributes(Character character)
    {
        var duplicateGroups = character.Attributes
            .GroupBy(a => a.Definition)
            .Where(group => group.Count() > 1)
            .ToList();

        foreach (var duplicates in duplicateGroups)
        {
            // The highest value is kept, so a character never loses points that were invested into a stat.
            var obsolete = duplicates.OrderByDescending(a => a.Value).Skip(1).ToList();
            obsolete.ForEach(attribute => character.Attributes.Remove(attribute));

            this.Logger.LogWarning(
                "Removed {Count} duplicate stat attribute(s) '{Attribute}' of character '{Character}'.",
                obsolete.Count,
                duplicates.Key,
                character.Name);
        }
    }

    private async ValueTask OnPlayerEnteredWorldAsync()
    {
        if (this.SelectedCharacter is not { } selectedCharacter)
        {
            throw new InvalidOperationException($"The player has no selected character.");
        }

        if (selectedCharacter.CharacterClass is null)
        {
            throw new InvalidOperationException($"The character '{selectedCharacter}' has no assigned character class.");
        }

        // For characters which got created on the database, it's possible that they're
        // missing the inventory. In this case, we create it here and initialize it with
        // default items, like for a newly created character.
        if (selectedCharacter!.Inventory is null)
        {
            selectedCharacter.Inventory = this.PersistenceContext.CreateNew<ItemStorage>();
            this.GameContext.PlugInManager.GetPlugInPoint<ICharacterCreatedPlugIn>()?.CharacterCreated(this.Account!, selectedCharacter, this.PersistenceContext, this.GameContext.Configuration, this.Logger);
        }

        selectedCharacter.CurrentMap ??= selectedCharacter.CharacterClass?.HomeMap;
        this.MoveOutOfInactiveMap(selectedCharacter);
        if (!await this.GameContext.MiniGames.TryRejoinAsync(this).ConfigureAwait(false))
        {
            this.MoveOutOfMiniGameMap(selectedCharacter);
        }

        this.AddMissingStatAttributes();

        // The previous character of this connection may still hold its attribute system.
        this.ReleaseAttributeSystem();
        this.Attributes = new ItemAwareAttributeSystem(this.Account!, selectedCharacter, this.GameContext.Configuration);
        this._vitals = new PlayerVitals(this.Attributes);
        this._guildPositionAttributes = new GuildPositionAttributes(this.Attributes, this.GuildStatus?.Position);
        this._accountAttributeGrantPowerUps.Apply(this.Account!, this.Attributes);
        this.Attributes[Stats.NearbyPartyMemberCount] = 0;
        this.Attributes[Stats.IsResting] = 0;
        this.LogInvalidInventoryItems();

        this._storages.CreateForCharacter(selectedCharacter);
        this.ReleaseSkillList();
        this.SkillList = new SkillList(this);
        this.Vitals.ResetForEnterGame();
        if (this.DetermineComboDefinition() is { } comboDefinition)
        {
            this._comboStateLazy = new Lazy<ComboStateMachine>(() => ComboStateMachine.Create(comboDefinition));
        }

        await this.InvokeViewPlugInAsync<IUpdateCharacterStatsPlugIn>(p => p.UpdateCharacterStatsAsync()).ConfigureAwait(false);
        await this.InvokeViewPlugInAsync<IUpdateInventoryListPlugIn>(p => p.UpdateInventoryListAsync()).ConfigureAwait(false);
        await this.InvokeViewPlugInAsync<ISkillListViewPlugIn>(p => p.UpdateSkillListAsync()).ConfigureAwait(false);
        await this.InvokeViewPlugInAsync<IApplyKeyConfigurationPlugIn>(p => p.ApplyKeyConfigurationAsync()).ConfigureAwait(false);
        await this.InvokeViewPlugInAsync<IQuestStateResponsePlugIn>(p => p.ShowQuestStateAsync(null)).ConfigureAwait(false); // Legacy quest system
        await this.InvokeViewPlugInAsync<ICurrentlyActiveQuestsPlugIn>(p => p.ShowActiveQuestsAsync()).ConfigureAwait(false); // New quest system

        this.Attributes.AttributeValueChanged += this.OnAttributeValueChanged;
        this.Attributes.GetOrCreateAttribute(Stats.TransformationSkin).ValueChanged += this.OnTransformationSkinChanged;

        var ammoAttribute = this.Attributes.GetOrCreateAttribute(Stats.AmmunitionAmount);
        this.Attributes[Stats.AmmunitionAmount] = (float)(this.Inventory?.EquippedAmmunitionItem?.Durability ?? 0);
        ammoAttribute.ValueChanged += this.OnAmmunitionAmountChanged;

        if (this.Attributes[Stats.MaximumShield] > 0)
        {
            this.Attributes.GetComposableAttribute(Stats.ShieldRecoveryHiatus)?.AddElement(new SimpleElement(0, AggregateType.AddRaw));
            this.LastShieldRecoveryHiatusAccrual = DateTime.UtcNow;
        }

        await this.ClientReadyAfterMapChangeAsync().ConfigureAwait(false);
        await this.ResendPartyStateAsync().ConfigureAwait(false);
        this.LimitHeroStateRemainingTime();
        this._lastRegenerate = DateTime.UtcNow;
        this._heroStateSecondsRemainder = 0;

        await this.InvokeViewPlugInAsync<IUpdateRotationPlugIn>(p => p.UpdateRotationAsync()).ConfigureAwait(false);
        await this.ResetPetBehaviorAsync().ConfigureAwait(false);

        if (selectedCharacter.MuHelperConfiguration is { } muHelperConfiguration)
        {
            await this.InvokeViewPlugInAsync<IMuHelperConfigurationUpdatePlugIn>(p => p.UpdateMuHelperConfigurationAsync(muHelperConfiguration)).ConfigureAwait(false);
        }

        // Add GM mark (mu logo above character's head).
        if (selectedCharacter.CharacterStatus == CharacterStatus.GameMaster)
        {
            await this.MagicEffectList.AddEffectAsync(new MagicEffect(
            TimeSpan.FromMilliseconds((double)int.MaxValue),
            GMEffect)).ConfigureAwait(false);
        }

        // Restore previously opened Store.
        var openStoreAction = new PlayerActions.PlayerStore.OpenStoreAction();
        await openStoreAction.RestoreAfterEnterWorldAsync(this, this.IsPlayerStoreOpeningAfterEnterSupported).ConfigureAwait(false);
    }

    /// <summary>
    /// Sends the party state to the client again, now that the player is on the map.
    /// </summary>
    /// <remarks>
    /// A rejoined member gets its party at the state change to <see cref="PlayerState.EnteredWorld"/>, which is
    /// before the player is added to the map. A client which builds its party window together with its own
    /// character ignores that first message, so the member stayed invisible in the party of its group.
    /// </remarks>
    private async ValueTask ResendPartyStateAsync()
    {
        if (this.Party is { } party)
        {
            await party.SendStateToAsync(this).ConfigureAwait(false);
        }
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Usage", "VSTHRD100:Avoid async void methods", Justification = "Catching all Exceptions.")]
    private async void OnTransformationSkinChanged(object? sender, EventArgs args)
    {
        try
        {
            await this.ForEachWorldObserverAsync<INewPlayersInScopePlugIn>(p => p.NewPlayersInScopeAsync(this.GetAsEnumerable()), true).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            this.Logger.LogError(ex, nameof(this.OnTransformationSkinChanged));
        }
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Usage", "VSTHRD100:Avoid async void methods", Justification = "Catching all Exceptions.")]
    private async void OnAttributeValueChanged(object? sender, IAttribute attribute)
    {
        try
        {
            await this.HandleStatChangeAsync(attribute).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            this.Logger.LogError(ex, $"{nameof(this.OnAttributeValueChanged)} failed for attribute {attribute.Definition}.");
        }
    }

    /// <summary>
    /// Applies the consequences of a changed attribute to the current values and sends it to the client.
    /// </summary>
    /// <param name="attribute">The changed attribute.</param>
    private async ValueTask HandleStatChangeAsync(IAttribute attribute)
    {
        var clampedChanges = this.TryGetVitals(out var vitals) ? vitals.EnforceMaximum(attribute.Definition) : [];
        await this.SendStatChangeAsync(attribute).ConfigureAwait(false);
        await this.PublishStatChangesAsync(clampedChanges).ConfigureAwait(false);
    }

    /// <summary>
    /// Sends the changed attribute to the client.
    /// </summary>
    /// <param name="attribute">The changed attribute.</param>
    private ValueTask SendStatChangeAsync(IAttribute attribute)
        => this.InvokeViewPlugInAsync<IUpdateStatsPlugIn>(p => p.UpdateStatsAsync(attribute.Definition, attribute.Value));

    private async ValueTask PublishStatChangesCoreAsync(IReadOnlyList<IAttribute> changes)
    {
        foreach (var attribute in changes)
        {
            try
            {
                await this.HandleStatChangeAsync(attribute).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                this.Logger.LogError(ex, $"{nameof(this.PublishStatChangesAsync)} failed for attribute {attribute.Definition}.");
            }
        }
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Usage", "VSTHRD100:Avoid async void methods", Justification = "Catching all Exceptions.")]
    private async void OnAmmunitionAmountChanged(object? sender, EventArgs args)
    {
        try
        {
            var value = Math.Max((byte)this.Attributes![Stats.AmmunitionAmount], (byte)0);
            if (this.Inventory?.EquippedAmmunitionItem is { } ammoItem
                && (int)ammoItem.Durability != value)
            {
                ammoItem.Durability = value;
                if (ammoItem.Durability == 0)
                {
                    await this.DestroyInventoryItemAsync(ammoItem).ConfigureAwait(false);
                }
                else
                {
                    await this.InvokeViewPlugInAsync<IItemDurabilityChangedPlugIn>(p => p.ItemDurabilityChangedAsync(ammoItem, false)).ConfigureAwait(false);
                }
            }
        }
        catch (Exception ex)
        {
            this.Logger.LogError(ex, nameof(this.OnAmmunitionAmountChanged));
        }
    }
}
