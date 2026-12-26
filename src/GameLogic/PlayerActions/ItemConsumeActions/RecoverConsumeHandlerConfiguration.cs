// <copyright file="RecoverConsumeHandlerConfiguration.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.ItemConsumeActions;

using System.ComponentModel.DataAnnotations;
using MUnique.OpenMU.DataModel.Composition;

/// <summary>
/// The configuration of a <see cref="RecoverConsumeHandlerPlugIn"/>.
/// </summary>
public class RecoverConsumeHandlerConfiguration
{
    /// <summary>
    /// Gets or sets the total recover percentage.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.RecoverConsumeHandlerConfiguration_TotalRecoverPercentage_Name))]
    public double TotalRecoverPercentage { get; set; }

    /// <summary>
    /// Gets or sets the recover percentage increase by potion level.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.RecoverConsumeHandlerConfiguration_RecoverPercentageIncreaseByPotionLevel_Name))]
    public double RecoverPercentageIncreaseByPotionLevel { get; set; }

    /// <summary>
    /// Gets or sets the cooldown time for the next consumption.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.RecoverConsumeHandlerConfiguration_CooldownTime_Name), Description = nameof(PlugInResources.RecoverConsumeHandlerConfiguration_CooldownTime_Description))]
    public TimeSpan CooldownTime { get; set; }

    /// <summary>
    /// Gets or sets the recover steps. If none are defined, the recover happens
    /// instantly.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.RecoverConsumeHandlerConfiguration_RecoverSteps_Name), Description = nameof(PlugInResources.RecoverConsumeHandlerConfiguration_RecoverSteps_Description))]
    [ScaffoldColumn(true)]
    [MemberOfAggregate]
    public ICollection<RecoverStep> RecoverSteps { get; set; } = new List<RecoverStep>();

    /// <summary>
    /// Gets or sets the recover steps for an item at level 1.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.RecoverConsumeHandlerConfiguration_RecoverStepsForItemLevelOne_Name), Description = nameof(PlugInResources.RecoverConsumeHandlerConfiguration_RecoverStepsForItemLevelOne_Description))]
    [ScaffoldColumn(true)]
    [MemberOfAggregate]
    public ICollection<RecoverStep> RecoverStepsForItemLevelOne { get; set; } = new List<RecoverStep>();
}