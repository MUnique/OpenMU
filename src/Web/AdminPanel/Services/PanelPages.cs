// <copyright file="PanelPages.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Services;

using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.Network.Analyzer;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Web.AdminPanel.Auth;
using MUnique.OpenMU.Web.AdminPanel.Properties;

/// <summary>
/// The pages which can be found by the global search.
/// </summary>
/// <remarks>
/// A test checks that no page is missing, and that the policies are the same as the ones of the pages.
/// Most pages without an own policy require a viewer, because their data does.
/// </remarks>
public static class PanelPages
{
    /// <summary>
    /// Gets the url of the setup page, which is the only useful one until the database is installed.
    /// </summary>
    public static string SetupUrl => "setup";

    /// <summary>
    /// Gets the pages.
    /// </summary>
    public static IReadOnlyList<PanelPage> All { get; } =
    [
        new(string.Empty, () => Resources.Home, null),
        new("servers", () => Resources.Servers, AdminPolicies.Viewer),
        new("accounts", () => Resources.Accounts, AdminPolicies.Viewer),
        new("banned-accounts", () => Resources.BannedAccounts, AdminPolicies.Viewer),
        new("logged-in", () => Resources.OnlineAccounts, AdminPolicies.Viewer),
        new("guilds", () => Resources.Guilds, AdminPolicies.Viewer),
        new("leaderboards", () => Resources.Leaderboards, AdminPolicies.Viewer),
        new("economy", () => Resources.Economy, AdminPolicies.Viewer),
        new("compensation", () => Resources.Compensation, AdminPolicies.Administrator),
        new("castle-siege", () => Resources.CastleSiege, AdminPolicies.Administrator),
        new("audit", () => Resources.AuditHistory, AdminPolicies.Administrator),
        new("game-rules", () => Resources.GameRules, AdminPolicies.Administrator),
        new("merchants", () => Resources.MerchantStores, AdminPolicies.Administrator),
        new("cash-shop-catalog", () => Resources.CashShopCatalog, AdminPolicies.Administrator),
        new("edit-item-drops", () => Resources.ItemDrops, AdminPolicies.Administrator),
        new("item-sources", () => Resources.ItemSources, AdminPolicies.Viewer),
        new("recipes", () => Resources.CraftingRecipes, AdminPolicies.Viewer),
        new("warps", () => Resources.WarpList, AdminPolicies.Viewer),
        new("content-activation", () => Resources.ContentActivation, AdminPolicies.Viewer),
        new("effect-times", () => Resources.EffectTimes, AdminPolicies.Viewer),
        new("plugins", () => Resources.Plugins, AdminPolicies.Administrator),
        new("chat-commands", () => Resources.ChatCommands, AdminPolicies.Viewer),
        new("map-editor", () => Resources.MapEditor, AdminPolicies.Administrator),
        new("terrain-editor", () => Resources.TerrainEditor, AdminPolicies.Administrator),
        new("setup", () => Resources.Setup, AdminPolicies.Administrator),
        new("config-updates", () => Resources.Updates, AdminPolicies.Administrator),
        new("config-captions", () => Resources.Captions, AdminPolicies.Administrator),
        new("users", () => Resources.Users, AdminPolicies.Administrator),
        new("api-keys", () => Resources.ApiKeys, AdminPolicies.Administrator),
        new("account/security", () => Resources.AccountSecurity, null),
        new("create-game-server", () => Resources.CreateGameServer, AdminPolicies.Administrator),
        new("create-connect-server", () => Resources.CreateConnectServer, AdminPolicies.Administrator),
        new("agent-connections", () => AgentConnectionResources.Connections, AdminPolicies.Viewer, services => services.GetService(typeof(IAgentConnectionService)) is not null),
        new("discord", () => Resources.Discord, AdminPolicies.Administrator, _ => AdminPanelEnvironment.IsHostingEmbedded),
        new("logfiles", () => Resources.LogFiles, AdminPolicies.Administrator, _ => AdminPanelEnvironment.IsHostingEmbedded),
        new("log-search", () => Resources.LogSearch, AdminPolicies.Administrator, _ => AdminPanelEnvironment.IsHostingEmbedded),
        new("logging-configuration", () => Resources.LoggingConfiguration, AdminPolicies.Administrator, _ => AdminPanelEnvironment.IsHostingEmbedded),
        new("network-analyzer", () => Resources.NetworkAnalyzer, AdminPolicies.Administrator, services => services.GetService(typeof(IPacketCaptureService)) is not null),
        new($"edit-config/{typeof(SystemConfiguration).FullName}/", () => Resources.System, AdminPolicies.Administrator),
        new($"edit-config/{typeof(GameConfiguration).FullName}/", () => Resources.FullConfiguration, AdminPolicies.Administrator),
        CreateGridPage<GameClientDefinition>(() => Resources.GameClients),
        CreateGridPage<MonsterDefinition>(() => Resources.Monsters),
        CreateGridPage<CharacterClass>(() => Resources.CharacterClasses),
        CreateGridPage<Skill>(() => Resources.Skills),
        CreateGridPage<ItemDefinition>(() => Resources.Items),
        CreateGridPage<ItemOptionDefinition>(() => ModelResourceProvider.GetPluralizedTypeCaption<ItemOptionDefinition>()),
        CreateGridPage<ItemOptionType>(() => ModelResourceProvider.GetPluralizedTypeCaption<ItemOptionType>()),
        CreateGridPage<ItemSetGroup>(() => ModelResourceProvider.GetPluralizedTypeCaption<ItemSetGroup>()),
        CreateGridPage<DropItemGroup>(() => Resources.DropItemGroups),
        CreateGridPage<GameMapDefinition>(() => Resources.GameMaps),
        CreateGridPage<MiniGameDefinition>(() => Resources.MiniGames),
        CreateGridPage<JewelMix>(() => Resources.JewelMixes),
    ];

    private static PanelPage CreateGridPage<T>(Func<string> getCaption) => new($"edit-config-grid/{typeof(T).FullName}/", getCaption, AdminPolicies.Administrator);
}
