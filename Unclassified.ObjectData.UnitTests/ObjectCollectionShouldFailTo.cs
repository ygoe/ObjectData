using System.Diagnostics;

namespace Unclassified.ObjectData.UnitTests;

[TestClass]
public class ObjectCollectionShouldFailTo
{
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

		Assert.AreEqual(0, objectGraph.Universities.Count);
		Assert.IsFalse(((IObjectCollection)objectGraph.Universities).IsModified);
	}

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

		Assert.ThrowsExactly<ArgumentException>(() => objectGraph.Universities.Add(uni2));
	}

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
