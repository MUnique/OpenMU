// -----------------------------------------------------------------------
// <copyright file="BlessJewelConsumeHandlerPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>
// -----------------------------------------------------------------------

namespace MUnique.OpenMU.GameLogic.PlayerActions.ItemConsumeActions;

using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Consume handler for upgrading items up to level 6 using the Jewel of Bless.
/// </summary>
[Guid("E95A0292-B3B4-4E8C-AC5A-7F3DB4F01A37")]
[PlugIn]
[Display(Name = nameof(PlugInResources.BlessJewelConsumeHandlerPlugIn_Name), Description = nameof(PlugInResources.BlessJewelConsumeHandlerPlugIn_Description), ResourceType = typeof(PlugInResources))]
public class BlessJewelConsumeHandlerPlugIn : UpgradeItemLevelJewelConsumeHandlerPlugIn<BlessJewelConsumeHandlerPlugInConfiguration>, IPlugInConfigurationDefaultsProvider
{
    /// <inheritdoc />
    public override ItemIdentifier Key => ItemConstants.JewelOfBless;

    /// <inheritdoc />
    public override object CreateDefaultConfig()
    {
        return new BlessJewelConsumeHandlerPlugInConfiguration
        {
            MaximumLevel = 5,
            MinimumLevel = 0,
            SuccessRatePercentage = 100,
            SuccessRateBonusWithLuckPercentage = 0,
            ResetToLevel0WhenFailMinLevel = 0,
        };
    }

    /// <inheritdoc />
    public object CreateDefaultConfiguration(GameConfiguration configuration)
    {
        var result = (BlessJewelConsumeHandlerPlugInConfiguration)this.CreateDefaultConfig();
        if (configuration.Items.FirstOrDefault(item => item is { Group: 13, Number: 37 }) is { } fenrir)
        {
            result.RepairTargetItems.Add(fenrir);
        }

        return result;
    }

    /// <inheritdoc/>
    protected override bool ModifyItem(Item item, IContext persistenceContext)
    {
        if (this.Configuration?.RepairTargetItems.Contains(item.Definition!) is true
            && item.Durability() < item.GetMaximumDurabilityOfOnePiece())
        {
            item.Durability = item.GetMaximumDurabilityOfOnePiece();
            return true;
        }

        return base.ModifyItem(item, persistenceContext);
    }
}