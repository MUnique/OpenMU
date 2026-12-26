// <copyright file="ScriptedModalService.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.AdminAuth;

using Microsoft.AspNetCore.Components;
using Moq;
using MUnique.OpenMU.Web.Shared.Components.Modal;

/// <summary>
/// A <see cref="IModalService"/> which fills each dialog like a user would, and confirms it.
/// </summary>
internal sealed class ScriptedModalService(params Action<object>[] fillers) : IModalService
{
    private int _shown;

    /// <summary>Gets the shown dialogs, with the arguments they were shown with.</summary>
    public List<(Type ComponentType, string Title, ModalParameters? Parameters, ModalOptions? Options)> Shown { get; } = [];

    /// <inheritdoc />
    public IModalReference Show<TComponent>(string title, ModalParameters? parameters = null, ModalOptions? options = null)
        where TComponent : class, IComponent
        => this.Show(typeof(TComponent), title, parameters, options);

    /// <inheritdoc />
    public IModalReference Show(Type componentType, string title, ModalParameters? parameters = null, ModalOptions? options = null)
    {
        this.Shown.Add((componentType, title, parameters, options));
        var item = parameters!.Single(p => p.Key == "Item").Value!;
        fillers[this._shown++](item);
        var reference = new Mock<IModalReference>();
        reference.Setup(r => r.Result).Returns(Task.FromResult(ModalResult.Ok(true)));
        return reference.Object;
    }
}
