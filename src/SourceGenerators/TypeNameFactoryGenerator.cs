// <copyright file="TypeNameFactoryGenerator.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.SourceGenerators;

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

/// <summary>
/// Implements the partial methods which are marked with the <c>TypeNameFactoryAttribute</c>.
/// Such a method creates an object of a type which is specified by its full name, like <c>Type.GetType(typeName)</c>
/// and <c>Activator.CreateInstance</c> would do, but without reflection.
/// </summary>
/// <remarks>
/// For each class of the assembly which is assignable to the return type of the method, the generated method calls
/// the public constructor with the most parameters which can be supplied by the other parameters of the method,
/// matched by their types. Classes without such a constructor, and generic or inaccessible classes, are not created.
/// A class is also created by its former names, which are specified by the <c>FormerTypeNameAttribute</c>.
/// If the method is an instance method, its class is registered by a <c>TypeNameFactoryRegistrationAttribute</c>.
/// </remarks>
[Generator]
public class TypeNameFactoryGenerator : IIncrementalGenerator
{
    private const string TypeNameFactoryAttributeFullName = "MUnique.OpenMU.Annotations.TypeNameFactoryAttribute";

    private const string FormerTypeNameAttributeFullName = "MUnique.OpenMU.Annotations.FormerTypeNameAttribute";

    private static readonly DiagnosticDescriptor DuplicateNameDescriptor = new(
        "OMUTNF001",
        "Duplicate type name",
        "The type name '{0}' is used by {1}. Check their FormerTypeName attributes.",
        "TypeNameFactory",
        DiagnosticSeverity.Error,
        true);

    private static readonly DiagnosticDescriptor MissingConstructorDescriptor = new(
        "OMUTNF002",
        "Factory can't be created",
        "The class '{0}' can't be registered as factory, because it's abstract or has no public parameterless constructor",
        "TypeNameFactory",
        DiagnosticSeverity.Error,
        true);

