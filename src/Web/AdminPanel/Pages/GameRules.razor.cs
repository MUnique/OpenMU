// <copyright file="GameRules.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Pages;

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Properties;
using MUnique.OpenMU.Web.AdminPanel.Services;
using MUnique.OpenMU.Web.Shared.Components.Toast;

/// <summary>
/// The page for the rates and the simple rules of the game configuration.
/// </summary>
public partial class GameRules : ComponentBase
{
    private const string MoneyRate = "money";
    private const string ServerRatePrefix = "server-";

    /// <summary>
    /// The fields of the game configuration which are safe to change without knowing its whole structure.
    /// </summary>
    private static readonly string[] RuleNames =
    [
        nameof(GameConfiguration.MaximumLevel),
        nameof(GameConfiguration.MaximumMasterLevel),
        nameof(GameConfiguration.MinimumMonsterLevelForMasterExperience),
        nameof(GameConfiguration.MaximumCharactersPerAccount),
        nameof(GameConfiguration.MaximumPartySize),
        nameof(GameConfiguration.MaximumInventoryMoney),
        nameof(GameConfiguration.MaximumVaultMoney),
        nameof(GameConfiguration.MaximumLetters),
        nameof(GameConfiguration.LetterSendPrice),
        nameof(GameConfiguration.MaximumItemOptionLevelDrop),
        nameof(GameConfiguration.ItemDropDuration),
        nameof(GameConfiguration.RecoveryInterval),
        nameof(GameConfiguration.PreventExperienceOverflow),
        nameof(GameConfiguration.ShouldDropMoney),
        nameof(GameConfiguration.ClampMoneyOnPickup),
        nameof(GameConfiguration.AreaSkillHitsPlayer),
    ];

    private List<GameRuleValue>? _rates;
    private List<GameRuleValue> _rules = [];
    private Guid _configurationId;
    private string? _error;
    private bool _isProcessing;

    [Inject]
    private ConfigurationTaskOperations Tasks { get; set; } = null!;

    [Inject]
    private ConfigurationWriteOperations Writes { get; set; } = null!;

    [Inject]
    private IDataSource<GameConfiguration> Configurations { get; set; } = null!;

    [Inject]
    private ReviewedChangeRunner Changes { get; set; } = null!;

    [Inject]
    private IToastService ToastService { get; set; } = null!;

    [Inject]
    private ILogger<GameRules> Logger { get; set; } = null!;

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            // The operations need the running circuit, which is absent during prerendering.
            await this.LoadAsync().ConfigureAwait(true);

            // It isn't rendered automatically after this method.
            this.StateHasChanged();
        }
    }

    private static GameRuleValue CreateValue(GameConfiguration configuration, string name)
    {
        var property = typeof(GameConfiguration).GetProperty(name)!;
        var type = typeof(GameConfiguration);
        return new GameRuleValue(name, type.GetPropertyCaption(name), type.GetPropertyDescription(name), property.PropertyType, JsonSerializer.SerializeToNode(property.GetValue(configuration))!.ToString());
    }

    private static GameRuleValue CreateRate(string name, string caption, JsonNode? value) => new(name, caption, null, typeof(float), value!.ToJsonString());

    private static JsonNode ToJson(GameRuleValue value)
    {
        var text = value.Text.Trim();
        if (value.IsBoolean)
        {
            return JsonValue.Create(text == "true");
        }

        return value.IsNumber ? JsonNode.Parse(decimal.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture))! : JsonValue.Create(text);
    }

    private async Task LoadAsync()
    {
        try
        {
            var rates = await this.Tasks.RatesGetAsync(default).ConfigureAwait(true);
            var configuration = await this.Configurations.GetOwnerAsync().ConfigureAwait(true);
            this._configurationId = rates["configurationId"]!.GetValue<Guid>();
            List<GameRuleValue> values =
            [
                CreateRate(nameof(GameConfiguration.ExperienceRate), typeof(GameConfiguration).GetPropertyCaption(nameof(GameConfiguration.ExperienceRate)), rates["experienceRate"]),
                CreateRate(nameof(GameConfiguration.MasterExperienceRate), typeof(GameConfiguration).GetPropertyCaption(nameof(GameConfiguration.MasterExperienceRate)), rates["masterExperienceRate"]),
            ];
            if (rates["moneyAmount"]!.AsArray() is [{ } money])
            {
                values.Add(CreateRate(MoneyRate, Resources.MoneyRate, money["value"]));
            }

            values.AddRange(rates["servers"]!.AsArray().Select(server => CreateRate(
                ServerRatePrefix + server!["serverId"],
                string.Format(Resources.ServerExperienceRate, server["description"]),
                server["experienceRate"])));
            this._rates = values;
            this._rules = RuleNames.Select(name => CreateValue(configuration, name)).ToList();
            this._error = null;
        }
        catch (Exception ex)
        {
            this.Logger.LogError(ex, "Error loading the game rules.");
            this._error = string.Format(Resources.UnexpectedErrorOccurred, ex.Message);
        }
    }

    private async Task SaveAsync()
    {
        var operations = new List<Func<bool, string?, ValueTask<JsonObject>>>();
        var captions = new List<string>();
        try
        {
            var patch = new JsonObject();
            foreach (var value in this._rates!.Concat(this._rules).Where(v => v.IsChanged))
            {
                var json = ToJson(value);
                if (value.Name == MoneyRate)
                {
                    captions.Add(value.Caption);
                    operations.Add((apply, token) => this.Tasks.RatesSetAsync(MoneyRate, (float)json, null, apply, token, default));
                }
                else if (value.Name.StartsWith(ServerRatePrefix, StringComparison.Ordinal))
                {
                    var serverId = int.Parse(value.Name[ServerRatePrefix.Length..], CultureInfo.InvariantCulture);
                    captions.Add(value.Caption);
                    operations.Add((apply, token) => this.Tasks.RatesSetAsync("experience", (float)json, serverId, apply, token, default));
                }
                else
                {
                    patch[value.Name] = json;
                }
            }

            if (patch.Count > 0)
            {
                captions.Insert(0, Resources.General);
                operations.Insert(0, (apply, token) => this.Writes.UpdateAsync(nameof(GameConfiguration), this._configurationId, patch.ToJsonString(), apply, token, default));
            }
        }
        catch (Exception ex) when (ex is FormatException or OverflowException)
        {
            this.ToastService.ShowError(Resources.InvalidNumber);
            return;
        }

        if (operations.Count == 0)
        {
            this.ToastService.ShowSuccess(Resources.NoChangesToSave);
            return;
        }

        this._isProcessing = true;
        try
        {
            if (await this.Changes.RunAllAsync(Resources.GameRules, operations, captions).ConfigureAwait(true) is not null)
            {
                await this.LoadAsync().ConfigureAwait(true);
            }
        }
        finally
        {
            this._isProcessing = false;
        }
    }
}
