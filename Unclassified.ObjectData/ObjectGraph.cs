namespace Unclassified.ObjectData;

public abstract partial class ObjectGraph
{
	public const string TypeNameProperty = "type";

	private readonly Dictionary<Type, IObjectCollection> objectCollections = [];

	private string? readFileName;
	private string? readCollectionName;
	private string? readPartition;

	public IReadOnlyDictionary<Type, IObjectCollection> ObjectCollections => objectCollections;

	protected void AddCollection(IObjectCollection objectCollection)
	{
		objectCollections.Add(objectCollection.ObjectType, objectCollection);
	}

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
