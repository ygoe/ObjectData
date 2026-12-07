using System.Collections;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Unclassified.ObjectData.Lys;

namespace Unclassified.ObjectData;

/// <summary>
/// The non-generic view of an <see cref="ObjectCollection{TObject, TKey}"/>, through which
/// <see cref="ObjectGraph"/> reads and writes its collections.
/// </summary>
/// <remarks>
/// Enumerating it returns the items of the collection.
/// </remarks>
public interface IObjectCollection : IEnumerable
{
	/// <summary>
	/// The item type of the collection.
	/// </summary>
	public Type ObjectType { get; }

	/// <summary>
	/// The name of the collection in serialized data and file names.
	/// </summary>
	public string Name { get; }

	/// <summary>
	/// Indicates whether the collection is split into partitions, which are written to separate
	/// files.
	/// </summary>
	public bool HasPartitioning { get; }

	/// <summary>
	/// The partitions that the current items are in, or an empty list without partitioning.
	/// </summary>
	public IList<string> Partitions { get; }

	/// <summary>
	/// Indicates whether the whole collection has changed since it was last written, so that all
	/// its files are written again.
	/// </summary>
	/// <remarks>
	/// The collection sets it when items are added or removed, and the write methods of
	/// <see cref="ObjectGraph"/> reset it. A partitioned collection tracks changes in
	/// <see cref="ModifiedPartitions"/> instead and only sets it for changes that affect all
	/// partitions.
	/// </remarks>
	public bool IsModified { get; set; }

	/// <summary>
	/// The partitions that have changed since the collection was last written.
	/// </summary>
	public HashSet<string> ModifiedPartitions { get; }

	/// <summary>
	/// Returns the item with the key <paramref name="id"/>, or null if there is none.
	/// </summary>
	/// <exception cref="InvalidCastException"><paramref name="id"/> is not of the key type.</exception>
	public object? Find(object id);

	/// <summary>
	/// Reads an item from Lys data and adds it to the collection.
	/// </summary>
	/// <param name="reader">The reader, at the <see cref="LysTokenType.StartObject"/> token of the item.</param>
	/// <param name="partition">The partition of the file that is read, or null for the unpartitioned file.</param>
	/// <exception cref="LysException">The data is invalid, or the key is already in the collection.</exception>
	public void ReadObject(ref Utf8LysReader reader, string? partition);

	/// <summary>
	/// Writes the items of the collection, or of one partition, as a Lys list.
	/// </summary>
	/// <param name="writer">The writer, after the property name of the collection.</param>
	/// <param name="partition">The partition to write, or null for all items.</param>
	public void WriteObjects(Utf8LysWriter writer, string? partition);

	/// <summary>
	/// Reads an item from JSON data and adds it to the collection.
	/// </summary>
	/// <param name="reader">The reader, at the <see cref="JsonTokenType.StartObject"/> token of the item.</param>
	/// <param name="partition">The partition of the file that is read, or null for the unpartitioned file.</param>
	/// <exception cref="JsonException">The data is invalid, or the key is already in the collection.</exception>
	public void ReadObject(ref Utf8JsonReader reader, string? partition);

	/// <summary>
	/// Writes the items of the collection, or of one partition, as a JSON array.
	/// </summary>
	/// <param name="writer">The writer, after the property name of the collection.</param>
	/// <param name="partition">The partition to write, or null for all items.</param>
	public void WriteObjects(Utf8JsonWriter writer, string? partition);
}

