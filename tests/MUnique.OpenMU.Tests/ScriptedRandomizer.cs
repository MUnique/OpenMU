// <copyright file="ScriptedRandomizer.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.GameLogic;

/// <summary>
/// A randomizer with scripted results, so that a test can exercise every random branch deterministically.
/// </summary>
public sealed class ScriptedRandomizer : IRandomizer
{
    private readonly Queue<bool> _bools = new();
    private readonly Queue<int> _ints = new();
    private readonly Queue<double> _doubles = new();

    /// <summary>
    /// Gets the percentage chances which were passed to <see cref="NextRandomBool(int)"/>.
    /// </summary>
    public IList<int> PercentChances { get; } = new List<int>();

    /// <summary>
    /// Gets the chances which were passed to <see cref="NextRandomBool(int, int)"/>.
    /// </summary>
    public IList<(int Chance, int Basis)> Chances { get; } = new List<(int Chance, int Basis)>();

    /// <summary>
    /// Gets the chances which were passed to <see cref="NextRandomBool(double)"/>.
    /// </summary>
    public IList<double> DoubleChances { get; } = new List<double>();

    /// <summary>
    /// Scripts the results of the upcoming calls which return a boolean.
    /// </summary>
    /// <param name="results">The results.</param>
    /// <returns>This randomizer.</returns>
    public ScriptedRandomizer EnqueueBooleans(params bool[] results)
    {
        foreach (var result in results)
        {
            this._bools.Enqueue(result);
        }

        return this;
    }

    /// <summary>
    /// Scripts the results of the upcoming calls which return an integer.
    /// </summary>
    /// <param name="results">The results.</param>
    /// <returns>This randomizer.</returns>
    public ScriptedRandomizer EnqueueIntegers(params int[] results)
    {
        foreach (var result in results)
        {
            this._ints.Enqueue(result);
        }

        return this;
    }

    /// <summary>
    /// Scripts the results of the upcoming calls which return a double.
    /// </summary>
    /// <param name="results">The results.</param>
    /// <returns>This randomizer.</returns>
    public ScriptedRandomizer EnqueueDoubles(params double[] results)
    {
        foreach (var result in results)
        {
            this._doubles.Enqueue(result);
        }

        return this;
    }

    /// <inheritdoc />
    public bool NextRandomBool() => this.Dequeue(this._bools, nameof(this.NextRandomBool));

    /// <inheritdoc />
    public bool NextRandomBool(int percent)
    {
        this.PercentChances.Add(percent);
        return percent switch
        {
            0 => false,
            100 => true,
            _ => this.NextRandomBool(),
        };
    }

    /// <inheritdoc />
    public bool NextRandomBool(int chance, int basis)
    {
        this.Chances.Add((chance, basis));
        return this.NextRandomBool();
    }

    /// <inheritdoc />
    public bool NextRandomBool(double chance)
    {
        this.DoubleChances.Add(chance);
        return chance > 0.0 && this.NextDouble() <= chance;
    }

    /// <inheritdoc />
    public int NextInt(int min, int max) => this.Dequeue(this._ints, nameof(this.NextInt));

    /// <inheritdoc />
    public int NextInt(uint min, uint max) => this.NextInt((int)min, (int)max);

    /// <inheritdoc />
    public uint NextUInt(uint min, uint max) => (uint)this.NextInt((int)min, (int)max);

    /// <inheritdoc />
    public double NextDouble() => this.Dequeue(this._doubles, nameof(this.NextDouble));

    private T Dequeue<T>(Queue<T> queue, string method)
    {
        if (queue.Count == 0)
        {
            throw new InvalidOperationException($"The scripted randomizer has no result for {method}.");
        }

        return queue.Dequeue();
    }
}
