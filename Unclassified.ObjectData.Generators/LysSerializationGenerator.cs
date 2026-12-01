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
public class LysSerializationGenerator : IIncrementalGenerator
{
	public void Initialize(IncrementalGeneratorInitializationContext context)
	{
		//Debug.WriteLine("LysSerializationGenerator.Initialize");

		var pipeline = context.SyntaxProvider.ForAttributeWithMetadataName(
			fullyQualifiedMetadataName: "Unclassified.ObjectData.Attributes.GenerateLysSerializationAttribute",
			predicate: static (syntaxNode, _) => syntaxNode is ClassDeclarationSyntax,
			transform: static (context, _) =>
			{
				var classSymbol = context.TargetSymbol;
				bool baseTypeIsGenerated = classSymbol is INamedTypeSymbol namedClassSymbol &&
					namedClassSymbol.BaseType != null &&
					namedClassSymbol.BaseType.HasAttribute("Unclassified.ObjectData.Attributes.GenerateLysSerializationAttribute");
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
		//Debug.WriteLine($"ExtendClass (Lys): {classModel.Namespace}, {classModel.Name}");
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
				serializeCode.Append($@"writer.Write{prop.SerializeType}Property(global::Unclassified.ObjectData.ObjectGraph.TypeNameProperty, ""{prop.RealType}"");");
				continue;
			}

			if (prop.IsCollection || prop.IsArray)
			{
				string countName = prop.IsArray ? "Length" : "Count";
				serializeCode.AppendLine($@"writer.WritePropertyName(""{camelCaseName}"");");
				serializeCode.AppendLineIndented(2, $@"if ({prop.Name} != null && {prop.Name}.{countName} > 0)");
				serializeCode.AppendLineIndented(2, "{");
				serializeCode.AppendLineIndented(3, $@"writer.StartList();");

				serializeCode.AppendLineIndented(3, $@"foreach (var item in {prop.Name})");
				serializeCode.AppendLineIndented(3, "{");

				if (prop.SerializeType == "ILysSerializableObject" || prop.SerializeType == "Object")
				{
					serializeCode.AppendLineIndented(4, $@"if (item != null)");
					serializeCode.AppendLineIndented(4, "{");
					serializeCode.AppendLineIndented(5, $@"writer.StartObject();");
					if (prop.SerializeType == "ILysSerializableObject")
						serializeCode.AppendLineIndented(5, $@"((global::Unclassified.ObjectData.ILysSerializableObject)item).Serialize(writer);");
					else
						serializeCode.AppendLineIndented(5, $@"item.SerializeObject(writer);");
					serializeCode.AppendLineIndented(5, $@"writer.EndObjectOrList();");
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

				serializeCode.AppendLineIndented(3, $@"writer.EndObjectOrList();");
				serializeCode.AppendLineIndented(2, "}");
				serializeCode.AppendLineIndented(2, "else");
				serializeCode.AppendLineIndented(2, "{");
				serializeCode.AppendLineIndented(3, $@"writer.WriteNullValue();");
				serializeCode.AppendIndented(2, "}");
			}
			else if (prop.SerializeType == "ILysSerializableObject" || prop.SerializeType == "Object")
			{
				serializeCode.AppendLine($@"writer.WritePropertyName(""{camelCaseName}"");");
				serializeCode.AppendLineIndented(2, $@"if ({prop.Name} != null)");
				serializeCode.AppendLineIndented(2, "{");
				serializeCode.AppendLineIndented(3, $@"writer.StartObject();");
				if (prop.SerializeType == "ILysSerializableObject")
					serializeCode.AppendLineIndented(3, $@"((global::Unclassified.ObjectData.ILysSerializableObject){prop.Name}).Serialize(writer);");
				else
					serializeCode.AppendLineIndented(3, $@"{prop.Name}.SerializeObject(writer);");
				serializeCode.AppendLineIndented(3, $@"writer.EndObjectOrList();");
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
				serializeCode.Append($@"writer.Write{prop.SerializeType}Property(""{camelCaseName}"", {readName});");
			}

			if (deserializeCode.Length > 0)
				deserializeCode.AppendLine().AppendIndent(3);
			deserializeCode.AppendLine($@"else if (propertyName == ""{camelCaseName}"")");
			deserializeCode.AppendLineIndented(3, "{");
			deserializeCode.AppendLineIndented(4, $@"if (reader.TokenType != LysTokenType.NullValue)");
			deserializeCode.AppendLineIndented(4, "{");

			if (prop.IsCollection || prop.IsArray)
			{
				deserializeCode.AppendLineIndented(5, $@"if (reader.TokenType != LysTokenType.StartList)");
				deserializeCode.AppendLineIndented(6, $@"throw new LysSerializationException($""Unexpected Lys token {{reader.TokenType}} for {prop.Name} property, expecting StartList."", reader.TokenLineNumber, reader.TokenBytePositionInLine);");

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
				deserializeCode.AppendLineIndented(6, "if (reader.TokenType == LysTokenType.EndObjectOrList)");
				deserializeCode.AppendLineIndented(6, "{");
				deserializeCode.AppendLineIndented(7, "break;");
				deserializeCode.AppendLineIndented(6, "}");
				string expectedToken;
				if (prop.SerializeType == "ILysSerializableObject" || prop.SerializeType == "Object")
				{
					expectedToken = "StartObject";
					deserializeCode.AppendLineIndented(6, $"else if (reader.TokenType == LysTokenType.{expectedToken})");
					deserializeCode.AppendLineIndented(6, "{");
					if (prop.SerializeType == "ILysSerializableObject")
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
						deserializeCode.AppendLineIndented(8, @"throw new LysSerializationException(ex.Message, reader.TokenLineNumber, reader.TokenBytePositionInLine, ex);");
						deserializeCode.AppendLineIndented(7, "}");
					}
					else
					{
						deserializeCode.AppendLineIndented(7, $"{prop.Type} item = new();");
					}
					if (prop.SerializeType == "ILysSerializableObject")
						deserializeCode.AppendLineIndented(7, $@"((global::Unclassified.ObjectData.ILysSerializableObject)item).Deserialize(ref reader);");
					else
						deserializeCode.AppendLineIndented(7, $@"item.DeserializeObject(ref reader);");
					deserializeCode.AppendLineIndented(7, $@"{addTarget}.Add(item);");
					deserializeCode.AppendLineIndented(6, "}");
				}
				else
				{
					string[] tokenTypes = GetAcceptedTokenTypes(prop.SerializeType);
					expectedToken = string.Join(" or ", tokenTypes);
					string isAccepted = string.Join(" || ", tokenTypes.Select(t => $"reader.TokenType == LysTokenType.{t}"));
					deserializeCode.AppendLineIndented(6, $"else if ({isAccepted})");
					deserializeCode.AppendLineIndented(6, "{");
					string readMethod = GetReadMethod(prop.Type);
					string readStatement =
						prop.IsEnum ? $@"{addTarget}.Add(reader.GetEnum<{prop.RealType}>());" :
						prop.Serializer != "" ? $@"{addTarget}.Add({prop.Serializer}.Deserialize(reader.{readMethod}()));" :
						$@"{addTarget}.Add(reader.{readMethod}()!);";
					AppendValueRead(deserializeCode, 7, readStatement);
					deserializeCode.AppendLineIndented(6, "}");
				}
				if (prop.IsNullable)
				{
					deserializeCode.AppendLineIndented(6, $"else if (reader.TokenType == LysTokenType.NullValue)");
					deserializeCode.AppendLineIndented(6, "{");
					if (prop.Serializer != "")
						deserializeCode.AppendLine($@"{addTarget}.Add({prop.Serializer}.Deserialize(null));");
					else
						deserializeCode.AppendLineIndented(7, $@"{addTarget}.Add(null);");
					deserializeCode.AppendLineIndented(6, "}");
				}
				deserializeCode.AppendLineIndented(6, "else");
				deserializeCode.AppendLineIndented(6, "{");
				deserializeCode.AppendLineIndented(7, $@"throw new LysSerializationException($""Unexpected Lys token {{reader.TokenType}} for {prop.Name} property item, expecting {expectedToken}."", reader.TokenLineNumber, reader.TokenBytePositionInLine);");
				deserializeCode.AppendLineIndented(6, "}");
				deserializeCode.AppendLineIndented(5, "}");
				if (prop.IsArray)
					deserializeCode.AppendLineIndented(5, $@"{prop.Name} = list.ToArray();");
			}
			else if (prop.SerializeType == "ILysSerializableObject" || prop.SerializeType == "Object")
			{
				deserializeCode.AppendLineIndented(5, $@"if (reader.TokenType != LysTokenType.StartObject)");
				deserializeCode.AppendLineIndented(6, $@"throw new LysSerializationException($""Unexpected Lys token {{reader.TokenType}} for {prop.Name} property, expecting StartObject."", reader.TokenLineNumber, reader.TokenBytePositionInLine);");

				if (prop.SerializeType == "ILysSerializableObject")
				{
					// First determine derived type, if needed, then create the appropriate instance
					deserializeCode.AppendLineIndented(5, $"string? typeName = {prop.Type}.SerializationInfo.HasDerivedTypes ? global::Unclassified.ObjectData.ObjectGraph.ReadTypeName(reader) : null;");
					deserializeCode.AppendLineIndented(5, "try");
					deserializeCode.AppendLineIndented(5, "{");
					deserializeCode.AppendLineIndented(6, $"{prop.Name} = {prop.Type}.SerializationInfo.CreateInstance(typeName);");
					deserializeCode.AppendLineIndented(5, "}");
					deserializeCode.AppendLineIndented(5, "catch (ArgumentException ex)");
					deserializeCode.AppendLineIndented(5, "{");
					deserializeCode.AppendLineIndented(6, @"throw new LysSerializationException(ex.Message, reader.TokenLineNumber, reader.TokenBytePositionInLine, ex);");
					deserializeCode.AppendLineIndented(5, "}");
				}
				else
				{
					deserializeCode.AppendLineIndented(5, $@"{prop.Name} = new();");
				}
				if (prop.SerializeType == "ILysSerializableObject")
					deserializeCode.AppendLineIndented(5, $@"((global::Unclassified.ObjectData.ILysSerializableObject){prop.Name}).Deserialize(ref reader);");
				else
					deserializeCode.AppendLineIndented(5, $@"{prop.Name}.DeserializeObject(ref reader);");
			}
			else
			{
				string[] tokenTypes = GetAcceptedTokenTypes(prop.SerializeType);
				string isRejected = string.Join(" && ", tokenTypes.Select(t => $"reader.TokenType != LysTokenType.{t}"));
				deserializeCode.AppendLineIndented(5, $@"if ({isRejected})");
				deserializeCode.AppendLineIndented(6, $@"throw new LysSerializationException($""Unexpected Lys token {{reader.TokenType}} for {prop.Name} property, expecting {string.Join(" or ", tokenTypes)}."", reader.TokenLineNumber, reader.TokenBytePositionInLine);");

				string readMethod = GetReadMethod(prop.Type);
				string readStatement =
					prop.SerializeId ? $@"{prop.Name}_Id = reader.{readMethod}()!;" :
					prop.IsEnum ? $@"{prop.Name} = reader.GetEnum<{prop.RealType}>();" :
					prop.Serializer != "" ? $@"{prop.Name} = {prop.Serializer}.Deserialize(reader.{readMethod}()!);" :
					$@"{prop.Name} = reader.{readMethod}()!;";
				AppendValueRead(deserializeCode, 5, readStatement);
			}

			deserializeCode.AppendLineIndented(4, "}");
			AppendNullAssignment(deserializeCode, prop);
			deserializeCode.AppendLineIndented(4, @"propertyName = """";");
			deserializeCode.AppendIndented(3, "}");

			if (prop.SerializeId)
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

		var sourceText = SourceText.From($$"""
			#nullable enable
			{{FormatErrors(errors)}}
			using Unclassified.ObjectData;
			using Unclassified.ObjectData.Lys;
			{{FormatNamespaceDeclaration(classModel.Namespace)}}
			partial class {{classModel.Name}} : ILysSerializableObject{{resolvableInterface}}
			{
				void ILysSerializableObject.Serialize(Utf8LysWriter writer)
				{
					{{serializeCode}}
				}

				void ILysSerializableObject.Deserialize(ref Utf8LysReader reader)
				{
					string propertyName = "";
					while (reader.Read())
					{
						if (reader.TokenType == LysTokenType.PropertyName)
						{
							propertyName = reader.GetString()!;
						}
						{{deserializeCode}}
						else if (reader.TokenType == LysTokenType.EndObjectOrList)
						{
							return;
						}
						else
						{
							// Ignore unknown properties
							if (reader.TokenType == LysTokenType.StartObject ||
								reader.TokenType == LysTokenType.StartList)
							{
								// Skip level
								reader.SkipCurrentLevel();
							}
							propertyName = "";
						}
					}
				}{{referenceFields}}{{resolveMethod}}{{serializationInternalClass}}
			}
			""", Encoding.UTF8);

		context.AddSource($"{Hash(classModel.Namespace, 4)}.{classModel.Name}.Lys.g.cs", sourceText);
	}

	/// <summary>
	/// Appends <paramref name="readStatement"/>, which reads a value with the reader, so that the
	/// reader's <c>LysException</c> for a value it cannot convert is thrown as
	/// <c>LysSerializationException</c>, like the errors about a wrong token.
	/// </summary>
	private static void AppendValueRead(StringBuilder code, int tabCount, string readStatement)
	{
		code.AppendLineIndented(tabCount, "try");
		code.AppendLineIndented(tabCount, "{");
		code.AppendLineIndented(tabCount + 1, readStatement);
		code.AppendLineIndented(tabCount, "}");
		code.AppendLineIndented(tabCount, "catch (LysException ex) when (ex is not LysSerializationException)");
		code.AppendLineIndented(tabCount, "{");
		code.AppendLineIndented(tabCount + 1, "throw new LysSerializationException(ex);");
		code.AppendLineIndented(tabCount, "}");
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
				bool isILysSerializableObject = false;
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
					isILysSerializableObject =
						// Already implemented
						propertyType.ImplementsInterface("Unclassified.ObjectData.ILysSerializableObject") ||
						// Implementation will be added by the source generator
						propertyType.HasAttribute("Unclassified.ObjectData.Attributes.GenerateLysSerializationAttribute");
					serializeType = realType;
					if (isEnum)
						serializeType = "string";
				}

				string lysType = GetLysType(serializeType, isILysSerializableObject);
				string serializer = "";
				if (lysType == "Object" &&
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
					lysType = GetLysType(serializeType, false);
				}
				if (lysType == "Object" &&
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
					lysType = GetLysType(serializeType, false);
				}

				properties.Add(new(
					IsKey: isKey,
					SerializeId: serializeId,
					ForeignKey: foreignKey,
					Name: classProperty.Name,
					Type: serializeType,
					SerializeType: lysType,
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

	/// <summary>
	/// Returns the Lys token types that a value of the Lys type <paramref name="lysType"/> may have.
	/// </summary>
	/// <remarks>
	/// A <see cref="DateTime"/> is written with or without zone depending on its kind, and a string
	/// as quoted or raw string, so both token types must be read.
	/// </remarks>
	private static string[] GetAcceptedTokenTypes(string lysType) => lysType switch
	{
		"DateTime" => ["DateTimeValue", "DateTimeOffsetValue"],
		"String" => ["StringValue", "RawStringValue"],
		_ => [lysType + "Value"]
	};

	private static string GetReadMethod(string type) => type switch
	{
		"sbyte" => "GetInt8",
		"byte" => "GetUInt8",
		"short" => "GetInt16",
		"ushort" => "GetUInt16",
		"int" => "GetInt32",
		"uint" => "GetUInt32",
		"long" => "GetInt64",
		"ulong" => "GetUInt64",
		"float" => "GetSingle",
		"double" => "GetDouble",
		"decimal" => "GetDecimal",
		"bool" => "GetBoolean",
		"string" => "GetString",
		"global::System.DateTimeOffset" => "GetDateTimeOffset",
		"global::System.DateTime" => "GetDateTime",
		"global::System.DateOnly" => "GetDate",
		"global::System.TimeOnly" => "GetTime",
		_ => "GetUnknown<" + type + ">"
	};

	private static string GetLysType(string type, bool isILysSerializableObject) => type switch
	{
		"byte" or "sbyte" or "short" or "ushort" or "int" or "uint" or "long" or "ulong" => "Number",
		"float" or "double" or "decimal" => "Number",
		"string" => "String",
		"bool" => "Boolean",
		"global::System.DateTimeOffset" => "DateTimeOffset",
		"global::System.DateTime" => "DateTime",
		"global::System.DateOnly" => "Date",
		"global::System.TimeOnly" => "Time",
		_ when isILysSerializableObject => "ILysSerializableObject",
		_ => "Object"
	};
}