/// <summary>
/// A collection of objects of one type in an <see cref="ObjectGraph"/>, accessible by their key.
/// </summary>
/// <remarks>
/// <para>
/// Declare it as a get-only property of the object graph; the generated constructor creates it.
/// The key of each item is the value of its property with
/// <see cref="System.ComponentModel.DataAnnotations.KeyAttribute"/>. It must be unique in the
/// collection and must not change while the item is in the collection: remove the item, change
/// the key, and add it again. Items in other collections that refer to it with
/// <see cref="Attributes.SerializeIdAttribute"/> are written with the new key, but they are not
/// marked as modified; call <see cref="SetModified(TObject)"/> for them, or
/// <see cref="SetModified()"/> on their collections, or their files keep the old key.
/// </para>
/// <para>
/// The collection tracks which items were added, removed or replaced, so that
/// <see cref="ObjectGraph.WriteToLysFiles"/> and <see cref="ObjectGraph.WriteToJsonFiles"/> only
/// write the files that have changed. A change to a property of an item that is in the collection
/// cannot be detected; call <see cref="SetModified(TObject)"/> after it, or the change is not
/// written.
/// </para>
/// <para>
/// The collection is not thread-safe.
/// </para>
/// <para>
/// The restriction of <typeparamref name="TKey"/> to numbers or strings follows
/// <see href="https://stackoverflow.com/a/30660880"/>.
/// </para>
/// </remarks>
/// <typeparam name="TObject">The type of the items.</typeparam>
/// <typeparam name="TKey">The type of the key, a number type or <see cref="string"/>.</typeparam>
public class ObjectCollection<TObject, TKey> : IObjectCollection, IDictionary<TKey, TObject>, ICollection<TObject>
	where TObject : class
	where TKey : notnull, IComparable, IConvertible, IEquatable<TKey>
{
	// TODO: Add synchronisation/locking for access to this dictionary
	private readonly Dictionary<TKey, TObject> objects = [];

	/// <summary>
	/// Occurs when items are added to or removed from the collection, or it is cleared.
	/// </summary>
	/// <remarks>
	/// Replacing an item raises the event twice, for the removed and the added item. The event is
	/// not raised for items that are read from data, nor for changes to the properties of an item.
	/// </remarks>
	public event EventHandler<ObjectCollectionChangeEventArgs<TObject>>? CollectionChanged;

	/// <summary>
	/// Gets the item type of the collection.
	/// </summary>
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

	/// <summary>
	/// Gets a value indicating whether the collection has a <see cref="PartitionSelector"/>.
	/// </summary>
	public bool HasPartitioning => PartitionSelector != null;

	/// <summary>
	/// Gets the distinct partitions of the current items, or an empty list without
	/// <see cref="PartitionSelector"/>.
	/// </summary>
	/// <remarks>
	/// The list is computed from all items on each call.
	/// </remarks>
	public IList<string> Partitions =>
		PartitionSelector != null ?
			Values
				.GroupBy(u => PartitionSelector(u))
				.Select(g => g.Key)
				.ToList() :
			[];

	bool IObjectCollection.IsModified { get; set; }

	HashSet<string> IObjectCollection.ModifiedPartitions { get; } = [];

	/// <summary>
	/// Gets or sets a function that returns the partition of an item, which splits the collection
	/// into one file per partition.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The partition becomes part of the file name, <c>&lt;collection&gt;.&lt;partition&gt;.lys</c>,
	/// so it must only contain characters that are valid in file names. Writing a partitioned
	/// collection to a directory only writes the files of the partitions that have changed.
	/// </para>
	/// <para>
	/// Set it in the <c>Initialize</c> method of the object graph, before data is read. When the
	/// partition of an item changes, call <see cref="SetModified(TObject)"/> before and after the
	/// change. When the selector itself changes, call <see cref="SetModified()"/>. An item that is
	/// read from a file of another partition, or from the unpartitioned file, marks the whole
	/// collection as modified, so that the next write moves it into the right file.
	/// </para>
	/// </remarks>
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

	/// <summary>
	/// Adds the item if its key is not used by another item in the collection yet.
	/// </summary>
	/// <remarks>
	/// This doesn't change the key of the item. To add an item with a new key, set its key to the
	/// value of <see cref="GetUniqueKey"/> first.
	/// </remarks>
	/// <returns>true if the item was added; false if the key is already used.</returns>
	public bool TryAddWithUniqueKey(TObject item)
	{
		if (!((IDictionary<TKey, TObject>)this).ContainsKey(KeySelector(item)))
		{
			Add(item);
			return true;
		}
		return false;
	}

	/// <summary>
	/// Adds all items to the collection, like <see cref="Add"/>.
	/// </summary>
	/// <exception cref="ArgumentException">
	///   An item has a key that is already used. The items before it have been added.
	/// </exception>
	public void AddRange(IEnumerable<TObject> items)
	{
		foreach (var item in items)
		{
			Add(item);
		}
	}

	/// <summary>
	/// Returns the item with the key <paramref name="id"/>, or null if there is none.
	/// </summary>
	/// <exception cref="InvalidCastException">
	///   <paramref name="id"/> is not of type <typeparamref name="TKey"/>.
	/// </exception>
	public object? Find(object id) => Find((TKey)id);

	/// <summary>
	/// Returns the item with the key <paramref name="id"/>, or null if there is none.
	/// </summary>
	/// <remarks>
	/// Unlike the indexer, this doesn't throw for a missing key.
	/// </remarks>
	public TObject? Find(TKey id)
	{
		if (objects.TryGetValue(id, out var item))
		{
			return item;
		}
		return default;
	}

	/// <summary>
	/// Marks the entire collection as modified, so that all its files are written again.
	/// </summary>
	/// <remarks>
	/// Call this after changes that affect many items, after changing
	/// <see cref="PartitionSelector"/>, or before writing the graph to another directory. The
	/// modified partitions are cleared, as they are covered by the whole collection.
	/// </remarks>
	public void SetModified()
	{
		((IObjectCollection)this).IsModified = true;
		((IObjectCollection)this).ModifiedPartitions.Clear();
	}

	/// <summary>
	/// Marks the partition of an item as modified, or the whole collection if it isn't partitioned.
	/// </summary>
	/// <param name="item">The modified item. The partition is determined from the item.</param>
	/// <remarks>
	/// <para>
	/// Call this after changing a property of an item that is in the collection, so that the next
	/// write of the files includes the change. Adding, removing and replacing items marks them
	/// automatically.
	/// </para>
	/// <para>
	/// When the partition value has changed, this method must be called twice: before and after
	/// changing the new partition value. This ensures that the item will be removed from the old
	/// and written to the new partition file.
	/// </para>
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

	/// <summary>
	/// Gets a value indicating whether the collection is read-only, which it never is.
	/// </summary>
	[ExcludeFromCodeCoverage]
	public bool IsReadOnly => false;

	/// <summary>
	/// Gets the number of items in the collection.
	/// </summary>
	public int Count => objects.Count;

	/// <summary>
	/// Removes all items from the collection and marks it as modified.
	/// </summary>
	/// <remarks>
	/// <see cref="CollectionChanged"/> is raised once with
	/// <see cref="ObjectCollectionChangeType.Reset"/>, not for each item.
	/// </remarks>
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

	/// <summary>
	/// Gets the item with the key <paramref name="key"/>.
	/// </summary>
	/// <remarks>
	/// The indexer is read-only. Setting an item is only possible through
	/// <see cref="IDictionary{TKey, TValue}"/>, where the key must match the key of the item.
	/// </remarks>
	/// <exception cref="KeyNotFoundException">The collection has no item with the key.</exception>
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

	/// <summary>
	/// Gets the keys of all items.
	/// </summary>
	[ExcludeFromCodeCoverage]
	public ICollection<TKey> Keys => objects.Keys;

	/// <summary>
	/// Gets all items.
	/// </summary>
	[ExcludeFromCodeCoverage]
	public ICollection<TObject> Values => objects.Values;

	/// <summary>
	/// Removes the item with the key <paramref name="key"/> from the collection.
	/// </summary>
	/// <returns>true if the item was removed; false if the collection has no item with the key.</returns>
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

	/// <summary>
	/// Adds an item to the collection, with the key that its key property has.
	/// </summary>
	/// <remarks>
	/// Set the key before adding the item, e.g. from <see cref="GetUniqueKey"/>.
	/// </remarks>
	/// <exception cref="ArgumentException">The key is already used by an item in the collection.</exception>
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

	/// <summary>
	/// Indicates whether the item is in the collection.
	/// </summary>
	/// <remarks>
	/// This compares the items, not only their keys, and checks all items. To check for a key,
	/// use <see cref="Find(TKey)"/>.
	/// </remarks>
	public bool Contains(TObject item)
	{
		return objects.ContainsValue(item);
	}

	/// <summary>
	/// Copies all items to <paramref name="array"/>, starting at <paramref name="arrayIndex"/>.
	/// </summary>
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

/// <summary>
/// Provides data for the <see cref="ObjectCollection{TObject, TKey}.CollectionChanged"/> event.
/// </summary>
/// <typeparam name="TObject">The type of the items in the collection.</typeparam>
public class ObjectCollectionChangeEventArgs<TObject> : EventArgs
{
	/// <summary>
	/// The item that was added or removed, or null if the collection was cleared.
	/// </summary>
	public TObject? Item { get; init; }

	/// <summary>
	/// The kind of the change.
	/// </summary>
	public ObjectCollectionChangeType ChangeType { get; init; }
}

/// <summary>
/// Defines the kinds of changes to an <see cref="ObjectCollection{TObject, TKey}"/>.
/// </summary>
public enum ObjectCollectionChangeType
{
	/// <summary>
	/// No change.
	/// </summary>
	None,

	/// <summary>
	/// An item was added.
	/// </summary>
	Added,

	/// <summary>
	/// An item was removed.
	/// </summary>
	Removed,

	/// <summary>
	/// The collection was cleared.
	/// </summary>
	Reset
}
