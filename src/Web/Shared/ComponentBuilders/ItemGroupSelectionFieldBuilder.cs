// <copyright file="ItemGroupSelectionFieldBuilder.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Shared.ComponentBuilders;

using System.Reflection;
using Microsoft.AspNetCore.Components.Rendering;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.Web.Shared.Components.Form;
using MUnique.OpenMU.Web.Shared.Services;

/// <summary>
/// A <see cref="IComponentBuilder"/> for lists of <see cref="ItemGroups"/> in the
/// <see cref="PlayerDropsItemAfterDeathPlugInConfiguration"/>.
/// </summary>
/// <remarks>
/// It matches <see cref="IList{T}"/> of <see cref="ItemGroups"/> declared within the
/// <see cref="PlayerDropsItemAfterDeathPlugInConfiguration"/> hierarchy instead of matching by property
/// name, so renames can't silently degrade the editor to a list of numbers, and unrelated
/// lists keep their generic editor.
/// </remarks>
public class ItemGroupSelectionFieldBuilder : BaseComponentBuilder, IComponentBuilder
{
    /// <inheritdoc/>
    public bool IsFullWidth(PropertyInfo propertyInfo) => true;

    /// <inheritdoc/>
    public int BuildComponent(object model, PropertyInfo propertyInfo, RenderTreeBuilder treeBuilder, int currentIndex, IChangeNotificationService notificationService)
        => this.BuildField<IList<ItemGroups>>(model, typeof(ItemGroupSelectionField), propertyInfo, treeBuilder, currentIndex, notificationService);

    /// <inheritdoc/>
    public bool CanBuildComponent(PropertyInfo propertyInfo)
        => propertyInfo.PropertyType == typeof(IList<ItemGroups>)
        && propertyInfo.DeclaringType is { } declaringType
        && typeof(PlayerDropsItemAfterDeathPlugInConfiguration).IsAssignableFrom(declaringType);
}
