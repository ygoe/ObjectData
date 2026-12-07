using System.Text;

namespace Unclassified.ObjectData.UnitTests;

/// <summary>
/// Shows how ObjectCollection stores items, raises events and tracks changes for the next write.
/// </summary>
[TestClass]
public class ObjectCollectionShould
{
	/// <summary>
	/// Checks that a cleared collection is written as an empty file that is read back as an empty
	/// collection.
	/// </summary>
	[TestMethod]
	public void WriteEmptyFileAfterClear()
	{
		using var tempDir = new TempDirectory();
		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.Add(new() { Id = 1, Name = "Uni 1" });
		objectGraph.Universities.Add(new() { Id = 2, Name = "Uni 2" });
		objectGraph.WriteToLysFiles(tempDir.FullName);

		objectGraph.Universities.Clear();
		objectGraph.WriteToLysFiles(tempDir.FullName);

		Assert.IsEmpty(objectGraph.Universities);
		var readGraph = new MyObjectGraph();
		readGraph.ReadFromLysFiles(tempDir.FullName);
		Assert.IsEmpty(readGraph.Universities);
	}

	/// <summary>
	/// Checks that writing a cleared partitioned collection deletes all its partition files.
	/// </summary>
	[TestMethod]
	public void DeletePartitionFilesAfterClear()
	{
		using var tempDir = new TempDirectory();
		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.PartitionSelector = u => u.Field.ToString().ToLowerInvariant();
		objectGraph.Universities.Add(new() { Id = 1, Field = UniField.Arts });
		objectGraph.Universities.Add(new() { Id = 2, Field = UniField.Business });
		objectGraph.WriteToLysFiles(tempDir.FullName);

		objectGraph.Universities.Clear();
		objectGraph.WriteToLysFiles(tempDir.FullName);

		Assert.IsEmpty(Directory.GetFiles(tempDir.FullName, "universities.*"));
	}

	/// <summary>
	/// Checks that AddRange adds every item under its key.
	/// </summary>
	[TestMethod]
	public void AddRange()
	{
		var uni1 = new University { Id = 1, Name = "Uni 1" };
		var uni2 = new University { Id = 2, Name = "Uni 2" };
		var objectGraph = new MyObjectGraph();

		objectGraph.Universities.AddRange([uni1, uni2]);

		Assert.HasCount(2, objectGraph.Universities);
		Assert.AreSame(uni1, objectGraph.Universities[1]);
		Assert.AreSame(uni2, objectGraph.Universities[2]);
	}

	/// <summary>
	/// Checks that an item removed by key or by instance is gone from the collection and from the
	/// file written next.
	/// </summary>
	[TestMethod]
	[DataRow(true)]
	[DataRow(false)]
	public void RemoveItemFromNextWrite(bool isRemovedByKey)
	{
		using var tempDir = new TempDirectory();
		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.Add(new() { Id = 1, Name = "Uni 1" });
		var uni2 = new University { Id = 2, Name = "Uni 2" };
		objectGraph.Universities.Add(uni2);
		objectGraph.WriteToLysFiles(tempDir.FullName);

		bool isRemoved = isRemovedByKey ?
			objectGraph.Universities.Remove(1) :
			objectGraph.Universities.Remove(objectGraph.Universities[1]);
		objectGraph.WriteToLysFiles(tempDir.FullName);

		Assert.IsTrue(isRemoved);
		Assert.HasCount(1, objectGraph.Universities);
		Assert.AreSame(uni2, objectGraph.Universities[2]);
		var readGraph = new MyObjectGraph();
		readGraph.ReadFromLysFiles(tempDir.FullName);
		Assert.AreSequenceEqual([2], readGraph.Universities.Keys);
	}

	/// <summary>
	/// Checks that removing a key or an item that is not in the collection returns false, changes
	/// nothing, does not mark the collection modified and raises no event.
	/// </summary>
	[TestMethod]
	[DataRow(true)]
	[DataRow(false)]
	public void IgnoreRemovingMissingItem(bool isRemovedByKey)
	{
		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.Add(new() { Id = 1, Name = "Uni 1" });
		var collection = (IObjectCollection)objectGraph.Universities;
		collection.IsModified = false;
		int eventCount = 0;
		objectGraph.Universities.CollectionChanged += (sender, args) => eventCount++;

		bool isRemoved = isRemovedByKey ?
			objectGraph.Universities.Remove(2) :
			objectGraph.Universities.Remove(new University { Id = 2 });

		Assert.IsFalse(isRemoved);
		Assert.HasCount(1, objectGraph.Universities);
		Assert.IsFalse(collection.IsModified);
		Assert.AreEqual(0, eventCount);
	}

