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
public class JsonSerializationGenerator : IIncrementalGenerator
{
	public void Initialize(IncrementalGeneratorInitializationContext context)
	{
		//Debug.WriteLine("JsonSerializationGenerator.Initialize");

		var pipeline = context.SyntaxProvider.ForAttributeWithMetadataName(
			fullyQualifiedMetadataName: "Unclassified.ObjectData.Attributes.GenerateJsonSerializationAttribute",
			predicate: static (syntaxNode, _) => syntaxNode is ClassDeclarationSyntax,
			transform: static (context, _) =>
			{
				var classSymbol = context.TargetSymbol;
				bool baseTypeIsGenerated = classSymbol is INamedTypeSymbol namedClassSymbol &&
					namedClassSymbol.BaseType != null &&
					namedClassSymbol.BaseType.HasAttribute("Unclassified.ObjectData.Attributes.GenerateJsonSerializationAttribute");
				var derivedTypes = ((ITypeSymbol)classSymbol).GetDerivedTypesWithTypeNameAsStrings();
				EquatableList<string> errors = [];

				return new ClassModel(
					Namespace: GetNamespaceName(classSymbol.ContainingNamespace),
					Name: classSymbol.Name,
					IsAbstract: classSymbol.IsAbstract,
					BaseTypeIsGenerated: baseTypeIsGenerated,
					DerivedClasses: [.. derivedTypes],
					Properties: GetProperties(classSymbol, errors),
					SerializationFormats: [.. ((ITypeSymbol)classSymbol).GetSerializationFormats()],
					ReferenceFields: GetReferenceFields(classSymbol as INamedTypeSymbol, errors),
					Errors: errors);
			}
		);

		context.RegisterSourceOutput(pipeline, ExtendClass);
	}

