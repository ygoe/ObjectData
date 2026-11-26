namespace Unclassified.ObjectData.Attributes;

/// <summary>
/// Serializes the value of a property with the custom converter
/// <typeparamref name="T"/>.
/// </summary>
/// <remarks>
/// <para>
/// <typeparamref name="T"/> has the same static <c>Serialize</c> and <c>Deserialize</c> methods
/// as a class marked with <see cref="SerializerForAttribute{T}"/>, and overrides such a class for
/// this property. For a list or array property, the methods convert a single item.
/// </para>
/// <para>
/// The attribute only applies to a property type that is not serialized otherwise, i.e. not a
/// number, string, boolean, date or time, enum, or class with generated serialization.
/// </para>
/// </remarks>
/// <typeparam name="T">The class that has the <c>Serialize</c> and <c>Deserialize</c> methods.</typeparam>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
public class SerializeWithAttribute<T> : Attribute
{
}
