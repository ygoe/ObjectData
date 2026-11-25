using Unclassified.ObjectData.Lys;

namespace Unclassified.ObjectData;

public interface ILysSerializableObject
{
	void Serialize(Utf8LysWriter writer);

	void Deserialize(ref Utf8LysReader reader);
}
