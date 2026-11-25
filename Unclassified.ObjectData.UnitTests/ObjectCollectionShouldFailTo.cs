namespace Unclassified.ObjectData.UnitTests;

[TestClass]
public class ObjectCollectionShouldFailTo
{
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

		Assert.ThrowsException<ArgumentException>(() => objectGraph.Universities.Add(uni2));
	}

	[TestMethod]
	public void CreateUniqueKeyIsolatedFloat()
	{
		var collection = new ObjectCollection<University, float>()
		{
			CreateInstance = _ => new(),
			KeySelector = x => x.Id
		};

		Assert.ThrowsException<NotSupportedException>(() => collection.GetUniqueKey());
	}
}
