// <copyright file="PlugInOrderAttribute.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.PlugIns;

/// <summary>
/// Defines the position of a plugin within its plugin point, relative to the other plugins of the
/// same point.
/// </summary>
/// <remarks>
/// A plugin point executes its active plugins in ascending order. Plugins without this attribute
/// run at <see cref="DefaultOrder"/>, in the order in which they were registered. A negative value
/// makes a plugin run before them, a positive value after them. Use it when a plugin depends on the
/// state which another plugin of the same point prepares.
/// </remarks>
[AttributeUsage(AttributeTargets.Class)]
public class PlugInOrderAttribute : Attribute
{
    /// <summary>
    /// The order of the plugins which don't define one.
    /// </summary>
    public const int DefaultOrder = 0;

    /// <summary>
    /// Initializes a new instance of the <see cref="PlugInOrderAttribute"/> class.
    /// </summary>
    /// <param name="order">The order within the plugin point; lower values run first.</param>
    public PlugInOrderAttribute(int order)
    {
        this.Order = order;
    }

    /// <summary>
    /// Gets the order within the plugin point; lower values run first.
    /// </summary>
    public int Order { get; }
}
