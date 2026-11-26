namespace Unclassified.ObjectData.Attributes;

/// <summary>
/// Generates the constructor of an <see cref="ObjectGraph"/> class that creates its collections.
/// </summary>
/// <remarks>
/// <para>
/// Apply it to a <c>partial</c> class that derives from <see cref="ObjectGraph"/>. Each public
/// get-only property of type <see cref="ObjectCollection{TObject, TKey}"/> becomes a collection,
/// named after the property in camelCase. The collection name is used in the serialized data and
/// in the file names, so renaming the property makes existing files unreadable.
/// </para>
/// <para>
/// The class must not declare a parameterless constructor, because it is generated. Put any setup
/// code, such as setting <see cref="ObjectCollection{TObject, TKey}.PartitionSelector"/>, into a
/// private parameterless method named <c>Initialize</c>, which the generated constructor calls
/// after it has created the collections.
/// </para>
/// </remarks>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class GenerateInitializationAttribute : Attribute
{
}
