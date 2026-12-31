// <copyright file="MountSeedSphereCrafting.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Craftings;

using MUnique.OpenMU.DataModel.Configuration.ItemCrafting;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;
using MUnique.OpenMU.GameLogic.Views.NPC;

/// <summary>
/// Crafting to mount a seed sphere on a socket item.
/// </summary>
public class MountSeedSphereCrafting : SimpleItemCraftingHandler
{
    /// <summary>
    /// Initializes a new instance of the <see cref="MountSeedSphereCrafting"/> class.
    /// </summary>
    /// <param name="settings">The settings.</param>
    public MountSeedSphereCrafting(SimpleCraftingSettings settings)
        : this(settings, Rand.GetRandomizer())
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MountSeedSphereCrafting"/> class.
    /// </summary>
    /// <param name="settings">The settings.</param>
    /// <param name="randomizer">The randomizer which decides the random outcomes.</param>
    internal MountSeedSphereCrafting(SimpleCraftingSettings settings, IRandomizer randomizer)
        : base(settings, randomizer)
    {
    }

    /// <summary>
    /// Gets the reference to the mounting seed sphere which must be specified in the <see cref="ItemCraftingRequiredItem.Reference"/>.
    /// </summary>
    public static byte SeedSphereReference { get; } = 0x77;

    /// <summary>
    /// Gets the reference to the socket item which must be specified in the <see cref="ItemCraftingRequiredItem.Reference"/>.
    /// </summary>
    public static byte SocketItemReference { get; } = 0x88;

    /// <inheritdoc />
    /// <remarks>
    /// It wasn't written for more than one run, so it runs once.
    /// </remarks>
    protected override bool ChecksOnlyItsSettings => false;

    /// <inheritdoc />
    public override CraftingResult? TryGetRequiredItems(Player player, out IList<CraftingRequiredItemLink> items, out byte successRateByItems)
    {
        var result = base.TryGetRequiredItems(player, out items, out successRateByItems);
        if (result != default)
        {
            return result;
        }

        // We need to check, if the seed sphere can be mounted on the item.
        // Weapons: Fire, Lightning, Ice
        // Armors: Water, Earth, Wind
        var seedSphere = items.Single(i => i.ItemRequirement.Reference == SeedSphereReference).Items.Single();
        var socketItem = items.Single(i => i.ItemRequirement.Reference == SocketItemReference).Items.Single();
        seedSphere.ThrowNotInitializedProperty(seedSphere.Definition is null, nameof(seedSphere.Definition));
        socketItem.ThrowNotInitializedProperty(socketItem.Definition is null, nameof(socketItem.Definition));

        var seedOption = seedSphere.Definition.PossibleItemOptions.Single();
        if (socketItem.Definition.PossibleItemOptions.All(iod => iod != seedOption))
        {
            return CraftingResult.IncorrectMixItems;
        }

        return null;
    }

    /// <summary>
    /// Gets the level of the socket option for the specified seed sphere definition.
    /// </summary>
    /// <remarks>
    /// The item level of a seed sphere defines the kind of option (see <see cref="SeedSphereCrafting"/>),
    /// while the level of the option is defined by the sphere which was used to create the seed sphere.
    /// The seed spheres are ordered by their sphere level, with one seed sphere per seed type.
    /// </remarks>
    /// <param name="seedSphereDefinition">The seed sphere definition.</param>
    /// <returns>The level of the socket option, starting at 1.</returns>
    internal static int GetSphereLevel(ItemDefinition seedSphereDefinition)
    {
        return ((seedSphereDefinition.Number - SeedSphereCrafting.SeedSphereNumberStart) / SeedSphereCrafting.SeedTypes) + 1;
    }

    /// <inheritdoc />
    protected override async ValueTask<List<Item>> CreateOrModifyResultItemsAsync(IList<CraftingRequiredItemLink> requiredItems, Player player, byte socketSlot, byte successRate)
    {
        var seedSphere = requiredItems.Single(i => i.ItemRequirement.Reference == SeedSphereReference).Items.Single();
        var socketItem = requiredItems.Single(i => i.ItemRequirement.Reference == SocketItemReference).Items.Single();

        if (socketItem.SocketCount <= socketSlot)
        {
            throw new ArgumentException($"The item has no socket at slot {socketSlot}.");
        }

        if (socketItem.ItemOptions.Any(link => link.Index == socketSlot && link.ItemOption?.OptionType == ItemOptionTypes.SocketOption))
        {
            throw new ArgumentException("The socket of the item is not free.");
        }

        seedSphere.ThrowNotInitializedProperty(seedSphere.Definition is null, nameof(seedSphere.Definition));

        var sphereOption = player.PersistenceContext.CreateNew<ItemOptionLink>();
        sphereOption.ItemOption = seedSphere.Definition.PossibleItemOptions
            .SelectMany(o => o.PossibleOptions)
            .Single(o => o.OptionType == ItemOptionTypes.SocketOption
                         && o.Number == seedSphere.Level);
        sphereOption.Level = GetSphereLevel(seedSphere.Definition);
        sphereOption.Index = socketSlot;
        socketItem.ItemOptions.Add(sphereOption);

        var currentSocketOptionCount = socketItem.ItemOptions.Count(optionLink => optionLink.ItemOption?.OptionType == ItemOptionTypes.SocketOption);
        if (currentSocketOptionCount == 3
            && this.Randomizer.NextRandomBool(30)
            && socketItem.GetPossibleSocketBonusOption() is { } bonusOption)
        {
            var bonusOptionLink = player.PersistenceContext.CreateNew<ItemOptionLink>();
            bonusOptionLink.ItemOption = bonusOption;
            socketItem.ItemOptions.Add(bonusOptionLink);
        }

        return new List<Item> { socketItem };
    }
}