	/// <summary>
	/// Checks that adding an item raises CollectionChanged with the Added change type and the item.
	/// </summary>
	[TestMethod]
	public void RaiseAddedEvent()
	{
		var uni = new University
		{
			Id = 1,
			Name = "Uni 1"
		};

		var objectGraph = new MyObjectGraph();
		ObjectCollectionChangeEventArgs<University>? lastEventArgs = null;
		objectGraph.Universities.CollectionChanged += (s, a) => lastEventArgs = a;

		objectGraph.Universities.Add(uni);

		Assert.IsNotNull(lastEventArgs);
		Assert.AreEqual(ObjectCollectionChangeType.Added, lastEventArgs.ChangeType);
		Assert.AreEqual(uni, lastEventArgs.Item);
	}

	/// <summary>
	/// Checks that removing an item by instance or by key raises CollectionChanged with the Removed
	/// change type and the item.
	/// </summary>
	[TestMethod]
	public void RaiseRemovedEvent()
	{
		var uni1 = new University
		{
			Id = 1,
			Name = "Uni 1"
		};
		var uni2 = new University
		{
			Id = 2,
			Name = "Uni 2"
		};

		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.Add(uni1);
		objectGraph.Universities.Add(uni2);

		ObjectCollectionChangeEventArgs<University>? lastEventArgs = null;
		objectGraph.Universities.CollectionChanged += (s, a) => lastEventArgs = a;

		objectGraph.Universities.Remove(uni1);

		Assert.IsNotNull(lastEventArgs);
		Assert.AreEqual(ObjectCollectionChangeType.Removed, lastEventArgs.ChangeType);
		Assert.AreEqual(uni1, lastEventArgs.Item);

		objectGraph.Universities.Remove(uni2.Id);

		Assert.IsNotNull(lastEventArgs);
		Assert.AreEqual(ObjectCollectionChangeType.Removed, lastEventArgs.ChangeType);
		Assert.AreEqual(uni2, lastEventArgs.Item);
	}

	/// <summary>
	/// Checks that replacing an item through the dictionary indexer raises a Removed event for the
	/// old item followed by an Added event for the new one.
	/// </summary>
	[TestMethod]
	public void RaiseReplacedEvent()
	{
		var uni1 = new University
		{
			Id = 1,
			Name = "Uni 1"
		};
		var uni1a = new University
		{
			Id = 1,
			Name = "New Uni 1"
		};

		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.Add(uni1);

		List<ObjectCollectionChangeEventArgs<University>> lastEventArgs = [];
		objectGraph.Universities.CollectionChanged += (s, a) => lastEventArgs.Add(a);

		((IDictionary<int, University>)objectGraph.Universities)[1] = uni1a;

		Assert.HasCount(2, lastEventArgs);
		Assert.AreEqual(ObjectCollectionChangeType.Removed, lastEventArgs[0].ChangeType);
		Assert.AreEqual(uni1, lastEventArgs[0].Item);
		Assert.AreEqual(ObjectCollectionChangeType.Added, lastEventArgs[1].ChangeType);
		Assert.AreEqual(uni1a, lastEventArgs[1].Item);
	}

	/// <summary>
	/// Checks that clearing the collection raises CollectionChanged with the Reset change type and
	/// no item.
	/// </summary>
	[TestMethod]
	public void RaiseResetEvent()
	{
		var uni = new University
		{
			Id = 1,
			Name = "Uni 1"
		};

		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.Add(uni);

		ObjectCollectionChangeEventArgs<University>? lastEventArgs = null;
		objectGraph.Universities.CollectionChanged += (s, a) => lastEventArgs = a;

		objectGraph.Universities.Clear();

		Assert.IsNotNull(lastEventArgs);
		Assert.AreEqual(ObjectCollectionChangeType.Reset, lastEventArgs.ChangeType);
		Assert.IsNull(lastEventArgs.Item);
	}

