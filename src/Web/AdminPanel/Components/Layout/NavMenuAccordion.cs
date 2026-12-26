// <copyright file="NavMenuAccordion.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Components.Layout;

/// <summary>
/// Keeps track of the open <see cref="NavMenuGroup"/> of the <see cref="NavMenu"/>, because only one is open at a time.
/// </summary>
internal sealed class NavMenuAccordion
{
    /// <summary>
    /// Gets the open group, or <c>null</c> if all are closed.
    /// </summary>
    public NavMenuGroup? OpenGroup { get; private set; }

    /// <summary>
    /// Opens the group and closes the previously opened one.
    /// </summary>
    /// <param name="group">The group, or <c>null</c> to close all.</param>
    public void Open(NavMenuGroup? group)
    {
        if (this.OpenGroup == group)
        {
            return;
        }

        var previous = this.OpenGroup;
        this.OpenGroup = group;
        previous?.Refresh();
        group?.Refresh();
    }

    /// <summary>
    /// Forgets a group which is removed from the menu.
    /// </summary>
    /// <param name="group">The removed group.</param>
    public void Remove(NavMenuGroup group)
    {
        if (this.OpenGroup == group)
        {
            this.OpenGroup = null;
        }
    }
}
