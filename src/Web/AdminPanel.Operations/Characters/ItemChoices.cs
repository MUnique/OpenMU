// <copyright file="ItemChoices.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Characters;

/// <summary>The options which an item definition offers.</summary>
/// <param name="DefinitionId">The identifier of the definition.</param>
/// <param name="Group">The item group.</param>
/// <param name="Number">The item number.</param>
/// <param name="Name">The name of the item.</param>
/// <param name="MaximumLevel">The maximum item level.</param>
/// <param name="HasSkill">Whether the item can have a skill.</param>
/// <param name="HasLuck">Whether the item can have luck.</param>
/// <param name="Options">The levels of the normal option.</param>
/// <param name="HasFixedOptions">Whether the values of <paramref name="Options"/> are bits which can be combined.</param>
/// <param name="Excellent">The excellent options by their bit.</param>
/// <param name="AncientSets">The ancient sets by their discriminator.</param>
/// <param name="Harmony">The harmony options by their number and level.</param>
/// <param name="MaximumSockets">The maximum number of sockets.</param>
/// <param name="Sockets">The seed spheres by their element, number and level.</param>
public sealed record ItemChoices(
    Guid DefinitionId,
    byte Group,
    short Number,
    string Name,
    byte MaximumLevel,
    bool HasSkill,
    bool HasLuck,
    IReadOnlyList<ItemChoice> Options,
    bool HasFixedOptions,
    IReadOnlyList<ItemChoice> Excellent,
    IReadOnlyList<ItemChoice> AncientSets,
    IReadOnlyList<ItemChoice> Harmony,
    int MaximumSockets,
    IReadOnlyList<ItemChoice> Sockets);
