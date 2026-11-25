namespace Unclassified.ObjectData;

public class SerializationInfo<T>
{
	public bool HasDerivedTypes { get; init; }

	public required Func<string?, T> CreateInstance { get; init; }

	public string? KeyField { get; init; }

	public Dictionary<string, Type> ReferenceFields { get; } = [];
}
