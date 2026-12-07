using System.Text;

namespace Unclassified.ObjectData.UnitTests;

/// <summary>
/// Shows how ObjectGraph rejects invalid lookups and reads, in both formats.
/// </summary>
[TestClass]
public class ObjectGraphShouldFailTo
{
	/// <summary>
	/// Checks that Find throws an InvalidCastException for a key of another type than the
	/// collection's key type.
	/// </summary>
	[TestMethod]
	public void FindWithWrongKeyType()
	{
		var objectGraph = new MyObjectGraph();

		Assert.ThrowsExactly<InvalidCastException>(() => objectGraph.Find<University>("abc"));
	}

	/// <summary>
	/// Checks that every read method throws an InvalidOperationException for a graph that already
	/// has items, and keeps those items.
	/// </summary>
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

		Assert.AreSequenceEqual(["intro"], objectGraph.Courses.Keys);
	}

	/// <summary>
	/// Checks that a Lys item with a value of the wrong type throws a LysSerializationException and
	/// keeps the items read before it.
	/// </summary>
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

		Assert.AreSequenceEqual([1], objectGraph.Universities.Keys);
	}

	/// <summary>
	/// Checks that a JSON item with a value of the wrong type throws a JsonSerializationException
	/// and keeps the items read before it.
	/// </summary>
	[TestMethod]
	public void ReadInvalidJsonItemAndKeepItemsReadBefore()
	{
		string source = """{"universities":[{"id":1,"name":"Uni 1"},{"id":2,"name":5}]}""";
		var objectGraph = new MyObjectGraph();

		Assert.ThrowsExactly<JsonSerializationException>(
			() => objectGraph.ReadJson(Encoding.UTF8.GetBytes(source)));

		Assert.AreSequenceEqual([1], objectGraph.Universities.Keys);
	}
}
