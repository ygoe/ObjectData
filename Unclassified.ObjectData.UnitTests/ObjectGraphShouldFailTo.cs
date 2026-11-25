namespace Unclassified.ObjectData.UnitTests;

[TestClass]
public class ObjectGraphShouldFailTo
{
	[TestMethod]
	public void FindWrongKeyType()
	{
		var objectGraph = new MyObjectGraph();
		Assert.ThrowsExactly<InvalidCastException>(() => objectGraph.Universities.Find("abc"));
	}
}
