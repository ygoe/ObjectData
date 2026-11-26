using Unclassified.ObjectData.Lys;

namespace Unclassified.ObjectData;

/// <summary>
/// Defines how an object is written to and read from Lys data.
/// </summary>
/// <remarks>
/// <see cref="Attributes.GenerateLysSerializationAttribute"/> implements this interface. A
/// hand-written implementation for the type of a property must also provide the static
/// <c>SerializationInfo</c> property that the generated code reads from the property type, see
/// <see cref="SerializationInfo{T}"/>.
/// </remarks>
public interface ILysSerializableObject
{
	/// <summary>
	/// Writes the properties of the object.
	/// </summary>
	/// <remarks>
	/// The caller has already started the object with <see cref="Utf8LysWriter.StartObject"/> and
	/// ends it afterwards, so this method only writes property names and values.
	/// </remarks>
	public void Serialize(Utf8LysWriter writer);

	/// <summary>
	/// Reads the properties of the object.
	/// </summary>
	/// <remarks>
	/// <paramref name="reader"/> is at the <see cref="LysTokenType.StartObject"/> token of the
	/// object, and the method reads up to and including its
	/// <see cref="LysTokenType.EndObjectOrList"/> token.
	/// </remarks>
	public void Deserialize(ref Utf8LysReader reader);
}
