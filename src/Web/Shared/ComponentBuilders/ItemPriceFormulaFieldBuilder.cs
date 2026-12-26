// <copyright file="ItemPriceFormulaFieldBuilder.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Shared.ComponentBuilders;

using System.Reflection;
using Microsoft.AspNetCore.Components.Rendering;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.Web.Shared.Components.Form;
using MUnique.OpenMU.Web.Shared.Services;

/// <summary>
/// A <see cref="IComponentBuilder"/> for the <see cref="ItemPriceDefinition.BasePriceFormula"/>.
/// </summary>
public class ItemPriceFormulaFieldBuilder : BaseComponentBuilder, IComponentBuilder
{
    /// <inheritdoc/>
    public bool IsFullWidth(PropertyInfo propertyInfo) => true;

    /// <inheritdoc/>
    public int BuildComponent(object model, PropertyInfo propertyInfo, RenderTreeBuilder treeBuilder, int currentIndex, IChangeNotificationService notificationService)
        => this.BuildField<string, ItemPriceFormulaField>(model, propertyInfo, treeBuilder, currentIndex, notificationService);

    /// <inheritdoc/>
    public bool CanBuildComponent(PropertyInfo propertyInfo)
        => propertyInfo.Name == nameof(ItemPriceDefinition.BasePriceFormula)
           && propertyInfo.DeclaringType == typeof(ItemPriceDefinition);
}
