namespace Unclassified.ObjectData;

/// <summary>
/// Defines an object whose references to objects in other collections are read as keys and
/// resolved after the whole graph has been read.
/// </summary>
/// <remarks>
/// The generated serialization code implements this interface for a class with
/// <see cref="Attributes.SerializeIdAttribute"/> properties, and the read methods of
/// <see cref="ObjectGraph"/> call it.
/// </remarks>
public interface IResolvableObject
{
	/// <summary>
	/// Sets the reference properties to the objects in <paramref name="objectGraph"/> with the keys
	/// that were read.
	/// </summary>
	public void ResolveIds(ObjectGraph objectGraph);
}
