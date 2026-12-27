// <copyright file="TypeNameFactoryRegistrationAttribute.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Annotations;

/// <summary>
/// Registers a factory of an assembly, so that the types of the assembly are found by their full name.
/// It's added by the code generator for a class with an instance method which is marked with the <see cref="TypeNameFactoryAttribute"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class TypeNameFactoryRegistrationAttribute : Attribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TypeNameFactoryRegistrationAttribute"/> class.
    /// </summary>
    /// <param name="factoryType">The type of the factory, which has a public parameterless constructor.</param>
    public TypeNameFactoryRegistrationAttribute(Type factoryType)
    {
        this.FactoryType = factoryType;
    }

    /// <summary>
    /// Gets the type of the factory, which has a public parameterless constructor.
    /// </summary>
    public Type FactoryType { get; }
}
