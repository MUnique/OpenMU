// <copyright file="TrendChartTick.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Services;

/// <summary>A value on the y-axis of a <see cref="TrendChart"/>.</summary>
/// <param name="Value">The value.</param>
/// <param name="Y">The distance from the top in percent.</param>
public sealed record TrendChartTick(long Value, double Y);
