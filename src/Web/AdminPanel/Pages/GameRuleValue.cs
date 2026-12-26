// <copyright file="GameRuleValue.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Pages;

/// <summary>
/// An editable value of the <see cref="GameRules"/> page.
/// </summary>
/// <param name="name">The name, which is unique on the page.</param>
/// <param name="caption">The caption.</param>
/// <param name="description">The description.</param>
/// <param name="type">The type of the value.</param>
/// <param name="text">The JSON text of the current value, without quotes.</param>
public sealed class GameRuleValue(string name, string caption, string? description, Type type, string text)
{
    private readonly string _original = text;

    /// <summary>
    /// Gets the name.
    /// </summary>
    public string Name => name;

    /// <summary>
    /// Gets the identifier of the input.
    /// </summary>
    public string Id => $"rule-{name}";

    /// <summary>
    /// Gets the caption.
    /// </summary>
    public string Caption => caption;

    /// <summary>
    /// Gets the description.
    /// </summary>
    public string? Description => description;

    /// <summary>
    /// Gets a value indicating whether it's a switch.
    /// </summary>
    public bool IsBoolean => type == typeof(bool);

    /// <summary>
    /// Gets a value indicating whether it's a number.
    /// </summary>
    public bool IsNumber => type != typeof(bool) && type != typeof(TimeSpan) && type != typeof(string);

    /// <summary>
    /// Gets or sets the edited text.
    /// </summary>
    public string Text { get; set; } = text;

    /// <summary>
    /// Gets a value indicating whether the value was edited.
    /// </summary>
    public bool IsChanged => this.Text.Trim() != this._original;
}
