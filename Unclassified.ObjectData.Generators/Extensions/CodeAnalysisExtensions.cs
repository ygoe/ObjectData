using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Unclassified.ObjectData.Generators.Extensions;

internal static class CodeAnalysisExtensions
{
	public static IEnumerable<IPropertySymbol> GetAllProperties(this INamedTypeSymbol namedType) =>
		[
			.. (namedType.BaseType?.GetAllProperties() ?? []),
			.. namedType.GetMembers()
				.OfType<IPropertySymbol>()
				.Where(p =>
					p.DeclaredAccessibility == Accessibility.Public &&
					!p.IsStatic &&
					!p.IsIndexer &&
					!p.IsReadOnly &&
					!p.IsWriteOnly &&
					!p.HasAttribute("Unclassified.ObjectData.Attributes.SerializeIgnoreAttribute"))];

	public static IEnumerable<IPropertySymbol> GetObjectCollectionProperties(this INamedTypeSymbol namedType) =>
		[
			.. (namedType.BaseType?.GetAllProperties() ?? []),
			.. namedType.GetMembers()
				.OfType<IPropertySymbol>()
				.Where(p =>
					p.DeclaredAccessibility == Accessibility.Public &&
					!p.IsStatic &&
					!p.IsIndexer &&
					p.IsReadOnly &&
					!p.IsWriteOnly)];

	public static IPropertySymbol? GetKeyProperty(this INamedTypeSymbol namedType) =>
		namedType.GetAllProperties()
			.FirstOrDefault(p => p.HasAttribute("System.ComponentModel.DataAnnotations.KeyAttribute"));

