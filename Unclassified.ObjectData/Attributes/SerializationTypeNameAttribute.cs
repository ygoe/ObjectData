using System.Diagnostics.CodeAnalysis;

namespace Unclassified.ObjectData.Attributes;

/// <summary>
/// Defines the type discriminator that identifies a derived class in serialized data.
/// </summary>
/// <remarks>
/// <para>
/// Wherever the base class is expected, an instance of the derived class is written with the
/// additional property <c>type</c> (<see cref="ObjectGraph.TypeNameProperty"/>) that holds this
/// name, and the reader creates the derived class from it. An object without that property, or
/// with an empty or null value, is read as the base class, which then must not be abstract.
/// </para>
/// <para>
/// Only derived classes with this attribute in the same assembly as the base class are recognised,
/// so a derived class without it is read back as the base class. Since the property name
/// <c>type</c> is reserved, a class with derived classes cannot have a property named
/// <c>Type</c>. The name must be unique among the classes derived from the same base class and
/// must not change after data has been written.
/// </para>
/// </remarks>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
[ExcludeFromCodeCoverage(Justification = "Trivial code")]
public sealed class SerializationTypeNameAttribute : Attribute
{
	/// <summary>
	/// Initializes the attribute with the type discriminator of the class.
	/// </summary>
	public SerializationTypeNameAttribute(string typeName)
	{
		TypeName = typeName;
	}

	/// <summary>
	/// The type discriminator that is written for the class.
	/// </summary>
	public string TypeName { get; }
}
