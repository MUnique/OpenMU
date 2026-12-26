// <copyright file="ItemRegistrationDataSource.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.PlugIns;

using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.PlugIns.ItemRegistration;

/// <summary>
/// Defines the default data of the <see cref="ItemRegistrationFeaturePlugIn"/>: the attributes which count the
/// registered Renas of a character.
/// </summary>
internal sealed class ItemRegistrationDataSource : IPlugInDataSource
{
    /// <inheritdoc />
    public Guid PlugInId => typeof(ItemRegistrationFeaturePlugIn).GUID;

    /// <inheritdoc />
    public int DataVersion => 1;

    /// <inheritdoc />
    public bool IsApplicable(PlugInDataContext context)
    {
        // The Golden Archer NPC was introduced in version 0.94, so the feature exists in 0.95d and all later versions.
        return context.InitializationKey == Version095d.DataInitialization.Id
            || context.InitializationKey == Version097k.DataInitialization.Id
            || context.InitializationKey == VersionSeasonSix.DataInitialization.Id;
    }

    /// <inheritdoc />
    public ValueTask DefineAsync(IPlugInDataScope scope)
    {
        PlugInDataDefaults.EnsureAttribute(scope, Stats.RegisteredRenas);
        PlugInDataDefaults.EnsureAttribute(scope, Stats.TotalRegisteredRenas);
        return default;
    }
}
