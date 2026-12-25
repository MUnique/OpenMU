// <copyright file="PanelPage.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Services;

/// <summary>
/// A page of the panel which can be found by the global search.
/// </summary>
/// <param name="Url">The relative url.</param>
/// <param name="GetCaption">The function which gets the caption in the current language.</param>
/// <param name="Policy">The policy which is required to use the page; <c>null</c>, if every user can use it.</param>
/// <param name="IsAvailable">The function which determines if the page is available in this deployment.</param>
public sealed record PanelPage(string Url, Func<string> GetCaption, string? Policy, Func<IServiceProvider, bool>? IsAvailable = null);
