using System.Collections;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Unclassified.ObjectData.Lys;

namespace Unclassified.ObjectData;

public interface IObjectCollection : IEnumerable
{
	public Type ObjectType { get; }

	public string Name { get; }

	public bool HasPartitioning { get; }

	public IList<string> Partitions { get; }

	public bool IsModified { get; set; }

	public HashSet<string> ModifiedPartitions { get; }

	public object? Find(object id);

	public void ReadObject(ref Utf8LysReader reader, string? partition);

	public void WriteObjects(Utf8LysWriter writer, string? partition);

	public void ReadObject(ref Utf8JsonReader reader, string? partition);

	public void WriteObjects(Utf8JsonWriter writer, string? partition);
}

// Restrict TKey to numbers or strings: https://stackoverflow.com/a/30660880
public class ObjectCollection<TObject, TKey> : IObjectCollection, IDictionary<TKey, TObject>, ICollection<TObject>
	where TObject : class
	where TKey : notnull, IComparable, IConvertible, IEquatable<TKey>
{
	// TODO: Add synchronisation/locking for access to this dictionary
	private readonly Dictionary<TKey, TObject> objects = [];

	public event EventHandler<ObjectCollectionChangeEventArgs<TObject>>? CollectionChanged;

	public Type ObjectType => typeof(TObject);

	/// <summary>
	/// Gets the serialization collection name for this collection.
	/// This property will be set by generated code.
	/// </summary>
	public string Name { get; init; } = typeof(TObject).Name;

	/// <summary>
	/// Gets a value indicating whether there are derived classes for this collection object type.
	/// This property will be set by generated code.
	/// </summary>
	public bool HasDerivedTypes { get; init; }

	/// <summary>
	/// Gets a function that creates a new instance of an object in the collection,
	/// depending on the type discriminator value if there are derived classes.
	/// This property will be set by generated code.
	/// </summary>
	public required Func<string?, TObject> CreateInstance { get; init; }

	/// <summary>
	/// Gets a function that returns the Id value from an object in the collection.
	/// This property will be set by generated code.
	/// </summary>
	public required Func<TObject, TKey> KeySelector { get; init; }

	/// <summary>
	/// Gets the name of the key property in the serialized objects, which locates a duplicate key
	/// in read data. This property will be set by generated code.
	/// </summary>
	public string? KeyField { get; init; }

	public bool HasPartitioning => PartitionSelector != null;

	public IList<string> Partitions =>
		PartitionSelector != null ?
			Values
				.GroupBy(u => PartitionSelector(u))
				.Select(g => g.Key)
				.ToList() :
			[];

	bool IObjectCollection.IsModified { get; set; }

	HashSet<string> IObjectCollection.ModifiedPartitions { get; } = [];

	public Func<TObject, string>? PartitionSelector { get; set; }

	/// <summary>
	/// Returns a key that no item in the collection uses yet.
	/// </summary>
	/// <remarks>
	/// A numeric key is the highest key plus 1. If the highest key is the maximum of the key type,
	/// it is the lowest unused key from 1 instead. A string key is a new GUID.
	/// </remarks>
	/// <exception cref="InvalidOperationException">
	///   All positive values of the key type are used.
	/// </exception>
	public TKey GetUniqueKey()
	{
		TypeCode typeCode = Type.GetTypeCode(typeof(TKey));
		switch (typeCode)
		{
			case TypeCode.SByte:
			case TypeCode.Byte:
			case TypeCode.Int16:
			case TypeCode.UInt16:
			case TypeCode.Int32:
			case TypeCode.UInt32:
			case TypeCode.Int64:
				long key = GetUniqueInt64Key(GetMaxValue(typeCode));
				return (TKey)Convert.ChangeType(key, typeof(TKey));
			case TypeCode.UInt64:
				return (TKey)Convert.ChangeType(GetUniqueUInt64Key(), typeof(TKey));
			case TypeCode.String:
				return (TKey)(object)Guid.NewGuid().ToString();
			default:
				throw new NotSupportedException($"Key type {typeof(TKey).Name} not supported.");
		}
	}

	public bool TryAddWithUniqueKey(TObject item)
	{
		if (!((IDictionary<TKey, TObject>)this).ContainsKey(KeySelector(item)))
		{
			Add(item);
			return true;
		}
		return false;
	}

	public void AddRange(IEnumerable<TObject> items)
	{
		foreach (var item in items)
		{
			Add(item);
		}
	}

	public object? Find(object id) => Find((TKey)id);

	public TObject? Find(TKey id)
	{
		if (objects.TryGetValue(id, out var item))
		{
			return item;
		}
		return default;
	}

	/// <summary>
	/// Sets the entire collection as modified. Already set partition-modified states are cleared
	/// and all files of the collection will be written again.
	/// </summary>
	public void SetModified()
	{
		((IObjectCollection)this).IsModified = true;
		((IObjectCollection)this).ModifiedPartitions.Clear();
	}

	/// <summary>
	/// Sets the collection partition as modified.
	/// </summary>
	/// <param name="item">The modified item. The partition is determined from the item.</param>
	/// <remarks>
	/// When the partition value has changed, this method must be called twice: before and after
	/// changing the new partition value. This ensures that the item will be removed from the old
	/// and written to the new partition file.
	/// </remarks>
	public void SetModified(TObject item)
	{
		if (PartitionSelector != null)
		{
			// Only add to the collection if the entire collection hasn't been marked as modified yet.
			if (!((IObjectCollection)this).IsModified)
			{
				((IObjectCollection)this).ModifiedPartitions.Add(PartitionSelector(item));
			}
		}
		else
		{
			// Without partitioning, only mark the entire collection as modified
			((IObjectCollection)this).IsModified = true;
		}
	}

	void IObjectCollection.ReadObject(ref Utf8LysReader reader, string? readPartition)
	{
		// Copies of the reader at the start of the object, to locate the type name and the key
		var typeNameReader = reader;
		var keyReader = reader;
		string? typeName = HasDerivedTypes ? ObjectGraph.ReadTypeName(ref typeNameReader) : null;
		TObject item;
		try
		{
			item = CreateInstance(typeName);
		}
		catch (ArgumentException ex)
		{
			var errorReader = typeName != null ? typeNameReader : reader;
			throw new LysException(
				ex.Message,
				errorReader.TokenLineNumber,
				errorReader.TokenBytePositionInLine,
				ex);
		}
		if (item is not ILysSerializableObject serializableObject)
			throw new InvalidOperationException("The object type does not implement ILysSerializableObject.");
		serializableObject.Deserialize(ref reader);
		if (objects.ContainsKey(KeySelector(item)))
		{
			// At the start of the object if the key property cannot be found
			var errorReader = keyReader;
			if (KeyField != null && ObjectGraph.TryReadPropertyValue(ref keyReader, KeyField))
				errorReader = keyReader;
			throw new LysException(
				GetDuplicateKeyMessage(item),
				errorReader.TokenLineNumber,
				errorReader.TokenBytePositionInLine);
		}
		AddInternal(item);

		if (PartitionSelector != null &&
			(readPartition != null && PartitionSelector(item) != readPartition ||
			readPartition == null))
		{
			// We found an object in a file where it doesn't belong. Next time writing the files,
			// recreate all files to clean that up.
			SetModified();
		}
	}

	void IObjectCollection.WriteObjects(Utf8LysWriter writer, string? partition)
	{
		writer.StartList();
		foreach (TObject item in (IObjectCollection)this)
		{
			if (partition == null ||
				PartitionSelector == null ||
				PartitionSelector(item) == partition)
			{
				writer.StartObject();
				if (item is not ILysSerializableObject serializableObject)
					throw new InvalidOperationException("The object type does not implement ILysSerializableObject.");
				serializableObject.Serialize(writer);
				writer.EndObjectOrList();
			}
		}
		writer.EndObjectOrList();

		if (partition != null)
		{
			((IObjectCollection)this).ModifiedPartitions.Remove(partition);
		}
	}

	void IObjectCollection.ReadObject(ref Utf8JsonReader reader, string? readPartition)
	{
		// Copies of the reader at the start of the object, to locate the type name and the key
		var typeNameReader = reader;
		var keyReader = reader;
		string? typeName = HasDerivedTypes ? ObjectGraph.ReadTypeName(ref typeNameReader) : null;
		TObject item;
		try
		{
			item = CreateInstance(typeName);
		}
		catch (ArgumentException ex)
		{
			long errorIndex = typeName != null ?
				typeNameReader.TokenStartIndex :
				reader.TokenStartIndex;
			throw new JsonSerializationException(ex.Message, errorIndex, ex);
		}
		if (item is not IJsonSerializableObject serializableObject)
			throw new InvalidOperationException("The object type does not implement IJsonSerializableObject.");
		serializableObject.Deserialize(ref reader);
		if (objects.ContainsKey(KeySelector(item)))
		{
			// At the start of the object if the key property cannot be found
			long errorIndex = keyReader.TokenStartIndex;
			if (KeyField != null && ObjectGraph.TryReadPropertyValue(ref keyReader, KeyField))
				errorIndex = keyReader.TokenStartIndex;
			throw new JsonSerializationException(GetDuplicateKeyMessage(item), errorIndex);
		}
		AddInternal(item);

		if (PartitionSelector != null &&
			(readPartition != null && PartitionSelector(item) != readPartition ||
			readPartition == null))
		{
			// We found an object in a file where it doesn't belong. Next time writing the files,
			// recreate all files to clean that up.
			SetModified();
		}
	}

	void IObjectCollection.WriteObjects(Utf8JsonWriter writer, string? partition)
	{
		writer.WriteStartArray();
		foreach (TObject item in (IObjectCollection)this)
		{
			if (partition == null ||
				PartitionSelector == null ||
				PartitionSelector(item) == partition)
			{
				writer.WriteStartObject();
				if (item is not IJsonSerializableObject serializableObject)
					throw new InvalidOperationException("The object type does not implement IJsonSerializableObject.");
				serializableObject.Serialize(writer);
				writer.WriteEndObject();
			}
		}
		writer.WriteEndArray();

		if (partition != null)
		{
			((IObjectCollection)this).ModifiedPartitions.Remove(partition);
		}
	}

	/// <summary>
	/// Throws if <paramref name="key"/> differs from the key of <paramref name="item"/>.
	/// </summary>
	/// <remarks>
	/// Items are written with the key from <see cref="KeySelector"/> and read back by it, so a
	/// different dictionary key would produce duplicate or mismatched keys in the files.
	/// </remarks>
	private void CheckKey(TKey key, TObject item)
	{
		if (!key.Equals(KeySelector(item)))
			throw new ArgumentException("The key does not match the key of the item.", nameof(key));
	}

	private static long GetMaxValue(TypeCode typeCode) =>
		typeCode switch
		{
			TypeCode.SByte => sbyte.MaxValue,
			TypeCode.Byte => byte.MaxValue,
			TypeCode.Int16 => short.MaxValue,
			TypeCode.UInt16 => ushort.MaxValue,
			TypeCode.Int32 => int.MaxValue,
			TypeCode.UInt32 => uint.MaxValue,
			TypeCode.Int64 => long.MaxValue,
			_ => throw new UnreachableException()
		};

	private long GetUniqueInt64Key(long maxValue)
	{
		if (Count == 0)
			return 1;
		long highestKey = Convert.ToInt64(Keys.Max());
		if (highestKey < maxValue)
			return highestKey + 1;

		// Among the values 1 to Count + 1, at least one is unused
		var usedKeys = Keys.Select(k => Convert.ToInt64(k)).ToHashSet();
		for (long key = 1; key <= Math.Min(maxValue, Count + 1L); key++)
		{
			if (!usedKeys.Contains(key))
				return key;
		}
		throw new InvalidOperationException("No unique key available.");
	}

	private ulong GetUniqueUInt64Key()
	{
		if (Count == 0)
			return 1;
		ulong highestKey = Convert.ToUInt64(Keys.Max());
		if (highestKey < ulong.MaxValue)
			return highestKey + 1;

		// Among the values 1 to Count + 1, at least one is unused
		var usedKeys = Keys.Select(k => Convert.ToUInt64(k)).ToHashSet();
		for (ulong key = 1; key <= (ulong)Count + 1; key++)
		{
			if (!usedKeys.Contains(key))
				return key;
		}
		throw new UnreachableException();
	}

	private string GetDuplicateKeyMessage(TObject item) =>
		$"Duplicate key {KeySelector(item)} in collection \"{Name}\".";

	private void RaiseCollectionChanged(ObjectCollectionChangeType changeType, TObject? item = null)
	{
		CollectionChanged?.Invoke(this, new() { ChangeType = changeType, Item = item });
	}

	#region IDictionary and ICollection members

	[ExcludeFromCodeCoverage]
	public bool IsReadOnly => false;

	public int Count => objects.Count;

	public void Clear()
	{
		objects.Clear();
		SetModified();
		RaiseCollectionChanged(ObjectCollectionChangeType.Reset);
	}

	IEnumerator IEnumerable.GetEnumerator()
	{
		return objects.Values.GetEnumerator();
	}

	#endregion IDictionary and ICollection members

	#region IDictionary members

	public TObject this[TKey key]
	{
		get => objects[key];
	}

	TObject IDictionary<TKey, TObject>.this[TKey key]
	{
		[ExcludeFromCodeCoverage]
		get => objects[key];
		set
		{
			CheckKey(key, value);
			if (objects.TryGetValue(key, out var oldItem))
			{
				// The replaced item may be in a different partition than the new one
				SetModified(oldItem);
				RaiseCollectionChanged(ObjectCollectionChangeType.Removed, oldItem);
			}
			objects[key] = value;
			SetModified(value);
			RaiseCollectionChanged(ObjectCollectionChangeType.Added, value);
		}
	}

	[ExcludeFromCodeCoverage]
	public ICollection<TKey> Keys => objects.Keys;

	[ExcludeFromCodeCoverage]
	public ICollection<TObject> Values => objects.Values;

	public bool Remove(TKey key)
	{
		if (objects.TryGetValue(key, out var item))
		{
			objects.Remove(key);
			SetModified(item);
			RaiseCollectionChanged(ObjectCollectionChangeType.Removed, item);
			return true;
		}
		return false;
	}

	void IDictionary<TKey, TObject>.Add(TKey key, TObject value)
	{
		CheckKey(key, value);
		objects.Add(key, value);
		SetModified(value);
		RaiseCollectionChanged(ObjectCollectionChangeType.Added, value);
	}

	[ExcludeFromCodeCoverage]
	bool IDictionary<TKey, TObject>.ContainsKey(TKey key)
	{
		return objects.ContainsKey(key);
	}

	[ExcludeFromCodeCoverage]
	bool IDictionary<TKey, TObject>.TryGetValue(TKey key, [MaybeNullWhen(false)] out TObject value)
	{
		return objects.TryGetValue(key, out value);
	}

	void ICollection<KeyValuePair<TKey, TObject>>.Add(KeyValuePair<TKey, TObject> item)
	{
		CheckKey(item.Key, item.Value);
		((ICollection<KeyValuePair<TKey, TObject>>)objects).Add(item);
		SetModified(item.Value);
		RaiseCollectionChanged(ObjectCollectionChangeType.Added, item.Value);
	}

	[ExcludeFromCodeCoverage]
	bool ICollection<KeyValuePair<TKey, TObject>>.Contains(KeyValuePair<TKey, TObject> item)
	{
		return ((ICollection<KeyValuePair<TKey, TObject>>)objects).Contains(item);
	}

	[ExcludeFromCodeCoverage]
	void ICollection<KeyValuePair<TKey, TObject>>.CopyTo(KeyValuePair<TKey, TObject>[] array, int arrayIndex)
	{
		((ICollection<KeyValuePair<TKey, TObject>>)objects).CopyTo(array, arrayIndex);
	}

	[ExcludeFromCodeCoverage]
	bool ICollection<KeyValuePair<TKey, TObject>>.Remove(KeyValuePair<TKey, TObject> item)
	{
		if (((ICollection<KeyValuePair<TKey, TObject>>)objects).Remove(item))
		{
			SetModified(item.Value);
			RaiseCollectionChanged(ObjectCollectionChangeType.Removed, item.Value);
			return true;
		}
		return false;
	}

	[ExcludeFromCodeCoverage]
	IEnumerator<KeyValuePair<TKey, TObject>> IEnumerable<KeyValuePair<TKey, TObject>>.GetEnumerator()
	{
		return ((IEnumerable<KeyValuePair<TKey, TObject>>)objects).GetEnumerator();
	}

	#endregion IDictionary members

	#region ICollection members

	public void Add(TObject item)
	{
		AddInternal(item);
		SetModified(item);
		RaiseCollectionChanged(ObjectCollectionChangeType.Added, item);
	}

	// Called during initial read
	private void AddInternal(TObject item)
	{
		TKey key = KeySelector(item);
		objects.Add(key, item);
	}

	public bool Contains(TObject item)
	{
		return objects.ContainsValue(item);
	}

	[ExcludeFromCodeCoverage]
	public void CopyTo(TObject[] array, int arrayIndex)
	{
		objects.Values.CopyTo(array, arrayIndex);
	}

	/// <summary>
	/// Removes the item from the collection.
	/// </summary>
	/// <remarks>
	/// Like <see cref="Contains(TObject)"/>, this compares the items, not only their keys, so
	/// another instance with the same key is not removed.
	/// </remarks>
	/// <returns>true if the item was removed; false if it was not in the collection.</returns>
	public bool Remove(TObject item)
	{
		TKey key = KeySelector(item);
		if (!objects.TryGetValue(key, out var storedItem) ||
			!EqualityComparer<TObject>.Default.Equals(storedItem, item))
		{
			return false;
		}
		objects.Remove(key);
		SetModified(storedItem);
		RaiseCollectionChanged(ObjectCollectionChangeType.Removed, storedItem);
		return true;
	}

	[ExcludeFromCodeCoverage]
	IEnumerator<TObject> IEnumerable<TObject>.GetEnumerator()
	{
		return ((IEnumerable<TObject>)objects.Values).GetEnumerator();
	}

	#endregion ICollection members
}

public class ObjectCollectionChangeEventArgs<TObject> : EventArgs
{
	public TObject? Item { get; init; }

	public ObjectCollectionChangeType ChangeType { get; init; }
}

public enum ObjectCollectionChangeType
{
	None,
	Added,
	Removed,
	Reset
}
