// <copyright file="CharacterEdit.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Characters;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.Persistence;

/// <summary>The data of an offline character, whose account is reserved while it's edited.</summary>
/// <param name="Context">The context which saves the change.</param>
/// <param name="Configuration">The configuration to which the character refers.</param>
/// <param name="Account">The account.</param>
/// <param name="Character">The character.</param>
internal sealed record CharacterEdit(IPlayerContext Context, GameConfiguration Configuration, Account Account, Character Character);
