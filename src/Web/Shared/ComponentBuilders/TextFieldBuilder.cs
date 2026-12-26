// <copyright file="TextFieldBuilder.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Shared.ComponentBuilders;

using System.Reflection;
using Microsoft.AspNetCore.Components.Rendering;
using MUnique.OpenMU.Web.Shared.Components.Form;
using MUnique.OpenMU.Web.Shared.Services;

/// <summary>
/// A <see cref="IComponentBuilder"/> for string fields.
/// </summary>
public class TextFieldBuilder : BaseComponentBuilder, IComponentBuilder
{
    /// <inheritdoc/>
    public int BuildComponent(object model, PropertyInfo propertyInfo, RenderTreeBuilder treeBuilder, int currentIndex, IChangeNotificationService notificationService) => this.BuildField<string, TextField>(model, propertyInfo, treeBuilder, currentIndex, notificationService);

    /// <inheritdoc/>
    public bool CanBuildComponent(PropertyInfo propertyInfo) => propertyInfo.PropertyType == typeof(string);

    /// <inheritdoc/>
    /// <remarks>Formulas are usually too long to be readable in a column.</remarks>
    public bool IsFullWidth(PropertyInfo propertyInfo) => propertyInfo.Name.EndsWith("Formula", StringComparison.Ordinal);
}