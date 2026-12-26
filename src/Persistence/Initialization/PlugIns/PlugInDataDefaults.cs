// <copyright file="PlugInDataDefaults.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.PlugIns;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.Initialization.Items;

/// <summary>
/// Shared helpers for data sources which ensure configuration rows.
/// </summary>
internal static class PlugInDataDefaults
{
    /// <summary>
    /// Ensures an item definition and assigns its price definition after the scope has ensured it.
    /// </summary>
    /// <remarks>
    /// The price definition is assigned for created and adopted rows, so a new database and an updated database end
    /// with the same data. The assignment is skipped in the read-only reset preview.
    /// </remarks>
    /// <param name="scope">The scope.</param>
    /// <param name="group">The item group.</param>
    /// <param name="number">The item number.</param>
    /// <param name="logicalKey">The stable logical key.</param>
    /// <param name="applyDefaults">Sets the default values of the item definition.</param>
    /// <returns>The ensured item definition.</returns>
    internal static ItemDefinition EnsureItem(
        IPlugInDataScope scope,
        byte group,
        short number,
        string logicalKey,
        Action<ItemDefinition> applyDefaults)
    {
        var item = scope.EnsureIn(
            scope.Configuration.Items,
            logicalKey,
            existing => existing.Group == group && existing.Number == number,
            applyDefaults);
        if (!scope.IsPreview)
        {
            ItemPriceDefinitions.AssignPriceDefinition(scope.Configuration, item);
        }

        return item;
    }

    /// <summary>
    /// Ensures an attribute definition with the fixed identity of its prototype.
    /// </summary>
    /// <param name="scope">The scope.</param>
    /// <param name="prototype">The attribute definition which provides the identity and default texts.</param>
    /// <returns>The ensured attribute definition.</returns>
    internal static AttributeDefinition EnsureAttribute(IPlugInDataScope scope, AttributeDefinition prototype)
    {
        return scope.EnsureIn(
            scope.Configuration.Attributes,
            $"attribute:{prototype.Id}",
            prototype.Id,
            existing => existing.Id == prototype.Id,
            created =>
            {
                created.Designation = prototype.Designation;
                created.Description = prototype.Description;
            });
    }

    /// <summary>
    /// Ensures a passive NPC definition.
    /// </summary>
    /// <param name="scope">The scope.</param>
    /// <param name="number">The monster number.</param>
    /// <param name="nameFactory">Creates the default designation.</param>
    /// <param name="npcWindow">The default NPC window.</param>
    /// <param name="introducedIn">The game version which introduced the NPC, if it is known.</param>
    /// <param name="merchantStore">The default store of a merchant.</param>
    /// <returns>The ensured monster definition.</returns>
    internal static MonsterDefinition EnsureNpc(
        IPlugInDataScope scope,
        short number,
        Func<LocalizedString> nameFactory,
        NpcWindow npcWindow,
        GameVersion? introducedIn = null,
        ItemStorage? merchantStore = null)
    {
        return scope.EnsureIn(
            scope.Configuration.Monsters,
            $"monster:{number}",
            existing => existing.Number == number,
            created =>
            {
                created.Number = number;
                created.Designation = nameFactory();
                created.NpcWindow = npcWindow;
                created.ObjectKind = NpcObjectKind.PassiveNpc;
                if (introducedIn is { } version)
                {
                    created.IntroducedIn = version;
                }

                if (merchantStore is not null)
                {
                    created.MerchantStore = merchantStore;
                }
            });
    }

    /// <summary>
    /// Ensures a monster spawn on the specified map.
    /// </summary>
    /// <param name="scope">The scope.</param>
    /// <param name="mapNumber">The map number.</param>
    /// <param name="npc">The spawned monster definition.</param>
    /// <param name="x">The spawn x coordinate.</param>
    /// <param name="y">The spawn y coordinate.</param>
    /// <param name="direction">The spawn direction.</param>
    /// <param name="spawnTrigger">The spawn trigger.</param>
    /// <param name="logicalKey">An optional logical key; defaults to the map and monster number.</param>
    /// <returns>The ensured spawn area.</returns>
    internal static MonsterSpawnArea EnsureSpawn(
        IPlugInDataScope scope,
        byte mapNumber,
        MonsterDefinition npc,
        byte x,
        byte y,
        Direction direction,
        SpawnTrigger spawnTrigger,
        string? logicalKey = null)
    {
        var map = scope.Configuration.Maps.FirstOrDefault(map => map.Number == mapNumber)
            ?? throw new InvalidOperationException(
                $"The map {mapNumber} for the spawn of monster {npc.Number} is missing. Initialize the maps before the plug-in data.");
        return scope.EnsureIn(
            map.MonsterSpawns,
            logicalKey ?? $"spawn:{mapNumber}:{npc.Number}",
            existing => existing.MonsterDefinition?.Number == npc.Number,
            created =>
            {
                created.GameMap = map;
                created.MonsterDefinition = npc;
                created.Quantity = 1;
                created.Direction = direction;
                created.SpawnTrigger = spawnTrigger;
                created.X1 = x;
                created.X2 = x;
                created.Y1 = y;
                created.Y2 = y;
                created.WaveNumber = 0;
            });
    }
}
