// <copyright file="SkillBehaviourAsDataUpdatePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// This update moves the skill behaviour which the server had in code into the skill data: Fire Scream's explosion and
/// Dark Side's targets and hits. It removes the configuration of the Fire Scream plug-in which did it before.
/// </summary>
[PlugIn]
[Display(Name = nameof(MUnique.OpenMU.Persistence.Initialization.Properties.PlugInResources.SkillBehaviourAsDataUpdatePlugIn_Name), Description = nameof(MUnique.OpenMU.Persistence.Initialization.Properties.PlugInResources.SkillBehaviourAsDataUpdatePlugIn_Description), ResourceType = typeof(MUnique.OpenMU.Persistence.Initialization.Properties.PlugInResources))]
[Guid("2875DBD1-DE74-4B07-8CD1-A5AF14B97192")]
public class SkillBehaviourAsDataUpdatePlugIn : UpdatePlugInBase
{
    /// <summary>
    /// The plug in name.
    /// </summary>
    internal const string PlugInName = "Skill behaviour as data";

    /// <summary>
    /// The plug in description.
    /// </summary>
    internal const string PlugInDescription = "This update moves Fire Scream's explosion and Dark Side's targets and hits from the server code into the skill data, and removes the configuration of the Fire Scream plug-in which did it before.";

    /// <summary>
    /// The type id of the removed Fire Scream plug-in.
    /// </summary>
    private static readonly Guid FireScreamPlugIn = new("7E2F9B4A-D6C1-4F8E-A3B5-21E8C7F9D541");

    /// <inheritdoc />
    public override string DataInitializationKey => VersionSeasonSix.DataInitialization.Id;

    /// <inheritdoc />
    public override string Name => PlugInName;

    /// <inheritdoc />
    public override string Description => PlugInDescription;

    /// <inheritdoc />
    public override bool IsMandatory => true;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    protected override async ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        // Without a configuration, the plug-in was active, like every registered plug-in.
        var fireScreamPlugIns = gameConfiguration.PlugInConfigurations.Where(c => c.TypeId == FireScreamPlugIn).ToList();
        SkillBehaviours.Apply(context, gameConfiguration, fireScreamPlugIns.All(c => c.IsActive));
        foreach (var configuration in fireScreamPlugIns)
        {
            gameConfiguration.PlugInConfigurations.Remove(configuration);
            await context.DeleteAsync(configuration).ConfigureAwait(false);
        }
    }
}
