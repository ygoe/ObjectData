namespace Unclassified.ObjectData.UnitTests;

[TestClass]
public class ObjectCollectionShould
{
	[TestMethod]
	public void ReadEmptyCollection()
	{
		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.Add(new()
		{
			Id = 1,
			Name = "Uni 1"
		});

		Assert.AreEqual(1, objectGraph.Universities.Count);
		Assert.AreEqual("Uni 1", objectGraph.Universities[1].Name);

		Assert.AreEqual(0, objectGraph.Students.Count);
	}

	[TestMethod]
	public void Clear()
	{
		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.Add(new()
		{
			Id = 1,
			Name = "Uni 1"
		});

		Assert.AreEqual(1, objectGraph.Universities.Count);

		objectGraph.Universities.Clear();

		Assert.AreEqual(0, objectGraph.Universities.Count);
	}

	[TestMethod]
	public void AddRange()
	{
		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.AddRange([new()
			{
				Id = 1,
				Name = "Uni 1"
			},
			new()
			{
				Id = 2,
				Name = "Uni 2"
			}]);

		Assert.AreEqual(2, objectGraph.Universities.Count);
	}

	[TestMethod]
	public void RemoveByKey()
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

		objectGraph.Universities.Remove(1);

		Assert.AreEqual(1, objectGraph.Universities.Count);
	}

	[TestMethod]
	public void RemoveByValue()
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

		objectGraph.Universities.Remove(objectGraph.Universities[2]);

		Assert.AreEqual(1, objectGraph.Universities.Count);
	}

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

		Assert.AreEqual(2, lastEventArgs.Count);
		Assert.AreEqual(ObjectCollectionChangeType.Removed, lastEventArgs[0].ChangeType);
		Assert.AreEqual(uni1, lastEventArgs[0].Item);
		Assert.AreEqual(ObjectCollectionChangeType.Added, lastEventArgs[1].ChangeType);
		Assert.AreEqual(uni1a, lastEventArgs[1].Item);
	}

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

		Assert.AreEqual(2, objectGraph.Universities.Count);
		Assert.AreEqual(uni2, objectGraph.Universities[2]);
	}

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

		Assert.AreEqual(1, objectGraph.Universities.Count);
		Assert.AreEqual(uni1, objectGraph.Universities[1]);
	}

	[TestMethod]
	public void CreateUniqueStringKey()
	{
		var objectGraph = new MyObjectGraph();
		objectGraph.Courses.Add(new()
		{
			CourseId = "intro",
			Name = "Introduction"
		});

		var course2 = new Course
		{
			CourseId = objectGraph.Courses.GetUniqueKey(),
			Name = "Course 2"
		};
		objectGraph.Courses.TryAddWithUniqueKey(course2);

		Assert.AreEqual(2, objectGraph.Courses.Count);
		Assert.IsNotNull(course2.CourseId);
		Assert.AreEqual(course2, objectGraph.Courses[course2.CourseId]);
	}

	[TestMethod]
	public void CreateUniqueIntKeyConcurrent()
	{
		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.Add(new()
		{
			Id = 1,
			Name = "Uni 1"
		});

		var uni2a = new University
		{
			Id = objectGraph.Universities.GetUniqueKey(),
			Name = "Uni 2a"
		};
		var uni2b = new University
		{
			Id = objectGraph.Universities.GetUniqueKey(),
			Name = "Uni 2b"
		};

		objectGraph.Universities.TryAddWithUniqueKey(uni2a);

		Assert.IsFalse(objectGraph.Universities.TryAddWithUniqueKey(uni2b));
		uni2b.Id = objectGraph.Universities.GetUniqueKey();
		Assert.IsTrue(objectGraph.Universities.TryAddWithUniqueKey(uni2b));

		Assert.AreEqual(3, objectGraph.Universities.Count);
		Assert.AreEqual(uni2a, objectGraph.Universities[2]);
		Assert.AreEqual(uni2b, objectGraph.Universities[3]);
	}

	[TestMethod]
	public void CreateUniqueKeyIsolatedInt8()
	{
		var collection = new ObjectCollection<University, sbyte>()
		{
			CreateInstance = _ => new(),
			KeySelector = x => (sbyte)x.Id
		};

		Assert.AreEqual(1, collection.GetUniqueKey());

		collection.Add(new() { Id = 2 });

		Assert.AreEqual(3, collection.GetUniqueKey());
	}

	[TestMethod]
	public void CreateUniqueKeyIsolatedUInt8()
	{
		var collection = new ObjectCollection<University, byte>()
		{
			CreateInstance = _ => new(),
			KeySelector = x => (byte)x.Id
		};

		Assert.AreEqual(1, collection.GetUniqueKey());

		collection.Add(new() { Id = 2 });

		Assert.AreEqual(3, collection.GetUniqueKey());
	}

	[TestMethod]
	public void CreateUniqueKeyIsolatedInt16()
	{
		var collection = new ObjectCollection<University, short>()
		{
			CreateInstance = _ => new(),
			KeySelector = x => (short)x.Id
		};

		Assert.AreEqual(1, collection.GetUniqueKey());

		collection.Add(new() { Id = 2 });

		Assert.AreEqual(3, collection.GetUniqueKey());
	}

	[TestMethod]
	public void CreateUniqueKeyIsolatedUInt16()
	{
		var collection = new ObjectCollection<University, ushort>()
		{
			CreateInstance = _ => new(),
			KeySelector = x => (ushort)x.Id
		};

		Assert.AreEqual(1, collection.GetUniqueKey());

		collection.Add(new() { Id = 2 });

		Assert.AreEqual(3, collection.GetUniqueKey());
	}

	[TestMethod]
	public void CreateUniqueKeyIsolatedUInt32()
	{
		var collection = new ObjectCollection<University, uint>()
		{
			CreateInstance = _ => new(),
			KeySelector = x => (uint)x.Id
		};

		Assert.AreEqual(1u, collection.GetUniqueKey());

		collection.Add(new() { Id = 2 });

		Assert.AreEqual(3u, collection.GetUniqueKey());
	}

	[TestMethod]
	public void CreateUniqueKeyIsolatedInt64()
	{
		var collection = new ObjectCollection<University, long>()
		{
			CreateInstance = _ => new(),
			KeySelector = x => x.Id
		};

		Assert.AreEqual(1, collection.GetUniqueKey());

		collection.Add(new() { Id = 2 });

		Assert.AreEqual(3, collection.GetUniqueKey());
	}

	[TestMethod]
	public void CreateUniqueKeyIsolatedUInt64()
	{
		var collection = new ObjectCollection<University, ulong>()
		{
			CreateInstance = _ => new(),
			KeySelector = x => (ulong)x.Id
		};

		Assert.AreEqual(1UL, collection.GetUniqueKey());

		collection.Add(new() { Id = 2 });

		Assert.AreEqual(3UL, collection.GetUniqueKey());
	}

	[TestMethod]
	public void ReturnEmptyPartitionsWithoutPartitionSelector()
	{
		var objectGraph = new MyObjectGraph();

		Assert.AreEqual(0, objectGraph.Universities.Partitions.Count);
	}

	[TestMethod]
	public void MarkModifiedWhenReplacingThroughIndexer()
	{
		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.Add(new() { Id = 1, Name = "Uni 1" });
		var collection = (IObjectCollection)objectGraph.Universities;
		collection.IsModified = false;

		((IDictionary<int, University>)objectGraph.Universities)[1] = new() { Id = 1, Name = "New Uni 1" };

		Assert.IsTrue(collection.IsModified);
	}

	[TestMethod]
	public void MarkModifiedWhenAddingKeyValuePair()
	{
		var objectGraph = new MyObjectGraph();
		var collection = (IObjectCollection)objectGraph.Universities;

		((ICollection<KeyValuePair<int, University>>)objectGraph.Universities).Add(new(1, new() { Id = 1, Name = "Uni 1" }));

		Assert.IsTrue(collection.IsModified);
	}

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
		CollectionAssert.AreEquivalent(new[] { "arts", "music" }, collection.ModifiedPartitions.ToArray());
	}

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
