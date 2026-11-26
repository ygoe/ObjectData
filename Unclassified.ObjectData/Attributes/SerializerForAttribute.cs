namespace Unclassified.ObjectData.Attributes;

/// <summary>
/// Marks a class as the custom converter for all properties of type <typeparamref name="T"/>.
/// </summary>
/// <remarks>
/// <para>
/// The class has two static methods: <c>Serialize(T value)</c> returns the value to write, and
/// <c>Deserialize(X value)</c> converts it back, where <c>X</c> is a type that the format
/// supports directly: a number type, <see cref="string"/>, <see cref="bool"/>,
/// <see cref="DateTime"/>, <see cref="DateTimeOffset"/>, <see cref="DateOnly"/> or
/// <see cref="TimeOnly"/>. If <c>X</c> is nullable, null values in a list are passed to
/// <c>Deserialize</c>; a null property value is not, and sets a nullable property to null.
/// </para>
/// <para>
/// The class must be in the same assembly as the classes that use it. It only applies to a type
/// that is not serialized otherwise, i.e. not a number, string, boolean, date or time, enum, or
/// class with generated serialization. <see cref="SerializeWithAttribute{T}"/> overrides it for a
/// single property.
/// </para>
/// </remarks>
/// <typeparam name="T">The type of the values that the class converts.</typeparam>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public class SerializerForAttribute<T> : Attribute
{
}
