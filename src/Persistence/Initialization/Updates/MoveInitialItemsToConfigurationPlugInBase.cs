// <copyright file="MoveInitialItemsToConfigurationPlugInBase.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Text.Json.Nodes;
using MUnique.OpenMU.GameLogic.PlugIns.InitialItems;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// This update moves the initial items of new characters into the configuration of the <see cref="InitialItemsPlugIn"/>,
/// and removes the configurations of the plug-ins which added one fixed item each before.
/// </summary>
/// <remarks>
/// The items of deactivated plug-ins are not added. Items which are already configured are kept.
/// </remarks>
public abstract class MoveInitialItemsToConfigurationPlugInBase : UpdatePlugInBase
{
    /// <inheritdoc />
    public override string Name => PlugInResources.MoveInitialItemsToConfigurationPlugIn_Name;

    /// <inheritdoc />
    public override string Description => PlugInResources.MoveInitialItemsToConfigurationPlugIn_Description;

    /// <inheritdoc />
    public override bool IsMandatory => true;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2026, 12, 24, 0, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    protected override async ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration, int? installedVersion)
    {
        var removedPlugIns = DefaultInitialItems.RemovedPlugIns.ToHashSet();
        var oldConfigurations = gameConfiguration.PlugInConfigurations.Where(c => removedPlugIns.Contains(c.TypeId)).ToList();

        // Without a configuration, a plug-in was active, like every registered plug-in.
        // When the update is installed already, the configuration is missing because the item was moved before.
        var movedItems = DefaultInitialItems.Create(
            gameConfiguration,
            typeId => oldConfigurations.Where(c => c.TypeId == typeId).Select(c => (bool?)c.IsActive).FirstOrDefault() ?? installedVersion is null);
        if (movedItems.Items.Count > 0)
        {
            AddItems(GetOrCreatePlugInConfiguration(context, gameConfiguration), movedItems);
        }

        foreach (var configuration in oldConfigurations)
        {
            gameConfiguration.PlugInConfigurations.Remove(configuration);
            await context.DeleteAsync(configuration).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        return this.ApplyAsync(context, gameConfiguration, null);
    }

    private static PlugInConfiguration GetOrCreatePlugInConfiguration(IContext context, GameConfiguration gameConfiguration)
    {
        var typeId = typeof(InitialItemsPlugIn).GUID;
        if (gameConfiguration.PlugInConfigurations.FirstOrDefault(c => c.TypeId == typeId) is { } existing)
        {
            return existing;
        }

        var plugInConfiguration = context.CreateNew<PlugInConfiguration>();
        plugInConfiguration.SetGuid(typeId);
        plugInConfiguration.TypeId = typeId;
        plugInConfiguration.IsActive = true;
        gameConfiguration.PlugInConfigurations.Add(plugInConfiguration);
        return plugInConfiguration;
    }

    /// <summary>
    /// Adds the items after the ones which are already configured.
    /// The existing ones are kept as JSON, so their references don't need to be resolved.
    /// </summary>
    private static void AddItems(PlugInConfiguration plugInConfiguration, InitialItemsConfiguration addedItems)
    {
        var existingItems = GetItems(plugInConfiguration.CustomConfiguration);
        plugInConfiguration.SetConfiguration(addedItems, new ConfigureNpcTalkPlugInsPlugInBase.IdReferenceHandler());
        if (existingItems is not { Count: > 0 })
        {
            return;
        }

        var root = JsonNode.Parse(plugInConfiguration.CustomConfiguration!)!;
        var items = GetItems(root)!;
        for (var i = 0; i < existingItems.Count; i++)
        {
            items.Insert(i, existingItems[i]?.DeepClone());
        }

        plugInConfiguration.CustomConfiguration = root.ToJsonString();
    }

    private static JsonArray? GetItems(string? json) => string.IsNullOrWhiteSpace(json) ? null : GetItems(JsonNode.Parse(json));

    private static JsonArray? GetItems(JsonNode? root)
    {
        // Collections are wrapped into an object when references are preserved.
        var items = root?[nameof(InitialItemsConfiguration.Items)];
        return (items is JsonObject wrapper ? wrapper["$values"] : items) as JsonArray;
    }
}
