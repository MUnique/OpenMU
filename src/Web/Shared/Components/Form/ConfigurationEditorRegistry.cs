// <copyright file="ConfigurationEditorRegistry.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Shared.Components.Form;

using System.Diagnostics.CodeAnalysis;
using MUnique.OpenMU.GameLogic.PlugIns.MossMerchant;

/// <summary>
/// Maps custom plug-in configuration types to their dedicated Blazor editor components.
/// </summary>
internal static class ConfigurationEditorRegistry
{
    private static readonly Dictionary<Type, Type> Editors = new()
    {
        [typeof(MossMerchantConfiguration)] = typeof(MossMerchantRewardsSection),
    };

    /// <summary>
    /// Tries to get the editor component type for the specified configuration type.
    /// </summary>
    /// <param name="configurationType">The configuration type.</param>
    /// <param name="editorComponentType">The editor component type, if registered.</param>
    /// <returns><c>true</c> if an editor component is registered; otherwise, <c>false</c>.</returns>
    public static bool TryGetEditor(Type configurationType, [NotNullWhen(true)] out Type? editorComponentType)
    {
        return Editors.TryGetValue(configurationType, out editorComponentType);
    }
}
