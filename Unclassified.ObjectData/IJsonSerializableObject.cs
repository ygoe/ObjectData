using System.Text.Json;

namespace Unclassified.ObjectData;

public interface IJsonSerializableObject
{
	void Serialize(Utf8JsonWriter writer);

	void Deserialize(ref Utf8JsonReader reader);
}
