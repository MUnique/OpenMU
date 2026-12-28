// <copyright file="AddCastleSiegeSkillRequirementsUpdatePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence.Initialization.Properties;
using MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// This update adds the requirements to the castle siege skills, see <see cref="CastleSiegeSkills"/>.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.AddCastleSiegeSkillRequirementsUpdatePlugIn_Name), Description = nameof(PlugInResources.AddCastleSiegeSkillRequirementsUpdatePlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("415E69E0-7C51-4508-AA05-4371D4A5CBDD")]
public class AddCastleSiegeSkillRequirementsUpdatePlugIn : UpdatePlugInBase
{
    /// <inheritdoc />
    public override string Name => PlugInResources.AddCastleSiegeSkillRequirementsUpdatePlugIn_Name;

    /// <inheritdoc />
    public override string Description => PlugInResources.AddCastleSiegeSkillRequirementsUpdatePlugIn_Description;

    /// <inheritdoc />
    public override string DataInitializationKey => VersionSeasonSix.DataInitialization.Id;

    /// <inheritdoc />
    public override bool IsMandatory => true;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2026, 12, 28, 0, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        foreach (var attribute in CastleSiegeSkills.RequiredAttributes)
        {
            this.AddStatIfNotExists(context, gameConfiguration, attribute);
        }

        CastleSiegeSkills.AddMissingRequirements(context, gameConfiguration);
        return ValueTask.CompletedTask;
    }
}
