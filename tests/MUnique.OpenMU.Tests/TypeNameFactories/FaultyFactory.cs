// <copyright file="FaultyFactory.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

[assembly: MUnique.OpenMU.Annotations.TypeNameFactoryRegistration(typeof(MUnique.OpenMU.Tests.TypeNameFactories.FaultyFactory))]

namespace MUnique.OpenMU.Tests.TypeNameFactories;

/// <summary>
/// A registered factory which can't be created. It must not affect the other factories.
/// </summary>
public sealed class FaultyFactory
{
    /// <summary>
    /// Initializes a new instance of the <see cref="FaultyFactory"/> class.
    /// </summary>
    public FaultyFactory()
    {
        throw new InvalidOperationException("This factory is faulty.");
    }
}