    private static readonly SymbolDisplayFormat TypeFormat = SymbolDisplayFormat.FullyQualifiedFormat
        .AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    /// <inheritdoc />
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var factories = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                TypeNameFactoryAttributeFullName,
                predicate: static (node, _) => node is MethodDeclarationSyntax,
                transform: static (ctx, _) => CreateModel((IMethodSymbol)ctx.TargetSymbol, ctx.SemanticModel.Compilation))
            .Where(static model => model is not null);

        context.RegisterSourceOutput(factories, static (spc, model) =>
        {
            foreach (var duplicate in model!.Cases.GroupBy(c => c.TypeName).Where(g => g.Count() > 1))
            {
                spc.ReportDiagnostic(Diagnostic.Create(DuplicateNameDescriptor, Location.None, duplicate.Key, string.Join(", ", duplicate.Select(c => c.TypeDisplayName))));
            }

            if (!model.IsStaticMethod && !model.CanBeRegistered)
            {
                spc.ReportDiagnostic(Diagnostic.Create(MissingConstructorDescriptor, Location.None, model.ClassName));
            }

            spc.AddSource(model.HintName, SourceText.From(GenerateSource(model), Encoding.UTF8));
        });
    }

    private static FactoryModel? CreateModel(IMethodSymbol method, Compilation compilation)
    {
        if (!method.IsPartialDefinition
            || method.Parameters.Length == 0
            || method.Parameters[0].Type.SpecialType != SpecialType.System_String
            || method.ContainingType is not { } containingType
            || containingType.ContainingType is not null)
        {
            return null;
        }

        var formerTypeNameAttribute = compilation.GetTypeByMetadataName(FormerTypeNameAttributeFullName);
        var argumentParameters = method.Parameters.Skip(1).ToList();
        var cases = ImmutableArray.CreateBuilder<CaseModel>();
        foreach (var type in GetAllTypes(compilation.Assembly.GlobalNamespace))
        {
            if (type.TypeKind != TypeKind.Class
                || type.IsAbstract
                || type.IsGenericType
                || GetContainingTypes(type).Any(t => t.IsGenericType)
                || !compilation.IsSymbolAccessibleWithin(type, compilation.Assembly)
                || !compilation.HasImplicitConversion(type, method.ReturnType))
            {
                continue;
            }

            var constructor = type.InstanceConstructors
                .Where(c => c.DeclaredAccessibility == Accessibility.Public)
                .Select(c => (Constructor: c, Arguments: GetArguments(c, argumentParameters)))
                .Where(c => c.Arguments is not null)
                .OrderByDescending(c => c.Arguments!.Count)
                .FirstOrDefault();
            if (constructor.Arguments is null)
            {
                continue;
            }

            var displayName = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            var arguments = string.Join(", ", constructor.Arguments);
            cases.Add(new CaseModel(GetFullMetadataName(type), displayName, arguments));
            foreach (var formerName in GetFormerNames(type, formerTypeNameAttribute))
            {
                cases.Add(new CaseModel(formerName, displayName, arguments));
            }
        }

        var parameters = string.Join(", ", method.Parameters.Select(p => p.Type.ToDisplayString(TypeFormat) + " @" + p.Name));
        return new FactoryModel(
            containingType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat).Replace("global::", string.Empty) + "." + method.Name + ".g.cs",
            containingType.ContainingNamespace.IsGlobalNamespace ? null : containingType.ContainingNamespace.ToDisplayString(),
            containingType.Name,
            containingType.IsStatic,
            method.IsStatic,
            !containingType.IsAbstract && containingType.InstanceConstructors.Any(c => c.DeclaredAccessibility == Accessibility.Public && c.Parameters.Length == 0),
            GetAccessibilityModifier(method.DeclaredAccessibility),
            method.ReturnType.ToDisplayString(TypeFormat),
            method.Name,
            parameters,
            "@" + method.Parameters[0].Name,
            new EquatableArray<CaseModel>(cases.OrderBy(c => c.TypeName, StringComparer.Ordinal).ToImmutableArray()));
    }

    /// <summary>
    /// Gets the arguments for the constructor, which are the names of the matching method parameters.
    /// </summary>
    /// <returns>The arguments; <c>null</c>, if a constructor parameter can't be supplied.</returns>
    private static List<string>? GetArguments(IMethodSymbol constructor, List<IParameterSymbol> methodParameters)
    {
        var arguments = new List<string>();
        foreach (var parameter in constructor.Parameters)
        {
            var match = methodParameters.FirstOrDefault(p => SymbolEqualityComparer.Default.Equals(
                p.Type.WithNullableAnnotation(NullableAnnotation.None),
                parameter.Type.WithNullableAnnotation(NullableAnnotation.None)));
            if (match is null)
            {
                return null;
            }

            // A null value is passed through, like Activator.CreateInstance would do.
            var suppressNull = match.NullableAnnotation == NullableAnnotation.Annotated
                               && parameter.NullableAnnotation != NullableAnnotation.Annotated
                               && !parameter.Type.IsValueType;
            arguments.Add("@" + match.Name + (suppressNull ? "!" : string.Empty));
        }

        return arguments;
    }

    private static IEnumerable<string> GetFormerNames(INamedTypeSymbol type, INamedTypeSymbol? formerTypeNameAttribute)
    {
        return type.GetAttributes()
            .Where(a => formerTypeNameAttribute is not null && SymbolEqualityComparer.Default.Equals(a.AttributeClass, formerTypeNameAttribute))
            .Select(a => a.ConstructorArguments.FirstOrDefault().Value as string)
            .OfType<string>();
    }

    private static IEnumerable<INamedTypeSymbol> GetAllTypes(INamespaceSymbol ns)
    {
        foreach (var member in ns.GetMembers())
        {
            if (member is INamespaceSymbol childNamespace)
            {
                foreach (var type in GetAllTypes(childNamespace))
                {
                    yield return type;
                }
            }
            else if (member is INamedTypeSymbol type)
            {
                foreach (var nestedType in GetTypeAndNestedTypes(type))
                {
                    yield return nestedType;
                }
            }
        }
    }

    private static IEnumerable<INamedTypeSymbol> GetTypeAndNestedTypes(INamedTypeSymbol type)
    {
        yield return type;
        foreach (var nested in type.GetTypeMembers().SelectMany(GetTypeAndNestedTypes))
        {
            yield return nested;
        }
    }

    private static IEnumerable<INamedTypeSymbol> GetContainingTypes(INamedTypeSymbol symbol)
    {
        for (var containingType = symbol.ContainingType; containingType is not null; containingType = containingType.ContainingType)
        {
            yield return containingType;
        }
    }

    /// <summary>
    /// Gets the full name of the type, like <c>Type.FullName</c>, e.g. <c>Namespace.Outer+Inner</c>.
    /// </summary>
    private static string GetFullMetadataName(INamedTypeSymbol type)
    {
        var name = type.MetadataName;
        for (var containingType = type.ContainingType; containingType is not null; containingType = containingType.ContainingType)
        {
            name = containingType.MetadataName + "+" + name;
        }

        return type.ContainingNamespace.IsGlobalNamespace ? name : type.ContainingNamespace.ToDisplayString() + "." + name;
    }

    private static string GetAccessibilityModifier(Accessibility accessibility) => accessibility switch
    {
        Accessibility.Public => "public ",
        Accessibility.Internal => "internal ",
        Accessibility.Private => "private ",
        Accessibility.Protected => "protected ",
        Accessibility.ProtectedOrInternal => "protected internal ",
        Accessibility.ProtectedAndInternal => "private protected ",
        _ => string.Empty,
    };

    private static string GenerateSource(FactoryModel model)
    {
        var builder = new StringBuilder();
        builder.AppendLine("// <auto-generated />");
        builder.AppendLine("#nullable enable");
        builder.AppendLine();
        if (!model.IsStaticMethod && model.CanBeRegistered)
        {
            builder.Append("[assembly: global::MUnique.OpenMU.Annotations.TypeNameFactoryRegistration(typeof(global::");
            if (model.Namespace is not null)
            {
                builder.Append(model.Namespace).Append('.');
            }

            builder.Append(model.ClassName).AppendLine("))]");
            builder.AppendLine();
        }

        if (model.Namespace is not null)
        {
            builder.Append("namespace ").Append(model.Namespace).AppendLine(";");
            builder.AppendLine();
        }

        builder.Append(model.IsStaticClass ? "static " : string.Empty).Append("partial class ").AppendLine(model.ClassName);
        builder.AppendLine("{");
        builder.Append("    ").Append(model.Accessibility).Append(model.IsStaticMethod ? "static " : string.Empty).Append("partial ").Append(model.ReturnType).Append(' ').Append(model.MethodName)
            .Append('(').Append(model.Parameters).AppendLine(")");
        builder.AppendLine("    {");
        builder.Append("        return ").Append(model.TypeNameParameter).AppendLine(" switch");
        builder.AppendLine("        {");
        foreach (var factoryCase in model.Cases.GroupBy(c => c.TypeName).Select(g => g.First()))
        {
            builder.Append("            ").Append(SymbolDisplay.FormatLiteral(factoryCase.TypeName, true)).Append(" => new ").Append(factoryCase.TypeDisplayName)
                .Append('(').Append(factoryCase.Arguments).AppendLine("),");
        }

        builder.AppendLine("            _ => null,");
        builder.AppendLine("        };");
        builder.AppendLine("    }");
        builder.AppendLine("}");
        return builder.ToString();
    }

    /// <summary>
    /// The model of a factory method.
    /// </summary>
    /// <param name="HintName">The hint name of the generated source.</param>
    /// <param name="Namespace">The namespace of the class which declares the method.</param>
    /// <param name="ClassName">The name of the class which declares the method.</param>
    /// <param name="IsStaticClass">If set to <c>true</c>, the class is static.</param>
    /// <param name="IsStaticMethod">If set to <c>true</c>, the method is static.</param>
    /// <param name="CanBeRegistered">If set to <c>true</c>, the class can be created by its public parameterless constructor.</param>
    /// <param name="Accessibility">The accessibility modifier of the method, including a trailing space.</param>
    /// <param name="ReturnType">The return type of the method.</param>
    /// <param name="MethodName">The name of the method.</param>
    /// <param name="Parameters">The parameter list of the method.</param>
    /// <param name="TypeNameParameter">The name of the parameter which holds the type name.</param>
    /// <param name="Cases">The types which can be created.</param>
    private sealed record FactoryModel(
        string HintName,
        string? Namespace,
        string ClassName,
        bool IsStaticClass,
        bool IsStaticMethod,
        bool CanBeRegistered,
        string Accessibility,
        string ReturnType,
        string MethodName,
        string Parameters,
        string TypeNameParameter,
        EquatableArray<CaseModel> Cases);

    /// <summary>
    /// The model of a type which can be created by a factory method.
    /// </summary>
    /// <param name="TypeName">The full name of the type, like <c>Type.FullName</c>, or one of its former names.</param>
    /// <param name="TypeDisplayName">The fully qualified name of the type in C#.</param>
    /// <param name="Arguments">The arguments of the constructor call.</param>
    private sealed record CaseModel(string TypeName, string TypeDisplayName, string Arguments);
}
