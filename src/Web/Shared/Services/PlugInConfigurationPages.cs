// <copyright file="PlugInConfigurationPages.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Shared.Services;

using System.Diagnostics.CodeAnalysis;
using MUnique.OpenMU.GameLogic.PlugIns.InitialItems;

/// <summary>
/// Maps plug-in types to the dedicated admin panel pages which edit their custom configuration.
/// Plug-ins without a dedicated page are configured in the generic modal dialog.
/// </summary>
public static class PlugInConfigurationPages
{
    /// <summary>
    /// The route of the page which edits the configuration of the <see cref="InitialItemsPlugIn"/>.
    /// </summary>
    private const string InitialItems = "plugins/initial-items";

    private static readonly Dictionary<Guid, string> Pages = new()
    {
        [typeof(InitialItemsPlugIn).GUID] = InitialItems,
    };

    /// <summary>
    /// Tries to get the route of the dedicated configuration page of a plug-in.
    /// </summary>
    /// <param name="plugInTypeId">The identifier of the plug-in type.</param>
    /// <param name="route">The route of the page, if registered.</param>
    /// <returns><c>true</c> if the plug-in has a dedicated page; otherwise, <c>false</c>.</returns>
    public static bool TryGetPage(Guid plugInTypeId, [NotNullWhen(true)] out string? route)
    {
        return Pages.TryGetValue(plugInTypeId, out route);
    }
}