	public static bool HasAttribute(this ISymbol symbol, string attributeTypeName) =>
		symbol.GetAttributes()
			.Any(a =>
				a.AttributeClass?.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) == "global::" + attributeTypeName ||
				a.AttributeClass?.IsGenericType == true &&
				a.AttributeClass.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat).StartsWith("global::" + attributeTypeName + "<"));

	public static AttributeData? GetAttribute(this ISymbol symbol, string attributeTypeName) =>
		symbol.GetAttributes()
			.FirstOrDefault(a =>
				a.AttributeClass?.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) == "global::" + attributeTypeName ||
				a.AttributeClass?.IsGenericType == true &&
				a.AttributeClass.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat).StartsWith("global::" + attributeTypeName + "<"));

	public static string? GetAttributeConstructorArgument(this ISymbol symbol, string attributeTypeName, int index) =>
		symbol.GetAttribute(attributeTypeName)?.ConstructorArguments[index].Value?.ToString();

	public static string? GetAttributeNamedArgument(this ISymbol symbol, string attributeTypeName, string argName)
	{
		var attr = symbol.GetAttribute(attributeTypeName);
		if (attr != null)
		{
			foreach (var kvp in attr.NamedArguments)
			{
				if (kvp.Key == argName)
				{
					if (kvp.Value.Value != null)
					{
						return kvp.Value.Value.ToString();
					}
					break;
				}
			}
		}
		return null;
	}

	public static bool IsNullable(this ITypeSymbol typeSymbol) =>
		typeSymbol.NullableAnnotation == NullableAnnotation.Annotated;

	public static bool IsNullableValueType(this ITypeSymbol typeSymbol) =>
		typeSymbol.IsValueType &&
		typeSymbol.IsNullable();

	public static bool TryGetNullableValueUnderlyingType(this ITypeSymbol typeSymbol, out ITypeSymbol? underlyingType)
	{
		// Source: https://stackoverflow.com/a/78744718
		if (typeSymbol is INamedTypeSymbol namedType &&
			typeSymbol.IsNullableValueType() &&
			namedType.IsGenericType)
		{
			var typeArguments = namedType.TypeArguments;
			// Assert the generic is named System.Nullable<T> as expected.
			Debug.Assert(
				namedType.ConstructUnboundGenericType() is { } genericType &&
				genericType.Name == "Nullable" &&
				genericType.ContainingNamespace.Name == "System" &&
				genericType.TypeArguments.Length == 1);
			Debug.Assert(typeArguments.Length == 1);
			underlyingType = typeArguments[0];
			// TypeKind.Error indicats a compilation error, specifically a nullable type where the
			// underlying type was not found. It was observed that IsValueType will be true in such
			// cases even though it is actually unknown whether the missing type is a value type.
			// Return false in this case.
			return underlyingType.TypeKind != TypeKind.Error;
		}
		underlyingType = null;
		return false;
	}

	public static bool IsEnum(this ITypeSymbol typeSymbol) =>
		typeSymbol is INamedTypeSymbol namedType &&
		namedType.EnumUnderlyingType != null;

	public static bool IsEnumFlags(this ITypeSymbol typeSymbol) =>
		typeSymbol.IsEnum() &&
		typeSymbol.HasAttribute("System.FlagsAttribute");

	public static bool IsNullableEnumType(this ITypeSymbol typeSymbol) =>
		typeSymbol.TryGetNullableValueUnderlyingType(out var underlyingType) &&
		underlyingType!.IsEnum();

	public static bool ImplementsInterface(this ITypeSymbol typeSymbol, string interfaceName) =>
		typeSymbol.AllInterfaces
			.Any(i =>
				i.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) == "global::" + interfaceName ||
				i.IsGenericType &&
				i.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat).StartsWith("global::" + interfaceName + "<"));

	public static bool TryGetCollectionItemType(this ITypeSymbol typeSymbol, out ITypeSymbol? itemType)
	{
		if (typeSymbol is INamedTypeSymbol namedType &&
			typeSymbol.AllInterfaces
				.SingleOrDefault(i =>
					i.IsGenericType &&
					i.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)
						.StartsWith("global::System.Collections.Generic.ICollection<"))
				is INamedTypeSymbol collectionType &&
			namedType.TypeArguments.Length == 1)
		{
			var typeArguments = namedType.TypeArguments;
			//Debug.Assert(typeArguments.Length == 1);
			itemType = typeArguments[0];
			return itemType.TypeKind != TypeKind.Error;
		}
		itemType = null;
		return false;
	}

	public static bool TryGetArrayItemType(this ITypeSymbol typeSymbol, out ITypeSymbol? itemType)
	{
		if (typeSymbol is IArrayTypeSymbol arrayType)
		{
			itemType = arrayType.ElementType;
			return itemType.TypeKind != TypeKind.Error;
		}
		itemType = null;
		return false;
	}

	public static List<(string ClassName, string TypeName)> GetDerivedTypesWithTypeNameAsStrings(this ITypeSymbol typeSymbol)
	{
		return GetDerivedTypesWithTypeName(typeSymbol)
			.Select(dt => (
				dt.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
				dt.GetAttributeConstructorArgument("Unclassified.ObjectData.Attributes.SerializationTypeNameAttribute", 0)!))
			.Where(tuple => tuple.Item2 != null)
			.ToList();
	}

	public static IEnumerable<INamedTypeSymbol> GetDerivedTypesWithTypeName(this ITypeSymbol typeSymbol)
	{
		return GetAllTypes(typeSymbol.ContainingAssembly.GlobalNamespace)
			.Where(t => IsDerivedFrom(t, typeSymbol));

		static IEnumerable<INamedTypeSymbol> GetAllTypes(INamespaceSymbol nsSymbol) =>
			nsSymbol.GetTypeMembers()
				.Concat(nsSymbol.GetNamespaceMembers().SelectMany(GetAllTypes));

		static bool IsDerivedFrom(ITypeSymbol typeSymbol, ITypeSymbol baseTypeSymbol) =>
			typeSymbol.BaseType != null &&
			(typeSymbol.BaseType.Equals(baseTypeSymbol, SymbolEqualityComparer.Default) ||
				IsDerivedFrom(typeSymbol.BaseType, baseTypeSymbol));
	}

	public static ITypeSymbol GetSerializerForType(this ITypeSymbol typeSymbol, IAssemblySymbol? inAssembly = null)
	{
		var serializerType = GetAllTypes((inAssembly ?? typeSymbol.ContainingAssembly).GlobalNamespace)
			.FirstOrDefault(t =>
				t.GetAttribute("Unclassified.ObjectData.Attributes.SerializerForAttribute")?.AttributeClass is INamedTypeSymbol namedType &&
				namedType.IsGenericType &&
				namedType.TypeArguments[0].Equals(typeSymbol, SymbolEqualityComparer.Default));
		return serializerType;

		static IEnumerable<INamedTypeSymbol> GetAllTypes(INamespaceSymbol nsSymbol) =>
			nsSymbol.GetTypeMembers()
				.Concat(nsSymbol.GetNamespaceMembers().SelectMany(GetAllTypes));
	}

	public static List<string> GetSerializationFormats(this ITypeSymbol typeSymbol)
	{
		var list = new List<string>();
		if (typeSymbol.HasAttribute("Unclassified.ObjectData.Attributes.GenerateLysSerializationAttribute"))
			list.Add("Lys");
		if (typeSymbol.HasAttribute("Unclassified.ObjectData.Attributes.GenerateJsonSerializationAttribute"))
			list.Add("Json");
		return list;
	}
}
