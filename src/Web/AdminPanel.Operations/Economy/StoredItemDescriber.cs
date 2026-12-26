// <copyright file="StoredItemDescriber.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Economy;

using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.Economy;
using MUnique.OpenMU.Web.AdminPanel.Operations.Characters;

/// <summary>Describes stored items with the names of the configuration.</summary>
internal sealed class StoredItemDescriber
{
    private readonly Dictionary<Guid, ItemDefinition> _definitions;
    private readonly Dictionary<Guid, IncreasableItemOption> _options;
    private readonly Dictionary<Guid, ItemOfItemSet> _setItems;

    /// <summary>Initializes a new instance of the <see cref="StoredItemDescriber"/> class.</summary>
    /// <param name="configuration">The game configuration.</param>
    public StoredItemDescriber(GameConfiguration configuration)
    {
        this._definitions = configuration.Items.ToDictionary(item => item.GetId());
        this._setItems = configuration.ItemSetGroups.SelectMany(set => set.Items).DistinctBy(item => item.GetId()).ToDictionary(item => item.GetId());
        this._options = configuration.ItemOptions.SelectMany(definition => definition.PossibleOptions)
            .Concat(this._setItems.Values.Select(item => item.BonusOption).OfType<IncreasableItemOption>())
            .DistinctBy(option => option.GetId())
            .ToDictionary(option => option.GetId());
    }

    /// <summary>Describes an item.</summary>
    /// <param name="stored">The stored item.</param>
    /// <returns>The described item.</returns>
    public HeldItem Describe(StoredItem stored)
    {
        var item = new TemporaryItem
        {
            Definition = this._definitions.GetValueOrDefault(stored.DefinitionId),
            Level = stored.Level,
            Durability = stored.Durability,
            HasSkill = stored.HasSkill,
            SocketCount = stored.SocketCount,
        };
        foreach (var option in stored.Options)
        {
            if (this._options.TryGetValue(option.OptionId, out var itemOption))
            {
                item.ItemOptions.Add(new ItemOptionLink { ItemOption = itemOption, Level = option.Level, Index = option.Index });
            }
        }

        foreach (var id in stored.SetItemIds)
        {
            if (this._setItems.TryGetValue(id, out var setItem))
            {
                item.ItemSetGroups.Add(setItem);
            }
        }

        return new HeldItem(stored.Id, ItemDescription.Create(item), stored.LoginName, stored.CharacterName, stored.Place, stored.Slot, item.IsStackable() ? (int)stored.Durability : null);
    }
}
