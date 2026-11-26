namespace Unclassified.ObjectData.Attributes;

/// <summary>
/// Serializes a reference to an object in another collection as the key of that object.
/// </summary>
/// <remarks>
/// <para>
/// The property type must have a property marked with
/// <see cref="System.ComponentModel.DataAnnotations.KeyAttribute"/>, and it must be the item type
/// of a collection in the same <see cref="ObjectGraph"/>. The value is written as the property
/// <c>&lt;name&gt;Id</c> in camelCase, e.g. <c>universityId</c> for a property
/// <c>University</c>, and holds the key of the referenced object, or null.
/// </para>
/// <para>
/// The references are resolved after all collections of the graph have been read. A key without
/// an object in the collection leaves the property null, but the key is kept and written again as
/// long as the property stays null, so a reference into data that is missing at the moment is not
/// lost. Lists of references are not supported.
/// </para>
/// <para>
/// The key is taken from the referenced object when the property is written. If the key of the
/// referenced object changes, the item with this property must be marked as modified with
/// <see cref="ObjectCollection{TObject, TKey}.SetModified(TObject)"/>, or
/// <see cref="ObjectGraph.WriteToLysFiles"/> and <see cref="ObjectGraph.WriteToJsonFiles"/> don't
/// write it again, and its file keeps the old key. After the next read, the property is then null
/// or refers to another object that has the old key by then.
/// </para>
/// </remarks>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
public sealed class SerializeIdAttribute : Attribute
{
}
