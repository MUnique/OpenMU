// <copyright file="MossMerchantRewardsSection.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Shared.Components.Form;

using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;
using MUnique.OpenMU.GameLogic.PlugIns.MossMerchant;
using PlugInResources = MUnique.OpenMU.GameLogic.Properties.PlugInResources;

/// <summary>
/// The section which edits the price, the default values and the rewards of the moss merchant.
/// </summary>
public partial class MossMerchantRewardsSection : ComponentBase, IDisposable
{
    private EditContext? _defaultsContext;
    private EditContext? _subscribedParentContext;
    private ValidationMessageStore? _parentMessageStore;
    private MossMerchantConfiguration? _initializedConfiguration;
    private int _resetCount;

    /// <summary>
    /// Gets or sets the configuration which is edited.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public MossMerchantConfiguration Configuration { get; set; } = null!;

    [CascadingParameter]
    private EditContext? ParentEditContext { get; set; }

    [Inject]
    private IJSRuntime JavaScript { get; set; } = null!;

    private string DefaultsKey => $"defaults-{this._resetCount}";

    private string RewardGroupsKey => $"rewards-{this._resetCount}";

    /// <inheritdoc />
    public void Dispose()
    {
        if (this._subscribedParentContext is not null)
        {
            this._subscribedParentContext.OnValidationRequested -= this.OnParentValidationRequested;
            this._subscribedParentContext = null;
        }
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (!ReferenceEquals(this._initializedConfiguration, this.Configuration))
        {
            this._initializedConfiguration = this.Configuration;
            this._defaultsContext = new EditContext(this.Configuration.Defaults);
        }

        if (!ReferenceEquals(this._subscribedParentContext, this.ParentEditContext))
        {
            if (this._subscribedParentContext is not null)
            {
                this._subscribedParentContext.OnValidationRequested -= this.OnParentValidationRequested;
            }

            this._subscribedParentContext = this.ParentEditContext;
            if (this._subscribedParentContext is not null)
            {
                this._parentMessageStore = new ValidationMessageStore(this._subscribedParentContext);
                this._subscribedParentContext.OnValidationRequested += this.OnParentValidationRequested;
            }
            else
            {
                this._parentMessageStore = null;
            }
        }
    }

    private void OnParentValidationRequested(object? sender, ValidationRequestedEventArgs e)
    {
        if (this._parentMessageStore is null || this._subscribedParentContext is null)
        {
            return;
        }

        this._parentMessageStore.Clear();
        var results = new List<ValidationResult>();
        if (!Validator.TryValidateObject(this.Configuration.Defaults, new ValidationContext(this.Configuration.Defaults), results, validateAllProperties: true))
        {
            foreach (var result in results)
            {
                var fieldName = result.MemberNames.FirstOrDefault() ?? nameof(MossMerchantConfiguration.Defaults);
                this._parentMessageStore.Add(new FieldIdentifier(this.Configuration.Defaults, fieldName), result.ErrorMessage ?? "Invalid value.");
            }
        }

        this._subscribedParentContext.NotifyValidationStateChanged();
    }

    private async Task OnResetToDefaultsAsync()
    {
        if (!await this.JavaScript.InvokeAsync<bool>("window.confirm", PlugInResources.MossMerchantConfiguration_ResetQuestion).ConfigureAwait(true))
        {
            return;
        }

        var defaults = MossMerchantConfiguration.CreateWithDefaults();
        this.Configuration.Price = defaults.Price;
        this.Configuration.Defaults = defaults.Defaults;
        this.Configuration.RewardGroups = defaults.RewardGroups;
        this._defaultsContext = new EditContext(this.Configuration.Defaults);
        this._resetCount++;
    }
}
