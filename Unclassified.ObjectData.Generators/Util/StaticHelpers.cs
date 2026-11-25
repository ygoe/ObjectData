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

	public static Dictionary<string, string> GetReferenceFields(INamedTypeSymbol? namedTypeSymbol)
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
						throw new Exception($"The type {namedTypeSymbol.ToDisplayString()} or one of its derived classes with a type name define the same property twice with a different target type.");
					dict[propertyName] = propertyType;
				}
				// TODO: Recurse into subobjects and collections, see JavaScript ObjectGraph collectionReferenceFields field for key strings to use
			}
		}
		return dict;
	}
}
