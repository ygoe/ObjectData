using System.Text;

namespace Unclassified.ObjectData.UnitTests;

/// <summary>
/// Shows how ObjectGraph rejects invalid lookups and reads, in both formats.
/// </summary>
[TestClass]
public class ObjectGraphShouldFailTo
{
	[TestMethod]
	public void FindWithWrongKeyType()
	{
		var objectGraph = new MyObjectGraph();

		Assert.ThrowsExactly<InvalidCastException>(() => objectGraph.Find<University>("abc"));
	}

	[TestMethod]
	[DataRow(nameof(ObjectGraph.ReadLys))]
	[DataRow(nameof(ObjectGraph.ReadJson))]
	[DataRow(nameof(ObjectGraph.ReadFromLysFiles))]
	[DataRow(nameof(ObjectGraph.ReadFromJsonFiles))]
	public void ReadIntoGraphWithItems(string methodName)
	{
		using var tempDir = new TempDirectory();
		var objectGraph = new MyObjectGraph();
		objectGraph.Courses.Add(new() { CourseId = "intro" });
		Action read = methodName switch
		{
			nameof(ObjectGraph.ReadLys) => () => objectGraph.ReadLys(Encoding.UTF8.GetBytes("universities:\n")),
			nameof(ObjectGraph.ReadJson) => () => objectGraph.ReadJson(Encoding.UTF8.GetBytes("{}")),
			nameof(ObjectGraph.ReadFromLysFiles) => () => objectGraph.ReadFromLysFiles(tempDir.FullName),
			nameof(ObjectGraph.ReadFromJsonFiles) => () => objectGraph.ReadFromJsonFiles(tempDir.FullName),
			_ => throw new ArgumentOutOfRangeException(nameof(methodName), methodName, "Unknown method name.")
		};

		Assert.ThrowsExactly<InvalidOperationException>(read);

		CollectionAssert.AreEqual(new[] { "intro" }, objectGraph.Courses.Keys.ToArray());
	}

	[TestMethod]
	public void ReadInvalidLysItemAndKeepItemsReadBefore()
	{
		string source = """
			universities:
			  - id: 1
			    name: "Uni 1"
			  - id: 2
			    name: 5
			""";
		var objectGraph = new MyObjectGraph();

		Assert.ThrowsExactly<LysSerializationException>(
			() => objectGraph.ReadLys(Encoding.UTF8.GetBytes(source)));

		CollectionAssert.AreEqual(new[] { 1 }, objectGraph.Universities.Keys.ToArray());
	}

	[TestMethod]
	public void ReadInvalidJsonItemAndKeepItemsReadBefore()
	{
		string source = """{"universities":[{"id":1,"name":"Uni 1"},{"id":2,"name":5}]}""";
		var objectGraph = new MyObjectGraph();

		Assert.ThrowsExactly<JsonSerializationException>(
			() => objectGraph.ReadJson(Encoding.UTF8.GetBytes(source)));

		CollectionAssert.AreEqual(new[] { 1 }, objectGraph.Universities.Keys.ToArray());
	}
}
