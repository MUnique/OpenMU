// <copyright file="FormerTypeNameAttribute.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Annotations;

/// <summary>
/// Specifies a former full name of a class whose name is stored in the configuration, e.g. in a database.
/// The methods which are marked with the <see cref="TypeNameFactoryAttribute"/> accept it as an alias, so that
/// the stored names stay valid when the class was renamed or moved to another namespace.
/// </summary>
/// <remarks>
/// It's not required when a class just moves to another assembly, because its full name stays the same.
/// </remarks>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class FormerTypeNameAttribute : Attribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="FormerTypeNameAttribute"/> class.
    /// </summary>
    /// <param name="typeName">The former full name of the class, including its namespace.</param>
    public FormerTypeNameAttribute(string typeName)
    {
        this.TypeName = typeName;
    }

    /// <summary>
    /// Gets the former full name of the class, including its namespace.
    /// </summary>
    public string TypeName { get; }
}
