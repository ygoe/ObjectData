namespace Unclassified.ObjectData.Generators.Models;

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
	bool IsCollection,
	bool IsArray,
	string Serializer);
