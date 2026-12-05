// <copyright file="MossMerchantItems.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix.Items;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.Initialization.Items;

/// <summary>
/// Initializer for the items of the moss merchant shop and the store of the merchant.
/// </summary>
/// <remarks>
/// The shop items only stand for a category of weapons; the merchant hands out a random weapon of the category
/// instead of them.
/// </remarks>
internal sealed class MossMerchantItems : InitializerBase
{
    /// <summary>
    /// The number of columns of the shop grid of the client. The slot of a shop item is <c>row * columns + column</c>.
    /// </summary>
    private const int ShopColumns = 8;

    private const byte ItemWidth = 2;

    private const byte ItemHeight = 3;

    private const byte ItemDurability = 255;

    private const byte StoreItemStackSize = 1;

    private const byte StoreItemLevel = 0;

    /// <summary>
    /// The number of shop items which fit next to each other into one row of the shop grid.
    /// </summary>
    private const int ItemsPerShopRow = ShopColumns / ItemWidth;

    private static readonly ShopItemDefinition[] Definitions =
    [
        new(MossMerchantItemConstants.MossSwordMaceSpear, () => LocalizedString.FromResource(() => ItemNames.MossSwordMaceSpear)),
        new(MossMerchantItemConstants.MossStaff, () => LocalizedString.FromResource(() => ItemNames.MossStaff)),
        new(MossMerchantItemConstants.MossBowCrossbow, () => LocalizedString.FromResource(() => ItemNames.MossBowCrossbow)),
        new(MossMerchantItemConstants.MossScepter, () => LocalizedString.FromResource(() => ItemNames.MossScepter)),
        new(MossMerchantItemConstants.MossStick, () => LocalizedString.FromResource(() => ItemNames.MossStick)),
    ];

    private static readonly NameCorrection[] RewardNameCorrections =
    [
        new(MossMerchantItemConstants.Brova, () => LocalizedString.FromResource(() => ItemNames.Beuroba), "Beuroba"),
        new(MossMerchantItemConstants.AileenBow, () => LocalizedString.FromResource(() => ItemNames.AirLynBow), "Air Lyn Bow"),
        new(MossMerchantItemConstants.StrikerScepter, () => LocalizedString.FromResource(() => ItemNames.StrykerScepter), "Stryker Scepter"),
    ];

    /// <summary>
    /// Initializes a new instance of the <see cref="MossMerchantItems"/> class.
    /// </summary>
    /// <param name="context">The persistence context.</param>
    /// <param name="gameConfiguration">The game configuration.</param>
    public MossMerchantItems(IContext context, GameConfiguration gameConfiguration)
        : base(context, gameConfiguration)
    {
    }

    /// <inheritdoc />
    public override void Initialize() => this.CreateOrUpdate();

    /// <summary>
    /// Creates the missing shop items and corrects obsolete names of rare rewards.
    /// </summary>
    /// <returns>The existing and created item definitions.</returns>
    internal IReadOnlyList<ItemDefinition> CreateOrUpdate()
    {
        var items = new List<ItemDefinition>(Definitions.Length);
        foreach (var definition in Definitions)
        {
            var item = this.GameConfiguration.Items.FirstOrDefault(i => i.Group == definition.Identifier.Group && i.Number == definition.Identifier.Number);
            if (item is null)
            {
                item = this.CreateItem(definition.Identifier, definition.NameFactory());
                this.GameConfiguration.Items.Add(item);
            }

            items.Add(item);
        }

        foreach (var correction in RewardNameCorrections)
        {
            if (this.GameConfiguration.Items.FirstOrDefault(i => i.Group == correction.Identifier.Group && i.Number == correction.Identifier.Number) is { } item)
            {
                CorrectName(item, correction.NameFactory, correction.ObsoleteNames);
            }
        }

        return items;
    }

    /// <summary>
    /// Creates the store of the moss merchant.
    /// </summary>
    /// <param name="npcNumber">The number of the merchant NPC.</param>
    /// <returns>The created store.</returns>
    internal ItemStorage CreateStore(short npcNumber)
    {
        var store = this.Context.CreateNew<ItemStorage>();
        store.SetGuid(npcNumber);

        var itemHelper = new ItemHelper(this.Context, this.GameConfiguration);
        for (var i = 0; i < Definitions.Length; i++)
        {
            var identifier = Definitions[i].Identifier;
            store.Items.Add(itemHelper.CreateItem(GetStoreSlot(i), (byte)identifier.Number!.Value, identifier.Group, StoreItemStackSize, StoreItemLevel));
        }

        return store;
    }

    /// <summary>
    /// Gets the slot of the shop item with the specified index.
    /// </summary>
    private static byte GetStoreSlot(int index)
    {
        var row = (index / ItemsPerShopRow) * ItemHeight;
        var column = (index % ItemsPerShopRow) * ItemWidth;
        return (byte)((row * ShopColumns) + column);
    }

    /// <summary>
    /// Sets the canonical name if the item has none or a known obsolete one.
    /// </summary>
    private static void CorrectName(ItemDefinition item, Func<LocalizedString> nameFactory, IReadOnlyCollection<string> obsoleteNames)
    {
        var currentName = item.Name.ValueInNeutralLanguage;
        if (string.IsNullOrEmpty(currentName) || obsoleteNames.Contains(currentName))
        {
            item.Name = nameFactory();
        }
    }

    private ItemDefinition CreateItem(ItemIdentifier identifier, LocalizedString name)
    {
        var item = this.Context.CreateNew<ItemDefinition>();
        item.SetGuid(identifier.Group, identifier.Number!.Value);
        item.Group = identifier.Group;
        item.Number = identifier.Number.Value;
        item.Name = name;
        item.DropsFromMonsters = false;
        item.Durability = ItemDurability;
        item.Width = ItemWidth;
        item.Height = ItemHeight;
        return item;
    }

    /// <summary>
    /// The canonical name of an equippable item, together with the obsolete names which are replaced by it.
    /// </summary>
    private sealed record NameCorrection(ItemIdentifier Identifier, Func<LocalizedString> NameFactory, params string[] ObsoleteNames);

    /// <summary>
    /// An item of the moss merchant shop.
    /// </summary>
    private sealed record ShopItemDefinition(ItemIdentifier Identifier, Func<LocalizedString> NameFactory);
}