	private static void ExtendClass(SourceProductionContext context, ClassModel classModel)
	{
		//Debug.WriteLine($"ExtendClass (JSON): {classModel.Namespace}, {classModel.Name}");
		List<string> errors = [.. classModel.Errors];
		if ((classModel.DerivedClasses.Count > 0 || classModel.Properties.Any(p => p.Name == "$type")) &&
			classModel.Properties.Any(p => p.Name == "Type"))
		{
			errors.Add($"The {classModel.Name} class cannot have a Type property because that name is reserved as type discriminator for derived classes.");
		}

		string resolvableInterface = "";
		StringBuilder serializeCode = new();
		StringBuilder deserializeCode = new();
		StringBuilder referenceFields = new();
		StringBuilder resolveMethod = new();
		foreach (var prop in classModel.Properties)
		{
			string camelCaseName = PascalToCamelCase(prop.Name);
			if (prop.SerializeId)
				camelCaseName += "Id";

			if (serializeCode.Length > 0)
				serializeCode.AppendLine().AppendIndent(2);

			if (prop.Name == "$type")
			{
				serializeCode.Append($@"writer.Write{prop.SerializeType}(global::Unclassified.ObjectData.ObjectGraph.TypeNameProperty, ""{prop.RealType}"");");
				continue;
			}

			if (prop.IsCollection || prop.IsArray)
			{
				string countName = prop.IsArray ? "Length" : "Count";
				serializeCode.AppendLine($@"writer.WritePropertyName(""{camelCaseName}"");");
				serializeCode.AppendLineIndented(2, $@"if ({prop.Name} != null && {prop.Name}.{countName} > 0)");
				serializeCode.AppendLineIndented(2, "{");
				serializeCode.AppendLineIndented(3, $@"writer.WriteStartArray();");

				serializeCode.AppendLineIndented(3, $@"foreach (var item in {prop.Name})");
				serializeCode.AppendLineIndented(3, "{");

				if (prop.SerializeType == "IJsonSerializableObject" || prop.SerializeType == "Object")
				{
					serializeCode.AppendLineIndented(4, $@"if (item != null)");
					serializeCode.AppendLineIndented(4, "{");
					serializeCode.AppendLineIndented(5, $@"writer.WriteStartObject();");
					if (prop.SerializeType == "IJsonSerializableObject")
						serializeCode.AppendLineIndented(5, $@"((global::Unclassified.ObjectData.IJsonSerializableObject)item).Serialize(writer);");
					else
						serializeCode.AppendLineIndented(5, $@"item.SerializeObject(writer);");
					serializeCode.AppendLineIndented(5, $@"writer.WriteEndObject();");
					serializeCode.AppendLineIndented(4, "}");
					serializeCode.AppendLineIndented(4, "else");
					serializeCode.AppendLineIndented(4, "{");
					serializeCode.AppendLineIndented(5, $@"writer.WriteNullValue();");
					serializeCode.AppendLineIndented(4, "}");
				}
				else
				{
					string readName = "item";
					if (prop.IsEnum)
					{
						serializeCode.AppendLineIndented(4, "var item2 = global::Unclassified.ObjectData.Generated.SerializeHelpers.PascalToCamelCase(item" + (prop.IsNullable ? "?" : "") + ".ToString(), " + (prop.IsEnumFlags ? "true" : "false") + ")" + (prop.IsNullable ? "" : "!") + ";");
						readName = "item2";
					}
					else if (prop.Serializer != "")
					{
						serializeCode.AppendLineIndented(4, $"var item2 = {prop.Serializer}.Serialize(item);");
						readName = "item2";
					}
					if (prop.IsNullable)
					{
						serializeCode.AppendLineIndented(4, $"if ({readName} != null)");
						serializeCode.AppendLineIndented(4, "{");
						serializeCode.AppendLineIndented(5, $@"writer.Write{prop.SerializeType}Value({readName});");
						serializeCode.AppendLineIndented(4, "}");
						serializeCode.AppendLineIndented(4, "else");
						serializeCode.AppendLineIndented(4, "{");
						serializeCode.AppendLineIndented(5, $@"writer.WriteNullValue();");
						serializeCode.AppendLineIndented(4, "}");
					}
					else
					{
						serializeCode.AppendLineIndented(4, $@"writer.Write{prop.SerializeType}Value({readName});");
					}
				}

				serializeCode.AppendLineIndented(3, "}");

				serializeCode.AppendLineIndented(3, $@"writer.WriteEndArray();");
				serializeCode.AppendLineIndented(2, "}");
				serializeCode.AppendLineIndented(2, "else");
				serializeCode.AppendLineIndented(2, "{");
				serializeCode.AppendLineIndented(3, $@"writer.WriteNullValue();");
				serializeCode.AppendIndented(2, "}");
			}
			else if (prop.SerializeType == "IJsonSerializableObject" || prop.SerializeType == "Object")
			{
				serializeCode.AppendLine($@"writer.WritePropertyName(""{camelCaseName}"");");
				serializeCode.AppendLineIndented(2, $@"if ({prop.Name} != null)");
				serializeCode.AppendLineIndented(2, "{");
				serializeCode.AppendLineIndented(3, $@"writer.WriteStartObject();");
				if (prop.SerializeType == "IJsonSerializableObject")
					serializeCode.AppendLineIndented(3, $@"((global::Unclassified.ObjectData.IJsonSerializableObject){prop.Name}).Serialize(writer);");
				else
					serializeCode.AppendLineIndented(3, $@"{prop.Name}.SerializeObject(writer);");
				serializeCode.AppendLineIndented(3, $@"writer.WriteEndObject();");
				serializeCode.AppendLineIndented(2, "}");
				serializeCode.AppendLineIndented(2, "else");
				serializeCode.AppendLineIndented(2, "{");
				serializeCode.AppendLineIndented(3, $@"writer.WriteNullValue();");
				serializeCode.AppendIndented(2, "}");
			}
			else
			{
				string readName =
					prop.SerializeId ? prop.Name + "?." + prop.ForeignKey + " ?? " + prop.Name + "_Id" :
					prop.IsEnum ? "global::Unclassified.ObjectData.Generated.SerializeHelpers.PascalToCamelCase(" + prop.Name + (prop.IsNullable ? "?" : "") + ".ToString(), " + (prop.IsEnumFlags ? "true" : "false") + ")" :
					prop.Serializer != "" ? $"{prop.Serializer}.Serialize({prop.Name})" :
					prop.Name;
				serializeCode.Append($@"writer.Write{prop.SerializeType}(""{camelCaseName}"", {readName});");
			}

			if (deserializeCode.Length > 0)
				deserializeCode.AppendLine().AppendIndent(3);
			deserializeCode.AppendLine($@"else if (propertyName == ""{camelCaseName}"")");
			deserializeCode.AppendLineIndented(3, "{");
			deserializeCode.AppendLineIndented(4, $@"if (reader.TokenType != JsonTokenType.Null)");
			deserializeCode.AppendLineIndented(4, "{");

			if (prop.IsCollection || prop.IsArray)
			{
				deserializeCode.AppendLineIndented(5, $@"if (reader.TokenType != JsonTokenType.StartArray)");
				deserializeCode.AppendLineIndented(6, $@"throw new JsonSerializationException($""Unexpected JSON token {{reader.TokenType}} for {prop.Name} property, expecting StartArray."", reader.TokenStartIndex);");

				string addTarget;
				if (prop.IsArray)
				{
					deserializeCode.AppendLineIndented(5, $@"List<{prop.RealType}> list = new();");
					addTarget = "list";
				}
				else
				{
					deserializeCode.AppendLineIndented(5, $@"{prop.Name} = new();");
					addTarget = prop.Name;
				}
				deserializeCode.AppendLineIndented(5, "while (reader.Read())");
				deserializeCode.AppendLineIndented(5, "{");
				deserializeCode.AppendLineIndented(6, "if (reader.TokenType == JsonTokenType.EndArray)");
				deserializeCode.AppendLineIndented(6, "{");
				deserializeCode.AppendLineIndented(7, "break;");
				deserializeCode.AppendLineIndented(6, "}");
				string expectedToken;
				if (prop.SerializeType == "IJsonSerializableObject" || prop.SerializeType == "Object")
				{
					expectedToken = "StartObject";
					deserializeCode.AppendLineIndented(6, $"else if (reader.TokenType == JsonTokenType.{expectedToken})");
					deserializeCode.AppendLineIndented(6, "{");
					if (prop.SerializeType == "IJsonSerializableObject")
					{
						// First determine derived type, if needed, then create the appropriate instance
						deserializeCode.AppendLineIndented(7, $"string? typeName = {prop.Type}.SerializationInfo.HasDerivedTypes ? global::Unclassified.ObjectData.ObjectGraph.ReadTypeName(reader) : null;");
						deserializeCode.AppendLineIndented(7, $"{prop.Type} item;");
						deserializeCode.AppendLineIndented(7, "try");
						deserializeCode.AppendLineIndented(7, "{");
						deserializeCode.AppendLineIndented(7, $"item = {prop.Type}.SerializationInfo.CreateInstance(typeName);");
						deserializeCode.AppendLineIndented(7, "}");
						deserializeCode.AppendLineIndented(7, "catch (ArgumentException ex)");
						deserializeCode.AppendLineIndented(7, "{");
						deserializeCode.AppendLineIndented(8, @"throw new JsonSerializationException(ex.Message, reader.TokenStartIndex, ex);");
						deserializeCode.AppendLineIndented(7, "}");
					}
					else
					{
						deserializeCode.AppendLineIndented(7, $"{prop.Type} item = new();");
					}
					if (prop.SerializeType == "IJsonSerializableObject")
						deserializeCode.AppendLineIndented(7, $@"((global::Unclassified.ObjectData.IJsonSerializableObject)item).Deserialize(ref reader);");
					else
						deserializeCode.AppendLineIndented(7, $@"item.DeserializeObject(ref reader);");
					deserializeCode.AppendLineIndented(7, $@"{addTarget}.Add(item);");
					deserializeCode.AppendLineIndented(6, "}");
				}
				else
				{
					expectedToken = prop.SerializeType;
					if (expectedToken == "Boolean")
					{
						deserializeCode.AppendLineIndented(6, $"else if (reader.TokenType == JsonTokenType.True || reader.TokenType == JsonTokenType.False)");
					}
					else
					{
						deserializeCode.AppendLineIndented(6, $"else if (reader.TokenType == JsonTokenType.{expectedToken})");
					}
					deserializeCode.AppendLineIndented(6, "{");
					string readMethod = GetReadMethod(prop.Type);
					deserializeCode.AppendIndent(7);
					if (prop.IsEnum)
						deserializeCode.AppendLine($@"{addTarget}.Add(reader.GetEnum<{prop.RealType}>());");
					else if (prop.Serializer != "")
						deserializeCode.AppendLine($@"{addTarget}.Add({prop.Serializer}.Deserialize(reader.{readMethod}()));");
					else
						deserializeCode.AppendLine($@"{addTarget}.Add(reader.{readMethod}()!);");
					deserializeCode.AppendLineIndented(6, "}");
				}
				if (prop.IsNullable)
				{
					deserializeCode.AppendLineIndented(6, $"else if (reader.TokenType == JsonTokenType.Null)");
					deserializeCode.AppendLineIndented(6, "{");
					if (prop.Serializer != "")
						deserializeCode.AppendLine($@"{addTarget}.Add({prop.Serializer}.Deserialize(null));");
					else
						deserializeCode.AppendLineIndented(7, $@"{addTarget}.Add(null);");
					deserializeCode.AppendLineIndented(6, "}");
				}
				deserializeCode.AppendLineIndented(6, "else");
				deserializeCode.AppendLineIndented(6, "{");
				deserializeCode.AppendLineIndented(7, $@"throw new JsonSerializationException($""Unexpected JSON token {{reader.TokenType}} for {prop.Name} property item, expecting {expectedToken}."", reader.TokenStartIndex);");
				deserializeCode.AppendLineIndented(6, "}");
				deserializeCode.AppendLineIndented(5, "}");
				if (prop.IsArray)
					deserializeCode.AppendLineIndented(5, $@"{prop.Name} = list.ToArray();");
			}
			else if (prop.SerializeType == "IJsonSerializableObject" || prop.SerializeType == "Object")
			{
				deserializeCode.AppendLineIndented(5, $@"if (reader.TokenType != JsonTokenType.StartObject)");
				deserializeCode.AppendLineIndented(6, $@"throw new JsonSerializationException($""Unexpected JSON token {{reader.TokenType}} for {prop.Name} property, expecting StartObject."", reader.TokenStartIndex);");

				if (prop.SerializeType == "IJsonSerializableObject")
				{
					// First determine derived type, if needed, then create the appropriate instance
					deserializeCode.AppendLineIndented(5, $"string? typeName = {prop.Type}.SerializationInfo.HasDerivedTypes ? global::Unclassified.ObjectData.ObjectGraph.ReadTypeName(reader) : null;");
					deserializeCode.AppendLineIndented(5, "try");
					deserializeCode.AppendLineIndented(5, "{");
					deserializeCode.AppendLineIndented(6, $"{prop.Name} = {prop.Type}.SerializationInfo.CreateInstance(typeName);");
					deserializeCode.AppendLineIndented(5, "}");
					deserializeCode.AppendLineIndented(5, "catch (ArgumentException ex)");
					deserializeCode.AppendLineIndented(5, "{");
					deserializeCode.AppendLineIndented(6, @"throw new JsonSerializationException(ex.Message, reader.TokenStartIndex, ex);");
					deserializeCode.AppendLineIndented(5, "}");
				}
				else
				{
					deserializeCode.AppendLineIndented(5, $@"{prop.Name} = new();");
				}
				if (prop.SerializeType == "IJsonSerializableObject")
					deserializeCode.AppendLineIndented(5, $@"((global::Unclassified.ObjectData.IJsonSerializableObject){prop.Name}).Deserialize(ref reader);");
				else
					deserializeCode.AppendLineIndented(5, $@"{prop.Name}.DeserializeObject(ref reader);");
			}
			else
			{
				if (prop.SerializeType == "Boolean")
				{
					deserializeCode.AppendLineIndented(5, $@"if (reader.TokenType != JsonTokenType.True && reader.TokenType != JsonTokenType.False)");
				}
				else
				{
					deserializeCode.AppendLineIndented(5, $@"if (reader.TokenType != JsonTokenType.{prop.SerializeType})");
				}
				deserializeCode.AppendLineIndented(6, $@"throw new JsonSerializationException($""Unexpected JSON token {{reader.TokenType}} for {prop.Name} property, expecting {prop.SerializeType}."", reader.TokenStartIndex);");

				string readMethod = GetReadMethod(prop.Type);
				deserializeCode.AppendIndent(5);
				if (prop.SerializeId)
					deserializeCode.AppendLine($@"{prop.Name}_Id = reader.{readMethod}()!;");
				else if (prop.IsEnum)
					deserializeCode.AppendLine($@"{prop.Name} = reader.GetEnum<{prop.RealType}>();");
				else if (prop.Serializer != "")
					deserializeCode.AppendLine($@"{prop.Name} = {prop.Serializer}.Deserialize(reader.{readMethod}()!);");
				else
					deserializeCode.AppendLine($@"{prop.Name} = reader.{readMethod}()!;");
			}

			deserializeCode.AppendLineIndented(4, "}");
			AppendNullAssignment(deserializeCode, prop);
			deserializeCode.AppendLineIndented(4, @"propertyName = """";");
			deserializeCode.AppendIndented(3, "}");

			if (prop.SerializeId && !classModel.SerializationFormats.Contains("Lys"))
			{
				if (referenceFields.Length == 0)
					referenceFields.AppendLine();
				referenceFields.AppendLine();
				referenceFields.AppendIndented(1, $@"private {prop.Type}? {prop.Name}_Id;");

				resolvableInterface = ", IResolvableObject";
			}
		}

		if (resolvableInterface != "")
		{
			resolveMethod.AppendLine().AppendLine();
			resolveMethod.AppendLineIndented(1, "void IResolvableObject.ResolveIds(ObjectGraph objectGraph)");
			resolveMethod.AppendLineIndented(1, "{");
			foreach (var prop in classModel.Properties.Where(p => p.SerializeId))
			{
				resolveMethod.AppendLineIndented(2, $"if ({prop.Name}_Id != null)");
				resolveMethod.AppendLineIndented(2, "{");
				resolveMethod.AppendLineIndented(3, $"{prop.Name} = objectGraph.Find<{prop.RealType}>({prop.Name}_Id);");
				// An unresolved ID is kept and written again while the property is null
				resolveMethod.AppendLineIndented(3, $"if ({prop.Name} != null)");
				resolveMethod.AppendLineIndented(4, $"{prop.Name}_Id = null;");
				resolveMethod.AppendLineIndented(2, "}");
			}
			resolveMethod.AppendIndented(1, "}");
		}

		string newInternalClass = classModel.BaseTypeIsGenerated ? "new " : "";

		string hasDerivedTypes = classModel.DerivedClasses.Count > 0 ? "true" : "false";

		StringBuilder createInstance = new();
		if (classModel.DerivedClasses.Count > 0)
		{
			createInstance.AppendLine("typeName switch");
			createInstance.AppendLineIndented(2, "{");
			foreach (var (className, typeName) in classModel.DerivedClasses)
			{
				createInstance.AppendLineIndented(3, $@"""{typeName}"" => new {className}(),");
			}
			// Not target-typed: the switch expression takes the type of the derived class arms
			if (!classModel.IsAbstract)
				createInstance.AppendLineIndented(3, $@""""" or null => new {classModel.Name}(),");
			else
				createInstance.AppendLineIndented(3, $@""""" or null => throw new ArgumentException(""Type name missing, base class \""{classModel.Name}\"" is abstract.""),");
			createInstance.AppendLineIndented(3, $@"_ => throw new ArgumentException($""Type name \""{{typeName}}\"" for base class \""{classModel.Name}\"" not recognised."")");
			createInstance.AppendIndented(2, "}");
		}
		else if (!classModel.IsAbstract)
		{
			createInstance.Append("new()");
		}
		else
		{
			createInstance.Append("default!");
			errors.Add($"The {classModel.Name} class is abstract and no derived classes have been found.");
		}

		string serializationInternalClass = "";
		string keyFieldCode = "null";
		var keyProp = classModel.Properties.FirstOrDefault(p => p.IsKey);
		if (keyProp != null)
			keyFieldCode = $"\"{PascalToCamelCase(keyProp.Name)}\"";
		if (!classModel.SerializationFormats.Contains("Lys"))
		{
			serializationInternalClass = $$"""


					internal static {{newInternalClass}}SerializationInfo<{{classModel.Name}}> SerializationInfo { get; } = new()
					{
						HasDerivedTypes = {{hasDerivedTypes}},
						CreateInstance = typeName => {{createInstance}},
						KeyField = {{keyFieldCode}},
						ReferenceFields =
						{{{string.Join("", classModel.ReferenceFields.Select(field => $$"""

										{ "{{field.Name}}", typeof({{field.Type}}) },
							"""))}}
						}
					};
				""";
		}

		var sourceText = SourceText.From($$"""
			#nullable enable
			{{FormatErrors(errors)}}
			using System.Text.Json;
			using Unclassified.ObjectData;
			using Unclassified.ObjectData.Generated;
			{{FormatNamespaceDeclaration(classModel.Namespace)}}
			partial class {{classModel.Name}} : IJsonSerializableObject{{resolvableInterface}}
			{
				void IJsonSerializableObject.Serialize(Utf8JsonWriter writer)
				{
					{{serializeCode}}
				}

				void IJsonSerializableObject.Deserialize(ref Utf8JsonReader reader)
				{
					string propertyName = "";
					while (reader.Read())
					{
						if (reader.TokenType == JsonTokenType.PropertyName)
						{
							propertyName = reader.GetString()!;
						}
						{{deserializeCode}}
						else if (reader.TokenType == JsonTokenType.EndObject)
						{
							return;
						}
						else
						{
							// Ignore unknown properties
							if (reader.TokenType == JsonTokenType.StartObject ||
								reader.TokenType == JsonTokenType.StartArray)
							{
								// Skip level
								reader.Skip();
							}
							propertyName = "";
						}
					}
				}{{referenceFields}}{{resolveMethod}}{{serializationInternalClass}}
			}
			""", Encoding.UTF8);

		context.AddSource($"{Hash(classModel.Namespace, 4)}.{classModel.Name}.Json.g.cs", sourceText);
	}

	private static EquatableList<PropertyModel> GetProperties(ISymbol classSymbol, List<string> errors)
	{
		EquatableList<PropertyModel> properties = [];

		if (classSymbol is INamedTypeSymbol namedTypeSymbol)
		{
			foreach (IPropertySymbol classProperty in namedTypeSymbol.GetAllProperties())
			{
				bool isKey = classProperty.HasAttribute("System.ComponentModel.DataAnnotations.KeyAttribute");
				bool serializeId = classProperty.HasAttribute("Unclassified.ObjectData.Attributes.SerializeIdAttribute");
				string foreignKey = "";

				ITypeSymbol propertyType = classProperty.Type;

				bool isCollection = false;
				bool isArray = false;
				if (propertyType.TryGetCollectionItemType(out var itemType))
				{
					isCollection = true;
					propertyType = itemType!;
				}
				else if (propertyType.TryGetArrayItemType(out itemType))
				{
					isArray = true;
					propertyType = itemType!;
				}

				bool isNullable = propertyType.IsNullable();
				// Resolve nullable value type to actual value type
				if (isNullable &&
					propertyType.TryGetNullableValueUnderlyingType(out var underlyingType))
					propertyType = underlyingType!;

				bool isEnum = propertyType.IsEnum();
				bool isEnumFlags = propertyType.IsEnumFlags();

				//Debug.WriteLine("Property " + classProperty.Name + ": " + classProperty.Type + ", " +
				//	"collection:" + isCollection + ", " +
				//	"array:" + isArray + ", ");

				string realType = propertyType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
				string serializeType;
				bool isIJsonSerializableObject = false;
				if (serializeId)
				{
					var foreignKeyProperty = ((INamedTypeSymbol)propertyType).GetKeyProperty();
					if (foreignKeyProperty == null)
					{
						errors.Add($"The type {propertyType.Name} does not have a property with the Key attribute, so SerializeId cannot be used.");
						continue;
					}
					serializeType = foreignKeyProperty.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) ?? "";
					foreignKey = foreignKeyProperty.Name;
				}
				else
				{
					isIJsonSerializableObject =
						// Already implemented
						propertyType.ImplementsInterface("Unclassified.ObjectData.IJsonSerializableObject") ||
						// Implementation will be added by the source generator
						propertyType.HasAttribute("Unclassified.ObjectData.Attributes.GenerateJsonSerializationAttribute");
					serializeType = realType;
					if (isEnum)
						serializeType = "string";
				}

				string jsonType = GetJsonType(serializeType, isIJsonSerializableObject);
				string serializer = "";
				if (jsonType == "Object" &&
					classProperty.HasAttribute("Unclassified.ObjectData.Attributes.SerializeWithAttribute"))
				{
					var serializerType = classProperty.GetAttributes()
						.First(a => a.AttributeClass?.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat).StartsWith("global::Unclassified.ObjectData.Attributes.SerializeWithAttribute<") == true)
						.AttributeClass!.TypeArguments[0];
					serializer = serializerType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
					var serializeMethod = serializerType.GetMembers("Serialize")
						.OfType<IMethodSymbol>()
						.Single(m =>
							m.Parameters.Length == 1 &&
							m.Parameters[0].Type.Equals(propertyType, SymbolEqualityComparer.Default) &&
							!m.ReturnsVoid);
					var returnType = serializeMethod.ReturnType;

					isNullable = returnType.IsNullable();
					if (isNullable &&
						returnType.TryGetNullableValueUnderlyingType(out underlyingType))
						returnType = underlyingType!;

					serializeType = returnType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
					jsonType = GetJsonType(serializeType, false);
				}
				if (jsonType == "Object" &&
					propertyType.GetSerializerForType(classSymbol.ContainingAssembly) is ITypeSymbol serializerType2)
				{
					serializer = serializerType2.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
					var serializeMethod = serializerType2.GetMembers("Serialize")
						.OfType<IMethodSymbol>()
						.SingleOrDefault(m =>
							m.Parameters.Length == 1 &&
							m.Parameters[0].Type.Equals(propertyType, SymbolEqualityComparer.Default) &&
							!m.ReturnsVoid);
					var returnType = serializeMethod.ReturnType;

					isNullable = returnType.IsNullable();
					if (isNullable &&
						returnType.TryGetNullableValueUnderlyingType(out underlyingType))
						returnType = underlyingType!;

					serializeType = returnType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
					jsonType = GetJsonType(serializeType, false);
				}

				properties.Add(new(
					IsKey: isKey,
					SerializeId: serializeId,
					ForeignKey: foreignKey,
					Name: classProperty.Name,
					Type: serializeType,
					SerializeType: jsonType,
					RealType: realType,
					IsEnum: isEnum,
					IsEnumFlags: isEnumFlags,
					IsNullable: isNullable,
					IsNullableProperty: CanHoldNull(classProperty.Type),
					IsCollection: isCollection,
					IsArray: isArray,
					Serializer: serializer));
			}

			string? typeName = namedTypeSymbol.GetAttributeConstructorArgument("Unclassified.ObjectData.Attributes.SerializationTypeNameAttribute", 0);
			if (typeName != null)
			{
				string? keyField = properties.FirstOrDefault(p => p.IsKey)?.Name;
				int insertIndex = properties.FirstOrDefault()?.Name == keyField ? 1 : 0;
				properties.Insert(insertIndex, new(
					IsKey: false,
					SerializeId: false,
					ForeignKey: "",
					Name: "$type",
					Type: "string",
					SerializeType: "String",
					RealType: typeName,   // alternate field meaning
					IsEnum: false,
					IsEnumFlags: false,
					IsNullable: false,
					IsNullableProperty: false,
					IsCollection: false,
					IsArray: false,
					Serializer: ""));
			}
		}

