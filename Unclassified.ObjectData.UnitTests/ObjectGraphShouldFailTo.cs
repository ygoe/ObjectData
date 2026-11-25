namespace Unclassified.ObjectData.UnitTests;

[TestClass]
public class ObjectGraphShouldFailTo
{
	[TestMethod]
	public void FindWrongKeyType()
	{
		var objectGraph = new MyObjectGraph();
		Assert.ThrowsException<InvalidCastException>(() => objectGraph.Universities.Find("abc"));
	}
}
