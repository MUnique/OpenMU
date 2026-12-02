// <copyright file="SeededRandomizer.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests.QuestScenarios;

using MUnique.OpenMU.GameLogic;

/// <summary>
/// A randomizer with a fixed seed, so that a test gets the same random values in every run.
/// It decides like <see cref="Rand"/>, so that chances are the same as on a running server.
/// </summary>
public sealed class SeededRandomizer : IRandomizer
{
    private readonly Random _random;

    /// <summary>
    /// Initializes a new instance of the <see cref="SeededRandomizer"/> class.
    /// </summary>
    /// <param name="seed">The seed.</param>
    public SeededRandomizer(int seed)
    {
        this._random = new Random(seed);
    }

    /// <inheritdoc />
    public bool NextRandomBool() => this._random.Next(0, 2) == 1;

    /// <inheritdoc />
    public bool NextRandomBool(int percent) => percent switch
    {
        0 => false,
        100 => true,
        _ => this._random.Next(0, 100) <= percent,
    };

    /// <inheritdoc />
    public bool NextRandomBool(int chance, int basis) => this._random.Next(0, basis) <= chance;

    /// <inheritdoc />
    public bool NextRandomBool(double chance) => chance != 0.0 && this._random.NextDouble() <= chance;

    /// <inheritdoc />
    public int NextInt(int min, int max) => this._random.Next(min, max);

    /// <inheritdoc />
    public int NextInt(uint min, uint max) => this._random.Next((int)min, (int)max);

    /// <inheritdoc />
    public uint NextUInt(uint min, uint max) => (uint)this._random.Next((int)min, (int)max);

    /// <inheritdoc />
    public double NextDouble() => this._random.NextDouble();
}
