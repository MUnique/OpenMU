// <copyright file="TrendChartPoint.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Services;

/// <summary>A point of a <see cref="TrendChart"/>.</summary>
/// <param name="Date">The day.</param>
/// <param name="Value">The value.</param>
/// <param name="X">The distance from the left in percent.</param>
/// <param name="Y">The distance from the top in percent.</param>
public sealed record TrendChartPoint(DateOnly Date, long Value, double X, double Y);
