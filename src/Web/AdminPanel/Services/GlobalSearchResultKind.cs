// <copyright file="GlobalSearchResultKind.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Services;

/// <summary>
/// The kinds of the results of the global search, in the order in which they are shown.
/// </summary>
public enum GlobalSearchResultKind
{
    /// <summary>A page of the panel.</summary>
    Page,

    /// <summary>An account.</summary>
    Account,

    /// <summary>A character.</summary>
    Character,

    /// <summary>A guild.</summary>
    Guild,

    /// <summary>An item definition.</summary>
    Item,

    /// <summary>An object or property of the configuration.</summary>
    Configuration,
}