	/// <summary>
	/// Checks that Contains finds a stored item and does not find an item that was never added.
	/// </summary>
	[TestMethod]
	public void Contains()
	{
		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.Add(new()
		{
			Id = 1,
			Name = "Uni 1"
		});
		objectGraph.Universities.Add(new()
		{
			Id = 2,
			Name = "Uni 2"
		});

		Assert.IsTrue(objectGraph.Universities.Contains(objectGraph.Universities[2]));
		Assert.IsFalse(objectGraph.Universities.Contains(new University()));
	}

	/// <summary>
	/// Checks that GetUniqueKey returns the next free int key, under which TryAddWithUniqueKey adds
	/// the item.
	/// </summary>
	[TestMethod]
	public void CreateUniqueIntKey()
	{
		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.Add(new()
		{
			Id = 1,
			Name = "Uni 1"
		});

		var uni2 = new University
		{
			Id = objectGraph.Universities.GetUniqueKey(),
			Name = "Uni 2"
		};
		objectGraph.Universities.TryAddWithUniqueKey(uni2);

		Assert.HasCount(2, objectGraph.Universities);
		Assert.AreEqual(uni2, objectGraph.Universities[2]);
	}

	/// <summary>
	/// Checks that GetUniqueKey returns 1 as the first int key of an empty collection.
	/// </summary>
	[TestMethod]
	public void CreateUniqueIntKeyOnEmptyCollection()
	{
		var objectGraph = new MyObjectGraph();
		var uni1 = new University
		{
			Id = objectGraph.Universities.GetUniqueKey(),
			Name = "Uni 1"
		};
		objectGraph.Universities.TryAddWithUniqueKey(uni1);

		Assert.HasCount(1, objectGraph.Universities);
		Assert.AreEqual(uni1, objectGraph.Universities[1]);
	}

	/// <summary>
	/// Checks that GetUniqueKey returns a string key that differs from the existing key and from
	/// the previously returned one.
	/// </summary>
	[TestMethod]
	public void CreateUniqueStringKey()
	{
		var objectGraph = new MyObjectGraph();
		objectGraph.Courses.Add(new()
		{
			CourseId = "intro",
			Name = "Introduction"
		});

		string key1 = objectGraph.Courses.GetUniqueKey();
		string key2 = objectGraph.Courses.GetUniqueKey();

		Assert.AreNotEqual("intro", key1);
		Assert.AreNotEqual(key1, key2);
	}

	/// <summary>
	/// Checks that TryAddWithUniqueKey returns false and keeps the stored item when the key is
	/// already taken.
	/// </summary>
	[TestMethod]
	public void RejectTakenKeyInTryAddWithUniqueKey()
	{
		var objectGraph = new MyObjectGraph();
		var uni1 = new University { Id = 1, Name = "Uni 1" };
		objectGraph.Universities.Add(uni1);

		bool isAdded = objectGraph.Universities.TryAddWithUniqueKey(new() { Id = 1, Name = "Uni 1a" });

		Assert.IsFalse(isAdded);
		Assert.HasCount(1, objectGraph.Universities);
		Assert.AreSame(uni1, objectGraph.Universities[1]);
	}

	/// <summary>
	/// Checks that GetUniqueKey returns the key after the largest one for each integer key type, or
	/// the smallest free key when the largest is the type's maximum value.
	/// </summary>
	[TestMethod]
	[DataRow(TypeCode.SByte, new string[0], "1")]
	[DataRow(TypeCode.SByte, new[] { "2" }, "3")]
	[DataRow(TypeCode.SByte, new[] { "127" }, "1")]
	[DataRow(TypeCode.SByte, new[] { "1", "2", "127" }, "3")]
	[DataRow(TypeCode.Byte, new[] { "2" }, "3")]
	[DataRow(TypeCode.Byte, new[] { "1", "255" }, "2")]
	[DataRow(TypeCode.Int16, new[] { "2" }, "3")]
	[DataRow(TypeCode.UInt16, new[] { "2" }, "3")]
	[DataRow(TypeCode.Int32, new[] { "2" }, "3")]
	[DataRow(TypeCode.Int32, new[] { "2147483647" }, "1")]
	[DataRow(TypeCode.UInt32, new[] { "2" }, "3")]
	[DataRow(TypeCode.Int64, new[] { "2" }, "3")]
	[DataRow(TypeCode.UInt64, new[] { "2" }, "3")]
	[DataRow(TypeCode.UInt64, new[] { "9223372036854775808" }, "9223372036854775809")]
	[DataRow(TypeCode.UInt64, new[] { "1", "18446744073709551615" }, "2")]
	public void CreateUniqueKeyForKeyType(TypeCode keyType, string[] existingKeys, string expectedKey)
	{
		string key = KeyTypeCollection.GetUniqueKey(keyType, existingKeys);

		Assert.AreEqual(expectedKey, key);
	}

