// <copyright file="NavMenuGroupLink.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Components.Layout;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using MUnique.OpenMU.Web.Shared.Services;

/// <summary>
/// A link of a <see cref="NavMenuGroup"/>.
/// </summary>
public partial class NavMenuGroupLink
{
    /// <summary>
    /// Gets or sets the relative address of the page.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public string Href { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets a value which defines when the link is shown as the current one.
    /// </summary>
    [Parameter]
    public NavLinkMatch Match { get; set; }

    /// <summary>
    /// Gets or sets the caption.
    /// </summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    [CascadingParameter]
    private NavMenuGroup Group { get; set; } = null!;

    [Inject]
    private NavigationHistory NavigationHistory { get; set; } = null!;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        base.OnInitialized();
        this.Group.AddLink(this.Href);
    }
}
