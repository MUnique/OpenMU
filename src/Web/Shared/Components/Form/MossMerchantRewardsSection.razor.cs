// <copyright file="MossMerchantRewardsSection.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Shared.Components.Form;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;
using MUnique.OpenMU.GameLogic.PlugIns.MossMerchant;
using PlugInResources = MUnique.OpenMU.GameLogic.Properties.PlugInResources;

/// <summary>
/// The section which edits the price, the default values and the rewards of the moss merchant.
/// </summary>
public partial class MossMerchantRewardsSection : ComponentBase
{
    private EditContext? _defaultsContext;
    private MossMerchantConfiguration? _initializedConfiguration;
    private int _resetCount;

    /// <summary>
    /// Gets or sets the configuration which is edited.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public MossMerchantConfiguration Configuration { get; set; } = null!;

    [Inject]
    private IJSRuntime JavaScript { get; set; } = null!;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (!ReferenceEquals(this._initializedConfiguration, this.Configuration))
        {
            this._initializedConfiguration = this.Configuration;
            this._defaultsContext = new EditContext(this.Configuration.Defaults);
        }
    }

    private async Task OnResetToDefaultsAsync()
    {
        if (!await this.JavaScript.InvokeAsync<bool>("window.confirm", PlugInResources.MossMerchantConfiguration_ResetQuestion).ConfigureAwait(true))
        {
            return;
        }

        var defaults = new MossMerchantConfiguration();
        this.Configuration.Price = defaults.Price;
        this.Configuration.Defaults = defaults.Defaults;
        this.Configuration.RewardGroups = defaults.RewardGroups;
        this._defaultsContext = new EditContext(this.Configuration.Defaults);
        this._resetCount++;
    }
}
