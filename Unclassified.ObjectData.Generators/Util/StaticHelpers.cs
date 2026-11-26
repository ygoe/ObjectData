using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Microsoft.CodeAnalysis;
using Unclassified.ObjectData.Generators.Extensions;

namespace Unclassified.ObjectData.Generators.Util;

internal static class StaticHelpers
{
	/// <summary>
	/// Converts a name from PascalCase to camelCase, supporting acronyms at the beginning.
	/// </summary>
	/// <remarks>
	/// The leading capitals are lowercased. If a lowercase letter follows them, the last of them
	/// starts the next word and stays capital (<c>HTTPServer</c> becomes <c>httpServer</c>);
	/// otherwise the name is an acronym, possibly followed by digits (<c>CO2</c> becomes
	/// <c>co2</c>). The generated <c>SerializeHelpers.PascalToCamelCase</c> in
	/// <see cref="SerializationGenerator"/> converts enum values at runtime and must apply the
	/// same rule.
	/// </remarks>
	public static string PascalToCamelCase(string name)
	{
		int capitalCount = 0;
		while (capitalCount < name.Length && char.IsUpper(name[capitalCount]))
		{
			capitalCount++;
		}
		if (capitalCount > 1 && capitalCount < name.Length && char.IsLower(name[capitalCount]))
			capitalCount--;
		return name.Substring(0, capitalCount).ToLowerInvariant() + name.Substring(capitalCount);
	}

	public static string TrimGlobal(string name) =>
		name.StartsWith("global::") ?
			name.Substring(8) :
			name;

	public static string Hash(string str, int length)
	{
		using var sha1 = SHA1.Create();
		byte[] hashBytes = sha1.ComputeHash(Encoding.UTF8.GetBytes(str));
		string b64 = Convert.ToBase64String(hashBytes)
			.TrimEnd('=')
			.Replace('+', '-')
			.Replace('/', '_');
		return b64.Substring(0, length);
	}

	/// <summary>
	/// Formats error messages as <c>#error</c> directives, one per line, for the generated code.
	/// </summary>
	public static string FormatErrors(IEnumerable<string> errors) =>
		string.Join("\n", errors.Select(e => "#error " + e));

	/// <summary>
	/// Returns the full name of a namespace, or <c>""</c> for the global namespace.
	/// </summary>
	/// <remarks>
	/// <see cref="ISymbol.ToDisplayString(SymbolDisplayFormat?)"/> returns the display text
	/// <c>&lt;global namespace&gt;</c> for the global namespace, which is no valid name.
	/// </remarks>
	public static string GetNamespaceName(INamespaceSymbol namespaceSymbol) =>
		namespaceSymbol.IsGlobalNamespace ?
			"" :
			namespaceSymbol.ToDisplayString();

	/// <summary>
	/// Formats the file-scoped namespace declaration for the generated code, or <c>""</c> for the
	/// global namespace.
	/// </summary>
	public static string FormatNamespaceDeclaration(string namespaceName) =>
		namespaceName != "" ?
			$"namespace {namespaceName};" :
			"";

	/// <summary>
	/// Collects the camelCase names and types of the <c>[SerializeId]</c> properties of a type and
	/// its derived types with a type name.
	/// </summary>
	/// <param name="namedTypeSymbol">The type to collect the reference fields from.</param>
	/// <param name="errors">The list that receives the messages of errors found in the user code.</param>
	/// <returns>The reference fields with their camelCase name and target type.</returns>
	public static EquatableList<(string Name, string Type)> GetReferenceFields(
		INamedTypeSymbol? namedTypeSymbol,
		List<string> errors)
	{
		if (namedTypeSymbol == null)
			return [];

		var dict = new Dictionary<string, string>();
		foreach (var type in new[] { namedTypeSymbol }.Concat(namedTypeSymbol.GetDerivedTypesWithTypeName()))
		{
			foreach (IPropertySymbol classProperty in type.GetAllProperties())
			{
				if (classProperty.HasAttribute("Unclassified.ObjectData.Attributes.SerializeIdAttribute"))
				{
					string propertyName = PascalToCamelCase(classProperty.Name);
					string propertyType = classProperty.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
					if (dict.TryGetValue(propertyName, out string setType) && propertyType != setType)
					{
						errors.Add($"The type {namedTypeSymbol.ToDisplayString()} or one of its derived classes with a type name define the same property twice with a different target type.");
						continue;
					}
					dict[propertyName] = propertyType;
				}
				// TODO: Recurse into subobjects and collections, see JavaScript ObjectGraph collectionReferenceFields field for key strings to use
			}
		}
		return [.. dict.Select(kvp => (Name: kvp.Key, Type: kvp.Value))];
	}
}