	/// <summary>
	/// Checks that a collection without a PartitionSelector has no partitions.
	/// </summary>
	[TestMethod]
	public void ReturnEmptyPartitionsWithoutPartitionSelector()
	{
		var objectGraph = new MyObjectGraph();

		Assert.IsEmpty(objectGraph.Universities.Partitions);
	}

	/// <summary>
	/// Checks that adding a key-value pair through the ICollection interface marks the collection
	/// modified.
	/// </summary>
	[TestMethod]
	public void MarkModifiedWhenAddingKeyValuePair()
	{
		var objectGraph = new MyObjectGraph();
		var collection = (IObjectCollection)objectGraph.Universities;

		((ICollection<KeyValuePair<int, University>>)objectGraph.Universities).Add(new(1, new() { Id = 1, Name = "Uni 1" }));

		Assert.IsTrue(collection.IsModified);
	}

	/// <summary>
	/// Checks that adding an item through the IDictionary interface marks the collection modified
	/// and raises an Added event.
	/// </summary>
	[TestMethod]
	public void MarkModifiedAndRaiseEventWhenAddingThroughDictionary()
	{
		var objectGraph = new MyObjectGraph();
		var collection = (IObjectCollection)objectGraph.Universities;
		var uni = new University { Id = 1, Name = "Uni 1" };
		ObjectCollectionChangeEventArgs<University>? lastEventArgs = null;
		objectGraph.Universities.CollectionChanged += (sender, args) => lastEventArgs = args;

		((IDictionary<int, University>)objectGraph.Universities).Add(1, uni);

		Assert.IsTrue(collection.IsModified);
		Assert.IsNotNull(lastEventArgs);
		Assert.AreEqual(ObjectCollectionChangeType.Added, lastEventArgs.ChangeType);
		Assert.AreSame(uni, lastEventArgs.Item);
	}

	/// <summary>
	/// Checks that removing a key-value pair through the ICollection interface marks the item's
	/// partition modified and raises a Removed event.
	/// </summary>
	[TestMethod]
	public void MarkPartitionAndRaiseEventWhenRemovingKeyValuePair()
	{
		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.PartitionSelector = u => u.Field.ToString().ToLowerInvariant();
		var uni = new University { Id = 1, Field = UniField.Arts };
		objectGraph.Universities.Add(uni);
		var collection = (IObjectCollection)objectGraph.Universities;
		collection.ModifiedPartitions.Clear();
		ObjectCollectionChangeEventArgs<University>? lastEventArgs = null;
		objectGraph.Universities.CollectionChanged += (sender, args) => lastEventArgs = args;

		bool isRemoved = ((ICollection<KeyValuePair<int, University>>)objectGraph.Universities)
			.Remove(new(1, uni));

		Assert.IsTrue(isRemoved);
		Assert.AreSequenceEqual(["arts"], collection.ModifiedPartitions);
		Assert.IsNotNull(lastEventArgs);
		Assert.AreEqual(ObjectCollectionChangeType.Removed, lastEventArgs.ChangeType);
		Assert.AreSame(uni, lastEventArgs.Item);
	}

	/// <summary>
	/// Checks that replacing an item through the dictionary indexer with one in another partition
	/// marks both partitions modified but not the whole collection.
	/// </summary>
	[TestMethod]
	public void MarkOldAndNewPartitionModifiedWhenReplacingThroughIndexer()
	{
		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.PartitionSelector = u => u.Field.ToString().ToLowerInvariant();
		objectGraph.Universities.Add(new() { Id = 1, Field = UniField.Arts });
		objectGraph.Universities.Add(new() { Id = 2, Field = UniField.Business });
		var collection = (IObjectCollection)objectGraph.Universities;
		collection.ModifiedPartitions.Clear();

		((IDictionary<int, University>)objectGraph.Universities)[1] = new() { Id = 1, Field = UniField.Music };

		Assert.IsFalse(collection.IsModified);
		Assert.AreSequenceEqual(
			["arts", "music"],
			collection.ModifiedPartitions,
			SequenceOrder.InAnyOrder);
	}

