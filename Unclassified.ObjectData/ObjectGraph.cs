namespace Unclassified.ObjectData;

/// <summary>
/// The base class of an in-memory graph of keyed object collections that can be read from and
/// written to Lys or JSON data.
/// </summary>
/// <remarks>
/// <para>
/// Derive a <c>partial</c> class from it with <see cref="Attributes.GenerateInitializationAttribute"/>
/// and declare each collection as a public get-only property of type
/// <see cref="ObjectCollection{TObject, TKey}"/>. The generated constructor creates the
/// collections.
/// </para>
/// <para>
/// Each format has a pair of methods for a single document (<see cref="ReadLys"/> and
/// <see cref="WriteLys"/>) and a pair for a directory with one file per collection or partition
/// (<see cref="ReadFromLysFiles"/> and <see cref="WriteToLysFiles"/>), and the same for JSON. The
/// read methods require an empty graph. Writing to a directory only rewrites the files of
/// collections that have changed, so changes to the properties of an item in a collection must be
/// reported with <see cref="ObjectCollection{TObject, TKey}.SetModified(TObject)"/>.
/// </para>
/// <para>
/// The class is not thread-safe.
/// </para>
/// </remarks>
public abstract partial class ObjectGraph
{
	/// <summary>
	/// The name of the property that holds the type discriminator of a derived class in serialized
	/// data.
	/// </summary>
	/// <seealso cref="Attributes.SerializationTypeNameAttribute"/>
	public const string TypeNameProperty = "type";

	private readonly Dictionary<Type, IObjectCollection> objectCollections = [];

	private string? readFileName;
	private string? readCollectionName;
	private string? readPartition;

	/// <summary>
	/// The collections of the graph, by their item type.
	/// </summary>
	public IReadOnlyDictionary<Type, IObjectCollection> ObjectCollections => objectCollections;

	/// <summary>
	/// Adds a collection to the graph.
	/// </summary>
	/// <remarks>
	/// The generated constructor calls this for each collection property. Each item type can only
	/// have one collection in a graph.
	/// </remarks>
	/// <exception cref="ArgumentException">
	///   The graph already has a collection for the item type.
	/// </exception>
	protected void AddCollection(IObjectCollection objectCollection)
	{
		objectCollections.Add(objectCollection.ObjectType, objectCollection);
	}

	/// <summary>
	/// Returns the item with the key <paramref name="id"/> from the collection of item type
	/// <typeparamref name="T"/>.
	/// </summary>
	/// <remarks>
	/// <typeparamref name="T"/> must be the item type of the collection exactly, not a base or
	/// derived class of it, and <paramref name="id"/> must be of the key type exactly; e.g. a
	/// <see cref="long"/> for an <see cref="int"/> key throws an
	/// <see cref="InvalidCastException"/>.
	/// </remarks>
	/// <returns>
	/// The item; or the default value if the graph has no collection of <typeparamref name="T"/>
	/// or the collection has no item with the key.
	/// </returns>
	public T? Find<T>(object id)
	{
		if (objectCollections.TryGetValue(typeof(T), out var collection))
			return (T?)collection.Find(id);
		return default;
	}

	/// <summary>
	/// Throws if any collection already holds an item, before reading data into the graph.
	/// </summary>
	/// <remarks>
	/// A failed read leaves the items read so far in the collections.
	/// </remarks>
	private void ThrowIfNotEmpty()
	{
		if (objectCollections.Values.Any(c => c.Cast<object>().Any()))
			throw new InvalidOperationException("The object graph already contains items.");
	}

	private void ResolveReferences()
	{
		foreach (var collection in objectCollections.Values)
		{
			foreach (var item in collection.OfType<IResolvableObject>())
			{
				item.ResolveIds(this);
			}
		}
	}

	private static void DeleteFilesForEmptyPartitions(string directoryPath, string fileExtension, IObjectCollection collection, IList<string> partitions)
	{
		foreach (string fileName in Directory.GetFiles(directoryPath, $"{collection.Name}.*.{fileExtension}"))
		{
			if (!partitions.Any(p => $"{collection.Name}.{p}.{fileExtension}" == Path.GetFileName(fileName)))
			{
				File.Delete(fileName);
			}
		}
	}

	/// <summary>
	/// Writes a file through a temporary file that replaces it only after
	/// <paramref name="write"/> has completed.
	/// </summary>
	/// <remarks>
	/// If <paramref name="write"/> throws, the existing file stays unchanged. The temporary file is
	/// in the same directory so that the move doesn't copy across volumes. Its extension
	/// <c>.tmp</c> keeps it out of the file patterns that read and delete collection files.
	/// </remarks>
	private static void WriteFileAtomically(string fileName, Action<Stream> write)
	{
		string tempFileName = fileName + ".tmp";
		try
		{
			using (var fileStream = File.Create(tempFileName))
			{
				write(fileStream);
			}
			File.Move(tempFileName, fileName, overwrite: true);
		}
		catch
		{
			File.Delete(tempFileName);
			throw;
		}
	}
}
