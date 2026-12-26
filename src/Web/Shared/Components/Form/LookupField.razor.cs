// <copyright file="LookupField.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Shared.Components.Form;

using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Web.Shared.Services;

/// <summary>
/// Lookup-Field which allows to select an object of the specified <typeparamref name="TObject"/>.
/// </summary>
/// <typeparam name="TObject">The type of the object.</typeparam>
public partial class LookupField<TObject>
    where TObject : class
{
    /// <summary>
    /// Gets or sets the label which should be displayed. If it's not explicitly provided, the component shows the
    /// Name defined in the <see cref="DisplayAttribute"/>. If there is no Name in a <see cref="DisplayAttribute"/>, it shows the property name instead.
    /// Pass an empty string to show no label at all, e.g. when a table column header already labels the field.
    /// </summary>
    [Parameter]
    public string? Label { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether all available options should be displayed when the field receives focus.
    /// </summary>
    [Parameter]
    public bool ShowAllOnFocus { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the compact size variant should be used.
    /// </summary>
    [Parameter]
    public bool Small { get; set; }

    /// <summary>
    /// Gets or sets the persistence context.
    /// </summary>
    [CascadingParameter]
    public IContext PersistenceContext { get; set; } = null!;

    /// <summary>
    /// Gets or sets the lookup controller.
    /// </summary>
    [Inject]
    public ILookupController LookupController { get; set; } = null!;

    /// <summary>
    /// Gets or sets the explicit lookup controller which should be used instead
    /// of the injected <see cref="LookupController"/>.
    /// </summary>
    [Parameter]
    public ILookupController? ExplicitLookupController { get; set; }

    /// <summary>
    /// Gets or sets the caption factory.
    /// </summary>
    [Parameter]
    public Func<TObject, string> CaptionFactory { get; set; } = obj => obj.GetName();

    private ILookupController EffectiveLookupController => this.ExplicitLookupController ?? this.LookupController;

    /// <inheritdoc />
    protected override bool TryParseValueFromString(
        string? value,
        [MaybeNullWhen(false)] out TObject result,
        [NotNullWhen(false)] out string? validationErrorMessage)
    {
        throw new NotImplementedException();
    }
}