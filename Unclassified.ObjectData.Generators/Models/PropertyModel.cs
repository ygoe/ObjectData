namespace Unclassified.ObjectData.Generators.Models;

/// <summary>
/// Describes a serialized property of a class.
/// </summary>
/// <remarks>
/// <see cref="IsNullable"/> applies to the serialized value: the item of a list or array, or the
/// return type of a custom serializer. <see cref="IsNullableProperty"/> applies to the declared
/// type of the property itself, which decides whether a null in the data can be assigned to it.
/// </remarks>
internal record PropertyModel(
	bool IsKey,
	bool SerializeId,
	string ForeignKey,
	string Name,
	string Type,
	string SerializeType,
	string RealType,
	bool IsEnum,
	bool IsEnumFlags,
	bool IsNullable,
	bool IsNullableProperty,
	bool IsCollection,
	bool IsArray,
	string Serializer);
