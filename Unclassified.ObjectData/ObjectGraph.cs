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
}
