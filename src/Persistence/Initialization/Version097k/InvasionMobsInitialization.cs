// <copyright file="InvasionMobsInitialization.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Version097k;

using MUnique.OpenMU.DataModel.Configuration;

/// <summary>
/// The initialization of the invasion monsters of version 0.97k.
/// </summary>
/// <remarks>
/// Compared to version 0.95d, the golden invasion also has the Golden Goblin, Golden Dragon, Golden Lizard King,
/// Golden Vepar, Golden Tantallos and Golden Wheel, which are the same as in season 6.
/// The white wizard invasion of season 6 doesn't exist in this version.
/// </remarks>
internal class InvasionMobsInitialization : VersionSeasonSix.InvasionMobsInitialization
{
    /// <summary>
    /// Initializes a new instance of the <see cref="InvasionMobsInitialization"/> class.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="gameConfiguration">The game configuration.</param>
    public InvasionMobsInitialization(IContext context, GameConfiguration gameConfiguration)
        : base(context, gameConfiguration)
    {
    }

    /// <inheritdoc />
    protected override void InitializeWhiteWizardInvasionMobs()
    {
        // The white wizard invasion was introduced in a later version.
    }
}
