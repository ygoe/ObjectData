namespace Unclassified.ObjectData;

/// <summary>
/// Describes how instances of a serializable class are created and what its serialized data
/// contains.
/// </summary>
/// <remarks>
/// The generated serialization code provides an instance as the static property
/// <c>SerializationInfo</c> of each class with
/// <see cref="Attributes.GenerateLysSerializationAttribute"/> or
/// <see cref="Attributes.GenerateJsonSerializationAttribute"/>. The generated code of other
/// classes and of the <see cref="ObjectGraph"/> constructor reads it.
/// </remarks>
/// <typeparam name="T">The serializable class.</typeparam>
public class SerializationInfo<T>
{
	/// <summary>
	/// Indicates whether the class has derived classes with a
	/// <see cref="Attributes.SerializationTypeNameAttribute"/>, so that a type discriminator must
	/// be read before an instance can be created.
	/// </summary>
	public bool HasDerivedTypes { get; init; }

	/// <summary>
	/// Gets a function that creates an instance of the class, or of the derived class with the type
	/// discriminator that is passed to it.
	/// </summary>
	/// <remarks>
	/// The function throws an <see cref="ArgumentException"/> for an unknown type discriminator,
	/// or for a missing one if the class is abstract.
	/// </remarks>
	public required Func<string?, T> CreateInstance { get; init; }

	/// <summary>
	/// Gets the camelCase name of the key property in the serialized objects, or null if the class
	/// has none.
	/// </summary>
	public string? KeyField { get; init; }

	/// <summary>
	/// Gets the <see cref="Attributes.SerializeIdAttribute"/> properties of the class and its
	/// derived classes, by their camelCase property name without the <c>Id</c> suffix, with the
	/// class that they refer to.
	/// </summary>
	public Dictionary<string, Type> ReferenceFields { get; } = [];
}
