// <copyright file="RageSkillSettings.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.DataModel.Configuration;

using MUnique.OpenMU.Annotations;

/// <summary>
/// Settings of a rage attack, like the one of Dark Side: the explicit target and the nearest monsters get hit.
/// </summary>
/// <remarks>
/// A skill without these settings hits up to five targets twice, 200 ms apart.
/// A master skill without these settings uses the ones of the skill it replaces.
/// </remarks>
[Cloneable]
public partial class RageSkillSettings
{
    /// <summary>
    /// Gets or sets the maximum number of targets of one attack. 0 means no limit.
    /// </summary>
    /// <remarks>
    /// The season 6 client shows at most five targets; further targets get hit without being shown.
    /// </remarks>
    public int MaximumNumberOfTargets { get; set; }

    /// <summary>
    /// Gets or sets the number of hits per target.
    /// </summary>
    public int NumberOfHitsPerTarget { get; set; }

    /// <summary>
    /// Gets or sets the delay before each hit.
    /// </summary>
    public TimeSpan DelayBetweenHits { get; set; }

    /// <inheritdoc />
    public override string ToString()
    {
        return typeof(RageSkillSettings).GetTypeCaption();
    }
}
