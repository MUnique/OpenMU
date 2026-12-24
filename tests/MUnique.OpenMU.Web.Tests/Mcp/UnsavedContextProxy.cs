// <copyright file="UnsavedContextProxy.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Mcp;

using System.Reflection;
using MUnique.OpenMU.Persistence;

/// <summary>A guild context which can refuse to save.</summary>
public class UnsavedContextProxy : DispatchProxy
{
    private IGuildServerContext _target = null!;
    private Func<bool> _isRefused = null!;

    /// <summary>Wraps a context.</summary>
    /// <param name="target">The context.</param>
    /// <param name="isRefused">Determines whether changes are not saved.</param>
    /// <returns>The wrapped context.</returns>
    public static IGuildServerContext Create(IGuildServerContext target, Func<bool> isRefused)
    {
        var context = Create<IGuildServerContext, UnsavedContextProxy>();
        var proxy = (UnsavedContextProxy)context;
        proxy._target = target;
        proxy._isRefused = isRefused;
        return context;
    }

    /// <inheritdoc />
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        => targetMethod!.Name == nameof(IContext.SaveChangesAsync) && this._isRefused()
            ? ValueTask.FromResult(false)
            : targetMethod.Invoke(this._target, args);
}
