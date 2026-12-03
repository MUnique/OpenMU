// <copyright file="AddMossMerchantUpdatePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.PlugIns.MossMerchant;
using MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix.Items;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Adds the moss merchant to an existing Season 6 database: the shop items, the store, the moss window, the spawn and
/// the obsolete names of the rare rewards.
/// </summary>
/// <remarks>
/// Customizations are kept: an existing store, a changed window or spawn trigger and changed names. Applying the
/// update again changes nothing.
/// </remarks>
[PlugIn]
[Display(Name = nameof(MUnique.OpenMU.Persistence.Initialization.Properties.PlugInResources.AddMossMerchantUpdatePlugIn_Name), Description = nameof(MUnique.OpenMU.Persistence.Initialization.Properties.PlugInResources.AddMossMerchantUpdatePlugIn_Description), ResourceType = typeof(MUnique.OpenMU.Persistence.Initialization.Properties.PlugInResources))]
[Guid("B6F3A1D2-7C48-4E9B-8A15-3D0E92C47F61")]
public class AddMossMerchantUpdatePlugIn : UpdatePlugInBase
{
    /// <summary>
    /// The plug in name.
    /// </summary>
    internal const string PlugInName = "Add Moss the Gambler";

    /// <summary>
    /// The plug in description.
    /// </summary>
    internal const string PlugInDescription = "Adds the shop items, the store and the moss window of Moss the Gambler (492), lets the Moss Merchant plug-in spawn him and corrects the obsolete names of the rare reward items. Customized stores, windows, spawn triggers and names are kept.";

    /// <inheritdoc />
    public override string DataInitializationKey => VersionSeasonSix.DataInitialization.Id;

    /// <inheritdoc />
    public override string Name => PlugInName;

    /// <inheritdoc />
    public override string Description => PlugInDescription;

    /// <inheritdoc />
    /// <remarks>
    /// It's mandatory, because otherwise the NPC keeps an empty shop.
    /// </remarks>
    public override bool IsMandatory => true;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2026, 11, 28, 0, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        var mossItems = new MossMerchantItems(context, gameConfiguration);
        mossItems.CreateOrUpdate();

        var merchant = gameConfiguration.Monsters.FirstOrDefault(m => m.Number == MossMerchantConfiguration.DefaultMerchantNumber);
        if (merchant is null)
        {
            return default;
        }

        merchant.MerchantStore ??= mossItems.CreateStore(merchant.Number);

        if (merchant.NpcWindow == NpcWindow.Merchant)
        {
            merchant.NpcWindow = NpcWindow.MossMerchant;
        }

        // The plug-in needs the merchant to be spawned by it instead of automatically, to let him appear on schedule.
        foreach (var spawn in gameConfiguration.Maps.SelectMany(map => map.MonsterSpawns))
        {
            if (spawn.MonsterDefinition?.Number == merchant.Number && spawn.SpawnTrigger == SpawnTrigger.Automatic)
            {
                spawn.SpawnTrigger = SpawnTrigger.ManuallyForEvent;
            }
        }

        return default;
    }
}
