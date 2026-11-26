namespace Unclassified.ObjectData.Attributes;

/// <summary>
/// Excludes a property from serialization.
/// </summary>
/// <remarks>
/// The property is neither written nor read. When an object is read, it keeps the value that the
/// constructor or its initializer sets.
/// </remarks>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
public sealed class SerializeIgnoreAttribute : Attribute
{
}
