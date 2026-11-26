using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using Unclassified.ObjectData.Generators.Extensions;
using Unclassified.ObjectData.Generators.Models;
using Unclassified.ObjectData.Generators.Util;

using static Unclassified.ObjectData.Generators.Util.StaticHelpers;

namespace Unclassified.ObjectData.Generators;

[Generator]
public class ObjectGraphGenerator : IIncrementalGenerator
{
	public void Initialize(IncrementalGeneratorInitializationContext context)
	{
		var pipeline = context.SyntaxProvider.ForAttributeWithMetadataName(
			fullyQualifiedMetadataName: "Unclassified.ObjectData.Attributes.GenerateInitializationAttribute",
			predicate: static (syntaxNode, _) => syntaxNode is ClassDeclarationSyntax,
			transform: static (context, _) =>
			{
				var classSymbol = context.TargetSymbol;

				bool hasParameterlessConstructor = ((INamedTypeSymbol)classSymbol).Constructors
					.Any(c => c.Parameters.Length == 0 && !c.IsImplicitlyDeclared);
				bool hasInitializeMethod = ((INamedTypeSymbol)classSymbol).GetMembers("Initialize")
					.OfType<IMethodSymbol>()
					.Any(m => m.Parameters.Length == 0);
				EquatableList<string> errors = [];

				return new ObjectGraphModel(
					Namespace: GetNamespaceName(classSymbol.ContainingNamespace),
					Name: classSymbol.Name,
					HasParameterlessConstructor: hasParameterlessConstructor,
					HasInitializeMethod: hasInitializeMethod,
					Properties: GetProperties(classSymbol, errors),
					Errors: errors);
			}
		);

		context.RegisterSourceOutput(pipeline, ExtendClass);
	}

	private static void ExtendClass(SourceProductionContext context, ObjectGraphModel objectGraphModel)
	{
		StringBuilder collectionsCode = new();
		foreach (var prop in objectGraphModel.Properties)
		{
			if (collectionsCode.Length > 0)
				collectionsCode.AppendLine().AppendIndent(2);

			collectionsCode.AppendLine($@"AddCollection({prop.Name} = new()");
			collectionsCode.AppendLineIndented(2, "{");
			collectionsCode.AppendLineIndented(3, $@"Name = ""{PascalToCamelCase(prop.Name)}"",");
			collectionsCode.AppendLineIndented(3, $"KeySelector = o => o.{prop.KeyName},");
			collectionsCode.AppendLineIndented(3, $"KeyField = {prop.Type}.SerializationInfo.KeyField,");
			collectionsCode.AppendLineIndented(3, $"HasDerivedTypes = {prop.Type}.SerializationInfo.HasDerivedTypes,");
			collectionsCode.AppendLineIndented(3, $"CreateInstance = {prop.Type}.SerializationInfo.CreateInstance");
			collectionsCode.AppendIndented(2, "});");
		}

		foreach (var prop in objectGraphModel.Properties)
		{
			if (collectionsCode.Length > 0)
				collectionsCode.AppendLine();
			collectionsCode.AppendLineIndented(2, $@"CollectionInfo[""{PascalToCamelCase(prop.Name)}""] = (");
			collectionsCode.AppendLineIndented(3, $@"{prop.Type}.SerializationInfo.KeyField!,");
			collectionsCode.AppendLineIndented(3, $@"{prop.Type}.SerializationInfo.HasDerivedTypes,");
			collectionsCode.AppendLineIndented(3, $@"{prop.Type}.SerializationInfo.ReferenceFields");
			collectionsCode.AppendIndented(4, $@".ToDictionary(kvp => kvp.Key, kvp => ObjectCollections[kvp.Value].Name));");
		}

		List<string> errors = [.. objectGraphModel.Errors];
		if (objectGraphModel.HasParameterlessConstructor)
		{
			errors.Add($"The class {objectGraphModel.Name} cannot have a parameterless constructor as it will be generated. Define a separate Initialize() method instead, it will be called from the generated constructor.");
		}
		if (objectGraphModel.HasInitializeMethod)
		{
			if (collectionsCode.Length > 0)
			{
				collectionsCode.AppendLine();
				collectionsCode.AppendLine();
			}
			collectionsCode.AppendIndented(2, "Initialize();");
		}

		var sourceText = SourceText.From($$"""
			#nullable enable
			{{FormatErrors(errors)}}
			using System.Collections.Generic;
			using Unclassified.ObjectData;
			using Unclassified.ObjectData.Lys;
			{{FormatNamespaceDeclaration(objectGraphModel.Namespace)}}
			partial class {{objectGraphModel.Name}}
			{
				/// <summary>
				/// Initializes an empty object graph with all its collections.
				/// </summary>
				public {{objectGraphModel.Name}}()
				{
					{{collectionsCode}}
				}

				/// <summary>
				/// Describes each collection by its serialized name: the name of its key property, whether
				/// its items have derived types, and the collection that each reference property refers to.
				/// </summary>
				public Dictionary<string, (string KeyField, bool HasDerivedTypes, Dictionary<string, string> ReferenceFields)> CollectionInfo { get; } = [];
			}
			""", Encoding.UTF8);

		string hintName = objectGraphModel.Namespace != "" ?
			$"{objectGraphModel.Namespace}.{objectGraphModel.Name}.g.cs" :
			$"{objectGraphModel.Name}.g.cs";
		context.AddSource(hintName, sourceText);
	}

	private static EquatableList<ObjectCollectionModel> GetProperties(
		ISymbol classSymbol,
		List<string> errors)
	{
		EquatableList<ObjectCollectionModel> properties = [];

		if (classSymbol is INamedTypeSymbol namedTypeSymbol)
		{
			foreach (IPropertySymbol classProperty in namedTypeSymbol.GetObjectCollectionProperties())
			{
				ITypeSymbol propertyType = classProperty.Type;

				if (propertyType is INamedTypeSymbol namedType &&
					namedType.IsGenericType &&
					namedType.ConstructUnboundGenericType() is { } genericType &&
					genericType.Name == "ObjectCollection" &&
					genericType.ContainingNamespace.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) == "global::Unclassified.ObjectData" &&
					genericType.TypeArguments.Length >= 1)
				{
					//Debug.WriteLine("Collection Property " + classProperty.Name + ": " + classProperty.Type + ", " +
					//	"type:" + namedType.TypeArguments[0].Name);

					var collectionType = (INamedTypeSymbol)namedType.TypeArguments[0];

					var keyProperty = collectionType.GetKeyProperty();
					if (keyProperty == null)
					{
						errors.Add($"The type {collectionType.Name} does not have a property with the Key attribute.");
						continue;
					}
					properties.Add(new(
						Name: classProperty.Name,
						Type: collectionType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
						KeyName: keyProperty.Name));
				}
			}
		}

		return properties;
	}
}
