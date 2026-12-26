// <copyright file="ItemMatch.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.GlobalSearch;

/// <summary>An item definition which was found by its name.</summary>
/// <param name="Id">The identifier of the definition.</param>
/// <param name="Group">The item group.</param>
/// <param name="Number">The item number.</param>
/// <param name="Name">The name.</param>
public sealed record ItemMatch(Guid Id, byte Group, short Number, string Name);
