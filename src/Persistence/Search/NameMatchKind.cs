// <copyright file="NameMatchKind.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Search;

/// <summary>The kinds of objects which are found by their name.</summary>
public enum NameMatchKind
{
    /// <summary>An account, by its login name.</summary>
    Account,

    /// <summary>A character.</summary>
    Character,

    /// <summary>A guild.</summary>
    Guild,
}