		return properties;
	}

	private static string GetReadMethod(string type) => type switch
	{
		"sbyte" => "GetSByteValue",
		"byte" => "GetByteValue",
		"short" => "GetInt16Value",
		"ushort" => "GetUInt16Value",
		"int" => "GetInt32Value",
		"uint" => "GetUInt32Value",
		"long" => "GetInt64Value",
		"ulong" => "GetUInt64Value",
		"float" => "GetSingleValue",
		"double" => "GetDoubleValue",
		"decimal" => "GetDecimalValue",
		"bool" => "GetBoolean",
		"string" => "GetString",
		"global::System.DateTimeOffset" => "GetDateTimeOffsetValue",
		"global::System.DateTime" => "GetDateTimeValue",
		"global::System.DateOnly" => "GetDateOnly",
		"global::System.TimeOnly" => "GetTimeOnly",
		_ => "GetUnknown<" + type + ">"
	};

	private static string GetJsonType(string type, bool isIJsonSerializableObject) => type switch
	{
		"byte" or "sbyte" or "short" or "ushort" or "int" or "uint" or "long" or "ulong" => "Number",
		"float" or "double" or "decimal" => "Number",
		"string" => "String",
		"bool" => "Boolean",
		"global::System.DateTimeOffset" => "String",
		"global::System.DateTime" => "String",
		"global::System.DateOnly" => "String",
		"global::System.TimeOnly" => "String",
		_ when isIJsonSerializableObject => "IJsonSerializableObject",
		_ => "Object"
	};
}
