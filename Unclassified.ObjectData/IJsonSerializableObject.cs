using System.Text.Json;

namespace Unclassified.ObjectData;

/// <summary>
/// Defines how an object is written to and read from JSON data.
/// </summary>
/// <remarks>
/// <see cref="Attributes.GenerateJsonSerializationAttribute"/> implements this interface. A
/// hand-written implementation for the type of a property must also provide the static
/// <c>SerializationInfo</c> property that the generated code reads from the property type, see
/// <see cref="SerializationInfo{T}"/>.
/// </remarks>
public interface IJsonSerializableObject
{
	/// <summary>
	/// Writes the properties of the object.
	/// </summary>
	/// <remarks>
	/// The caller has already started the object with
	/// <see cref="Utf8JsonWriter.WriteStartObject()"/> and ends it afterwards, so this method only
	/// writes property names and values.
	/// </remarks>
	public void Serialize(Utf8JsonWriter writer);

	/// <summary>
	/// Reads the properties of the object.
	/// </summary>
	/// <remarks>
	/// <paramref name="reader"/> is at the <see cref="JsonTokenType.StartObject"/> token of the
	/// object, and the method reads up to and including its <see cref="JsonTokenType.EndObject"/>
	/// token.
	/// </remarks>
	public void Deserialize(ref Utf8JsonReader reader);
}
