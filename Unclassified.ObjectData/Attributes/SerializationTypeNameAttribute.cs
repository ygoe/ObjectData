using System.Diagnostics.CodeAnalysis;

namespace Unclassified.ObjectData.Attributes;

[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
[ExcludeFromCodeCoverage(Justification = "Trivial code")]
public sealed class SerializationTypeNameAttribute : Attribute
{
	public SerializationTypeNameAttribute(string typeName)
	{
		TypeName = typeName;
	}

	public string TypeName { get; }
}