	/// <summary>
	/// Checks that an item replaced through the dictionary indexer is written to the Lys file on
	/// the next write.
	/// </summary>
	[TestMethod]
	public void WriteItemReplacedThroughIndexerToLysFile()
	{
		using var tempDir = new TempDirectory();
		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.Add(new() { Id = 1, Name = "Uni 1" });
		objectGraph.WriteToLysFiles(tempDir.FullName);

		((IDictionary<int, University>)objectGraph.Universities)[1] = new() { Id = 1, Name = "New Uni 1" };
		objectGraph.WriteToLysFiles(tempDir.FullName);

		var readGraph = new MyObjectGraph();
		readGraph.ReadFromLysFiles(tempDir.FullName);
		Assert.AreEqual("New Uni 1", readGraph.Universities[1].Name);
	}

	/// <summary>
	/// Checks that calling SetModified before and after changing an item's partition rewrites both
	/// partition files, so that the item is read back only from its new partition.
	/// </summary>
	[TestMethod]
	public void RewriteOldAndNewPartitionFileWhenPartitionChanges()
	{
		using var tempDir = new TempDirectory();
		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.PartitionSelector = u => u.Field.ToString().ToLowerInvariant();
		var uni1 = new University { Id = 1, Field = UniField.Arts };
		objectGraph.Universities.Add(uni1);
		objectGraph.Universities.Add(new() { Id = 2, Field = UniField.Arts });
		objectGraph.WriteToLysFiles(tempDir.FullName);

		objectGraph.Universities.SetModified(uni1);
		uni1.Field = UniField.Music;
		objectGraph.Universities.SetModified(uni1);
		objectGraph.WriteToLysFiles(tempDir.FullName);

		var readGraph = new MyObjectGraph();
		readGraph.Universities.PartitionSelector = u => u.Field.ToString().ToLowerInvariant();
		readGraph.ReadFromLysFiles(tempDir.FullName);
		Assert.AreEqual(UniField.Music, readGraph.Universities[1].Field);
		Assert.AreEqual(UniField.Arts, readGraph.Universities[2].Field);
		Assert.IsFalse(((IObjectCollection)readGraph.Universities).IsModified);
	}

	/// <summary>
	/// Checks that reading a partitioned collection from a single Lys document marks the whole
	/// collection modified.
	/// </summary>
	[TestMethod]
	public void MarkWholeCollectionWhenReadingPartitionedCollectionFromDocument()
	{
		string source = """
			universities:
			  - id: 1
			    field: "arts"
			""";
		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.PartitionSelector = u => u.Field.ToString().ToLowerInvariant();

		objectGraph.ReadLys(Encoding.UTF8.GetBytes(source));

		Assert.IsTrue(((IObjectCollection)objectGraph.Universities).IsModified);
	}

	/// <summary>
	/// Checks that removing a different instance with the key of a stored item returns false, keeps
	/// the stored item, marks no partition and raises no event.
	/// </summary>
	[TestMethod]
	public void KeepStoredItemWhenRemovingOtherInstanceWithSameKey()
	{
		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.PartitionSelector = u => u.Field.ToString().ToLowerInvariant();
		var storedUni = new University { Id = 1, Field = UniField.Arts };
		objectGraph.Universities.Add(storedUni);
		var collection = (IObjectCollection)objectGraph.Universities;
		collection.ModifiedPartitions.Clear();
		int eventCount = 0;
		objectGraph.Universities.CollectionChanged += (sender, args) => eventCount++;

		bool isRemoved = objectGraph.Universities.Remove(new University { Id = 1, Field = UniField.Music });

		Assert.IsFalse(isRemoved);
		Assert.AreSame(storedUni, objectGraph.Universities[1]);
		Assert.IsEmpty(collection.ModifiedPartitions);
		Assert.AreEqual(0, eventCount);
	}
}
