namespace Unclassified.ObjectData.Attributes;

/// <summary>
/// Generates the implementation of <see cref="IJsonSerializableObject"/> for a class, so that it
/// can be read from and written to JSON data.
/// </summary>
/// <remarks>
/// <para>
/// Apply it to a <c>partial</c> class. All public instance properties with a getter and a setter
/// are serialized, including inherited ones, unless they are marked with
/// <see cref="SerializeIgnoreAttribute"/>. Property names are written in camelCase.
/// </para>
/// <para>
/// Derived classes need this attribute too, and a <see cref="SerializationTypeNameAttribute"/>.
/// A class that is the item type of an <see cref="ObjectCollection{TObject, TKey}"/> also needs a
/// property marked with <see cref="System.ComponentModel.DataAnnotations.KeyAttribute"/>.
/// </para>
/// </remarks>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class GenerateJsonSerializationAttribute : Attribute
{
}
