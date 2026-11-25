using System.Collections.Generic;
using Unclassified.ObjectData.Generators.Util;

namespace Unclassified.ObjectData.Generators.Models;

internal record ClassModel(
	string Namespace,
	string Name,
	bool IsAbstract,
	bool BaseTypeIsGenerated,
	EquatableList<(string ClassName, string TypeName)> DerivedClasses,
	EquatableList<PropertyModel> Properties,
	EquatableList<string> SerializationFormats,
	Dictionary<string, string> ReferenceFields,
	EquatableList<string> Errors);
