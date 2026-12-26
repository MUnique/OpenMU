// <copyright file="NavMenuGroup.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Components.Layout;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;

/// <summary>
/// A collapsible group of links in the <see cref="NavMenu"/>. It opens by itself when one of its pages is shown.
/// </summary>
public partial class NavMenuGroup : IDisposable
{
    private const string EditPagePrefix = "edit-config/";

    private const string GridPagePrefix = "edit-config-grid/";

    private readonly HashSet<string> _links = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Gets or sets the title.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public string Title { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the css class of the icon.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public string Icon { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the content which is shown beside the title while the group is closed.
    /// </summary>
    [Parameter]
    public RenderFragment? ClosedBadge { get; set; }

    /// <summary>
    /// Gets or sets the links of the group, see <see cref="NavMenuGroupLink"/>.
    /// </summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    [CascadingParameter]
    private NavMenuAccordion Accordion { get; set; } = null!;

    [Inject]
    private NavigationManager NavigationManager { get; set; } = null!;

    private bool IsOpen => this.Accordion.OpenGroup == this;

    /// <inheritdoc />
    public void Dispose()
    {
        this.NavigationManager.LocationChanged -= this.OnLocationChanged;
        this.Accordion.Remove(this);
    }

    /// <summary>
    /// Determines whether the page belongs to the link, i.e. it's the linked page or one below it.
    /// </summary>
    /// <param name="path">The path of the page, relative to the base address.</param>
    /// <param name="href">The relative address of the link.</param>
    /// <returns><c>true</c>, if the page belongs to the link; otherwise, <c>false</c>.</returns>
    internal static bool IsPageOfLink(string path, string href)
    {
        path = path.Split(['?', '#'], 2)[0];

        // The menu links to the list of the objects, whose edit pages have another address.
        if (path.StartsWith(EditPagePrefix, StringComparison.OrdinalIgnoreCase)
            && href.StartsWith(GridPagePrefix, StringComparison.OrdinalIgnoreCase))
        {
            path = GridPagePrefix + path[EditPagePrefix.Length..];
        }

        return $"{path.TrimEnd('/')}/".StartsWith($"{href.TrimEnd('/')}/", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Adds a link to the group, and opens the group if the current page belongs to the link.
    /// </summary>
    /// <param name="href">The relative address of the link.</param>
    internal void AddLink(string href)
    {
        if (this._links.Add(href) && IsPageOfLink(this.GetCurrentPath(), href))
        {
            this.Accordion.Open(this);
        }
    }

    /// <summary>
    /// Renders the group again after it was opened or closed.
    /// </summary>
    internal void Refresh() => this.StateHasChanged();

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        base.OnInitialized();
        this.NavigationManager.LocationChanged += this.OnLocationChanged;
    }

    private string GetCurrentPath() => this.NavigationManager.ToBaseRelativePath(this.NavigationManager.Uri);

    private void OnLocationChanged(object? sender, LocationChangedEventArgs e)
    {
        var path = this.GetCurrentPath();
        if (this._links.Any(href => IsPageOfLink(path, href)))
        {
            this.Accordion.Open(this);
        }
    }

    private void Toggle() => this.Accordion.Open(this.IsOpen ? null : this);
}
