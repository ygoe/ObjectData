using System.Diagnostics;
using System.Globalization;

namespace Unclassified.ObjectData.UnitTests;

/// <summary>
/// Shows how ObjectCollection rejects invalid items and key requests.
/// </summary>
[TestClass]
public class ObjectCollectionShouldFailTo
{
	/// <summary>
	/// Checks that adding an item under a key that differs from its own key throws an
	/// ArgumentException on every access path and leaves the collection empty and unmodified.
	/// </summary>
	[TestMethod]
	[DataRow("Indexer")]
	[DataRow("IDictionary.Add")]
	[DataRow("ICollection.Add")]
	public void AddItemWithDifferentKey(string accessPath)
	{
		var objectGraph = new MyObjectGraph();
		var dictionary = (IDictionary<int, University>)objectGraph.Universities;
		var uni = new University { Id = 1, Name = "Uni 1" };
		Action add = accessPath switch
		{
			"Indexer" => () => dictionary[5] = uni,
			"IDictionary.Add" => () => dictionary.Add(5, uni),
			"ICollection.Add" => () => dictionary.Add(new KeyValuePair<int, University>(5, uni)),
			_ => throw new UnreachableException()
		};

		Assert.ThrowsExactly<ArgumentException>(add);

		Assert.IsEmpty(objectGraph.Universities);
		Assert.IsFalse(((IObjectCollection)objectGraph.Universities).IsModified);
	}

	/// <summary>
	/// Checks that adding an item with a key that is already taken throws an ArgumentException and
	/// keeps the stored item, without marking the collection modified or raising an event.
	/// </summary>
	[TestMethod]
	public void AddItemWithDuplicateKey()
	{
		var objectGraph = new MyObjectGraph();

		var uni1 = new University()
		{
			Id = 1,
			Name = "Uni 1"
		};
		var uni2 = new University()
		{
			Id = 1,
			Name = "Uni 2"
		};

		objectGraph.Universities.Add(uni1);
		var collection = (IObjectCollection)objectGraph.Universities;
		collection.IsModified = false;
		int eventCount = 0;
		objectGraph.Universities.CollectionChanged += (sender, args) => eventCount++;

		Assert.ThrowsExactly<ArgumentException>(() => objectGraph.Universities.Add(uni2));

		Assert.AreSame(uni1, objectGraph.Universities[1]);
		Assert.IsFalse(collection.IsModified);
		Assert.AreEqual(0, eventCount);
	}

	/// <summary>
	/// Checks that GetUniqueKey throws an InvalidOperationException when all positive keys of the
	/// key type are taken.
	/// </summary>
	[TestMethod]
	public void CreateUniqueKeyWhenAllKeysAreUsed()
	{
		string[] allPositiveKeys = [.. Enumerable
			.Range(1, sbyte.MaxValue)
			.Select(k => k.ToString(CultureInfo.InvariantCulture))];

		Assert.ThrowsExactly<InvalidOperationException>(
			() => KeyTypeCollection.GetUniqueKey(TypeCode.SByte, allPositiveKeys));
	}

	/// <summary>
	/// Checks that GetUniqueKey throws a NotSupportedException for a float key type.
	/// </summary>
	[TestMethod]
	public void CreateUniqueKeyIsolatedFloat()
	{
		var collection = new ObjectCollection<University, float>()
		{
			CreateInstance = _ => new(),
			KeySelector = x => x.Id
		};

		Assert.ThrowsExactly<NotSupportedException>(() => collection.GetUniqueKey());
	}
}
