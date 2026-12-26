// <copyright file="SocketBonusExtensions.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using MUnique.OpenMU.DataModel.Configuration.Items;

/// <summary>
/// Extensions for the bonus option of socket items.
/// </summary>
public static class SocketBonusExtensions
{
    /// <summary>
    /// Gets the bonus option which fits to the elements of the first three seed spheres of an item.
    /// </summary>
    /// <param name="socketItem">The socket item.</param>
    /// <returns>The bonus option; <c>null</c>, if the elements don't form a pattern with a bonus.</returns>
    public static IncreasableItemOption? GetPossibleSocketBonusOption(this Item socketItem)
    {
        socketItem.ThrowNotInitializedProperty(socketItem.Definition is null, nameof(socketItem.Definition));

        var possibleBonusOptions = socketItem.Definition.PossibleItemOptions
            .FirstOrDefault(p => p.PossibleOptions.Any(o => o.OptionType == ItemOptionTypes.SocketBonusOption));

        if (possibleBonusOptions is null)
        {
            return null;
        }

        var options = socketItem.ItemOptions
            .Where(link => link.ItemOption?.OptionType == ItemOptionTypes.SocketOption && link.Index < 3)
            .OrderBy(link => link.Index)
            .Select(link => link.ItemOption!)
            .Distinct()
            .ToList();

        if (options.Count < 3)
        {
            return null;
        }

        /* About the numbers:
            0   Attack +11
            1   Skill Attack Increase +11
            2   Attack/Wiz +5
            3   Skill Attack Increase +11
            4   Defense Increase +24
            5   Max Life +29
         */
        if (options[0].SubOptionType == (int)SocketSubOptionType.Fire
            && options[1].SubOptionType == (int)SocketSubOptionType.Lightning
            && options[2].SubOptionType == (int)SocketSubOptionType.Ice)
        {
            return possibleBonusOptions.PossibleOptions.OrderBy(p => p.Number).FirstOrDefault();
        }

        if (options[0].SubOptionType == (int)SocketSubOptionType.Lightning
            && options[1].SubOptionType == (int)SocketSubOptionType.Ice
            && options[2].SubOptionType == (int)SocketSubOptionType.Fire)
        {
            return possibleBonusOptions.PossibleOptions.OrderBy(p => p.Number).LastOrDefault();
        }

        if (options[0].SubOptionType == (int)SocketSubOptionType.Water
            && options[1].SubOptionType == (int)SocketSubOptionType.Earth
            && options[2].SubOptionType == (int)SocketSubOptionType.Wind)
        {
            return possibleBonusOptions.PossibleOptions.OrderBy(p => p.Number).FirstOrDefault();
        }

        if (options[0].SubOptionType == (int)SocketSubOptionType.Earth
            && options[1].SubOptionType == (int)SocketSubOptionType.Wind
            && options[2].SubOptionType == (int)SocketSubOptionType.Water)
        {
            return possibleBonusOptions.PossibleOptions.OrderBy(p => p.Number).LastOrDefault();
        }

        return null;
    }
}
