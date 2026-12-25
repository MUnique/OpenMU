// <copyright file="ItemRegistrationDataSource.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.PlugIns;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.PlugIns.ItemRegistration;

/// <summary>
/// Defines the default data of the <see cref="ItemRegistrationFeaturePlugIn"/>: the attributes which count the
/// registered Renas of a character.
/// </summary>
internal sealed class ItemRegistrationDataSource : IPlugInDataSource
{
    private const short GoldenArcherNumber = 236;

    /// <inheritdoc />
    public Guid PlugInId => typeof(ItemRegistrationFeaturePlugIn).GUID;

    /// <inheritdoc />
    public int DataVersion => 1;

    /// <inheritdoc />
    public bool IsApplicable(GameConfiguration configuration)
    {
        return configuration.Monsters.Any(monster => monster.Number == GoldenArcherNumber);
    }

    /// <inheritdoc />
    public ValueTask DefineAsync(IPlugInDataScope scope)
    {
        PlugInDataDefaults.EnsureAttribute(scope, Stats.RegisteredRenas);
        PlugInDataDefaults.EnsureAttribute(scope, Stats.TotalRegisteredRenas);
        return default;
    }
}
