// <copyright file="MossRewardGroupTable.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Shared.Components.Form;

using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.PlugIns.MossMerchant;
using MUnique.OpenMU.Persistence;
using PlugInResources = MUnique.OpenMU.GameLogic.Properties.PlugInResources;

/// <summary>
/// Shows the <see cref="MossRewardGroup"/>s of the moss merchant configuration.
/// </summary>
public partial class MossRewardGroupTable : InputBase<IList<MossRewardGroup>>
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private List<GroupViewModel> _groups = new();
    private IEnumerable<ItemDefinition>? _allItems;
    private bool _parsing;

    /// <summary>
    /// Gets or sets the label.
    /// </summary>
    [Parameter]
    public string Label { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the persistence context.
    /// </summary>
    [CascadingParameter]
    public IContext PersistenceContext { get; set; } = null!;

    [Inject]
    private IDataSource<GameConfiguration> GameConfigurationSource { get; set; } = null!;

    /// <summary>
    /// Gets the default values, shown as placeholders of the overridden ones.
    /// </summary>
    private MossRewardProfile DefaultProfile => (this.EditContext?.Model as MossMerchantConfiguration)?.Defaults ?? new MossRewardProfile();

    /// <inheritdoc />
    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync().ConfigureAwait(false);
        this.Value ??= new List<MossRewardGroup>();

        await this.GameConfigurationSource.GetOwnerAsync().ConfigureAwait(false);
        this._allItems = this.GameConfigurationSource.GetAll<ItemDefinition>();
        this._groups = this.Value.Select(group => new GroupViewModel(group, this)).ToList();
    }

    /// <inheritdoc />
    protected override bool TryParseValueFromString(string? value, [MaybeNullWhen(false)] out IList<MossRewardGroup> result, [NotNullWhen(false)] out string? validationErrorMessage)
    {
        if (this._parsing)
        {
            result = this.Value ?? new List<MossRewardGroup>();
            validationErrorMessage = null;
            return true;
        }

        this._parsing = true;
        try
        {
            result = JsonSerializer.Deserialize<IList<MossRewardGroup>>(value ?? "[]", JsonOptions) ?? new List<MossRewardGroup>();
            validationErrorMessage = null;
            return true;
        }
        catch (Exception ex)
        {
            result = this.Value ?? new List<MossRewardGroup>();
            validationErrorMessage = ex.Message;
            return true;
        }
        finally
        {
            this._parsing = false;
        }
    }

    /// <inheritdoc />
    protected override string FormatValueAsString(IList<MossRewardGroup>? value)
    {
        return JsonSerializer.Serialize(value ?? new List<MossRewardGroup>(), JsonOptions);
    }

    private void OnAddGroupClick()
    {
        var group = new MossRewardGroup();
        this.Value?.Add(group);
        this._groups.Add(new GroupViewModel(group, this));
    }

    private void OnRemoveGroupClick(GroupViewModel group)
    {
        this.Value?.Remove(group.Model);
        this._groups.Remove(group);
    }

    private void OnAddRewardClick(GroupViewModel group)
    {
        var reward = new MossRewardItem();
        group.Model.Rewards.Add(reward);
        group.Rewards.Add(new RewardViewModel(reward, this));
    }

    private void OnRemoveRewardClick(GroupViewModel group, RewardViewModel reward)
    {
        group.Model.Rewards.Remove(reward.Model);
        group.Rewards.Remove(reward);
    }

    private ItemDefinition? GetItem(byte group, short number)
    {
        return this._allItems?.FirstOrDefault(item => item.Group == group && item.Number == number);
    }

    /// <summary>
    /// View model of a <see cref="MossRewardGroup"/>.
    /// </summary>
    public class GroupViewModel
    {
        private readonly MossRewardGroupTable _parent;

        /// <summary>
        /// Initializes a new instance of the <see cref="GroupViewModel"/> class.
        /// </summary>
        /// <param name="model">The model.</param>
        /// <param name="parent">The parent component.</param>
        public GroupViewModel(MossRewardGroup model, MossRewardGroupTable parent)
        {
            this.Model = model;
            this._parent = parent;
            this.Rewards = model.Rewards.Select(reward => new RewardViewModel(reward, parent)).ToList();
        }

        /// <summary>
        /// Gets the underlying model.
        /// </summary>
        public MossRewardGroup Model { get; }

        /// <summary>
        /// Gets the view models of the rewards.
        /// </summary>
        public IList<RewardViewModel> Rewards { get; }

        /// <summary>
        /// Gets or sets the moss shop item which this group belongs to.
        /// </summary>
        public ItemDefinition? ShopItem
        {
            get
            {
                return this._parent.GetItem(this.Model.MossItemGroup, this.Model.MossItemNumber);
            }

            set
            {
                if (value is null)
                {
                    return;
                }

                this.Model.MossItemGroup = value.Group;
                this.Model.MossItemNumber = value.Number;
            }
        }
    }

    /// <summary>
    /// View model of a <see cref="MossRewardItem"/>.
    /// </summary>
    public class RewardViewModel
    {
        private readonly MossRewardGroupTable _parent;

        /// <summary>
        /// Initializes a new instance of the <see cref="RewardViewModel"/> class.
        /// </summary>
        /// <param name="model">The model.</param>
        /// <param name="parent">The parent component.</param>
        public RewardViewModel(MossRewardItem model, MossRewardGroupTable parent)
        {
            this.Model = model;
            this._parent = parent;
            this.Fields =
            [
                CreateField(PlugInResources.MossRewardItem_MinimumLevel_Caption, MossRewardLimits.MaximumItemLevel, () => model.MinimumLevel, value => model.MinimumLevel = ToByte(value), () => parent.DefaultProfile.MinimumLevel),
                CreateField(PlugInResources.MossRewardItem_MaximumLevel_Caption, MossRewardLimits.MaximumItemLevel, () => model.MaximumLevel, value => model.MaximumLevel = ToByte(value), () => parent.DefaultProfile.MaximumLevel),
                CreateField(PlugInResources.MossRewardItem_SkillChancePercentage_Caption, MossRewardLimits.MaximumPercentage, () => model.SkillChancePercentage, value => model.SkillChancePercentage = value, () => parent.DefaultProfile.SkillChancePercentage),
                CreateField(PlugInResources.MossRewardItem_LuckChancePercentage_Caption, MossRewardLimits.MaximumPercentage, () => model.LuckChancePercentage, value => model.LuckChancePercentage = value, () => parent.DefaultProfile.LuckChancePercentage),
                CreateField(PlugInResources.MossRewardItem_AdditionalOptionChancePercentage_Caption, MossRewardLimits.MaximumPercentage, () => model.AdditionalOptionChancePercentage, value => model.AdditionalOptionChancePercentage = value, () => parent.DefaultProfile.AdditionalOptionChancePercentage),
                CreateField(PlugInResources.MossRewardItem_MinimumAdditionalOptionLevel_Caption, MossRewardLimits.MaximumAdditionalOptionLevel, () => model.MinimumAdditionalOptionLevel, value => model.MinimumAdditionalOptionLevel = ToByte(value), () => parent.DefaultProfile.MinimumAdditionalOptionLevel),
                CreateField(PlugInResources.MossRewardItem_MaximumAdditionalOptionLevel_Caption, MossRewardLimits.MaximumAdditionalOptionLevel, () => model.MaximumAdditionalOptionLevel, value => model.MaximumAdditionalOptionLevel = ToByte(value), () => parent.DefaultProfile.MaximumAdditionalOptionLevel),
                CreateField(PlugInResources.MossRewardItem_ExcellentChancePercentage_Caption, MossRewardLimits.MaximumPercentage, () => model.ExcellentChancePercentage, value => model.ExcellentChancePercentage = value, () => parent.DefaultProfile.ExcellentChancePercentage),
                CreateField(PlugInResources.MossRewardItem_MinimumExcellentOptions_Caption, MossRewardLimits.MaximumExcellentOptions, () => model.MinimumExcellentOptions, value => model.MinimumExcellentOptions = ToByte(value), () => parent.DefaultProfile.MinimumExcellentOptions),
                CreateField(PlugInResources.MossRewardItem_MaximumExcellentOptions_Caption, MossRewardLimits.MaximumExcellentOptions, () => model.MaximumExcellentOptions, value => model.MaximumExcellentOptions = ToByte(value), () => parent.DefaultProfile.MaximumExcellentOptions),
            ];
        }

        /// <summary>
        /// Gets the underlying model.
        /// </summary>
        public MossRewardItem Model { get; }

        /// <summary>
        /// Gets the values which can replace the default values.
        /// </summary>
        public IReadOnlyList<OverrideField> Fields { get; }

        /// <summary>
        /// Gets or sets a value indicating whether the overrides are shown.
        /// </summary>
        public bool IsExpanded { get; set; }

        /// <summary>
        /// Gets the number of overrides, including the weight.
        /// </summary>
        public int OverrideCount => this.Model.GetOverrideCount();

        /// <summary>
        /// Gets or sets the item which can be won.
        /// </summary>
        public ItemDefinition? Item
        {
            get
            {
                return this._parent.GetItem(this.Model.ItemGroup, this.Model.ItemNumber);
            }

            set
            {
                if (value is null)
                {
                    return;
                }

                this.Model.ItemGroup = value.Group;
                this.Model.ItemNumber = value.Number;
            }
        }

        /// <summary>
        /// Gets or sets a value indicating whether the reward is announced to the whole server.
        /// </summary>
        public bool Announce
        {
            get => this.Model.Announce;
            set => this.Model.Announce = value;
        }

        /// <summary>
        /// Gets or sets the weight; <see langword="null"/> uses the default weight.
        /// </summary>
        public int? Weight
        {
            get => this.Model.Weight;
            set => this.Model.Weight = value is null ? null : Math.Max(0, value.Value);
        }

        /// <summary>
        /// Removes all overrides.
        /// </summary>
        public void ClearOverrides()
        {
            this.Model.ClearOverrides();
        }

        private static byte? ToByte(int? value) => value is null ? null : (byte)Math.Max(0, value.Value);

        private static OverrideField CreateField(string caption, int maximum, Func<int?> getter, Action<int?> setter, Func<int> defaultValue)
        {
            return new OverrideField(caption, maximum, getter, value => setter(value is null ? null : Math.Clamp(value.Value, 0, maximum)), defaultValue);
        }
    }

    /// <summary>
    /// A value of a <see cref="MossRewardItem"/> which can replace the default one.
    /// </summary>
    public class OverrideField
    {
        private readonly Func<int?> _getter;
        private readonly Action<int?> _setter;
        private readonly Func<int> _defaultValue;

        /// <summary>
        /// Initializes a new instance of the <see cref="OverrideField"/> class.
        /// </summary>
        /// <param name="caption">The caption.</param>
        /// <param name="maximum">The maximum value.</param>
        /// <param name="getter">The getter of the value.</param>
        /// <param name="setter">The setter of the value.</param>
        /// <param name="defaultValue">The getter of the default value.</param>
        public OverrideField(string caption, int maximum, Func<int?> getter, Action<int?> setter, Func<int> defaultValue)
        {
            this.Caption = caption;
            this.Maximum = maximum;
            this._getter = getter;
            this._setter = setter;
            this._defaultValue = defaultValue;
        }

        /// <summary>
        /// Gets the caption.
        /// </summary>
        public string Caption { get; }

        /// <summary>
        /// Gets the maximum value.
        /// </summary>
        public int Maximum { get; }

        /// <summary>
        /// Gets the default value, used while <see cref="Value"/> is <see langword="null"/>.
        /// </summary>
        public int DefaultValue => this._defaultValue();

        /// <summary>
        /// Gets or sets the value; <see langword="null"/> uses the default value.
        /// </summary>
        public int? Value
        {
            get => this._getter();
            set => this._setter(value);
        }
    }
}
