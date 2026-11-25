using System.Text;
using System.Text.Json;
using Unclassified.ObjectData.UnitTests.Util;

namespace Unclassified.ObjectData.UnitTests;

[TestClass]
public class ObjectGraphJsonShouldFailTo
{
	[TestMethod]
	public void ReadInvalidTypeNameType()
	{
		string source = """
			{
			  "students": [{
			    "type": 123
			  }]
			}
			""";

		var objectGraph = new MyObjectGraph();
		AssertJsonException(
			() => objectGraph.ReadJson(Encoding.UTF8.GetBytes(source)),
			"Unexpected JSON token Number for derived object type, expecting String.");
	}

	[TestMethod]
	public void ReadUnknownTypeName()
	{
		string source = """
			{
			  "students": [{
			    "type": "abc"
			  }]
			}
			""";

		var objectGraph = new MyObjectGraph();
		AssertJsonException(
			() => objectGraph.ReadJson(Encoding.UTF8.GetBytes(source)),
			"Type name \"abc\" for base class \"Student\" not recognised.");
	}

	[TestMethod]
	public void ReadRootList()
	{
		string source = """
			[
			  1,
			  2
			]
			""";

		var objectGraph = new MyObjectGraph();
		AssertJsonException(
			() => objectGraph.ReadJson(Encoding.UTF8.GetBytes(source)),
			"Unexpected JSON token StartArray for object, expecting StartObject.");
	}

	[TestMethod]
	public void ReadNonListCollection()
	{
		string source = """
			{
			  "universities": {
			    "a": 1
			  }
			}
			""";

		var objectGraph = new MyObjectGraph();
		AssertJsonException(
			() => objectGraph.ReadJson(Encoding.UTF8.GetBytes(source)),
			"Unexpected JSON token StartObject for ObjectCollection, expecting StartArray.");
	}

	[TestMethod]
	public void ReadNonObjectCollectionItem()
	{
		string source = """
			{
			  "universities": [
			    1
			  ]
			}
			""";

		var objectGraph = new MyObjectGraph();
		AssertJsonException(
			() => objectGraph.ReadJson(Encoding.UTF8.GetBytes(source)),
			"Unexpected JSON token Number for ObjectCollection item, expecting StartObject.");
	}

	[TestMethod]
	public void ReadUnknownCollection()
	{
		string source = """
			{
			  "students": [{
			    "id": 1
			  }],
			  "something": [{
			    "id": 1
			  }]
			}
			""";

		var objectGraph = new MyObjectGraph();
		AssertJsonException(
			() => objectGraph.ReadJson(Encoding.UTF8.GetBytes(source)),
			"Unknown collection name \"something\".");
	}

	[TestMethod]
	public void ReadWrongCollectionFromFiles()
	{
		using var tempDir = new TempDirectory();
		File.WriteAllText(Path.Combine(tempDir.FullName, "universities.json"), """
			{
			  "students": [{
			    "id": 1,
			    "name": "Student 1"
			  }]
			}
			""");

		var objectGraph = new MyObjectGraph();
		AssertJsonException(
			() => objectGraph.ReadFromJsonFiles(tempDir.FullName),
			"Invalid collection name \"students\" in file ");
	}

	private static void AssertJsonException(Action action, string message)
	{
		try
		{
			action();
		}
		catch (JsonException ex)
		{
			Assert.IsTrue(ex.Message.StartsWith(message));
			return;
		}
		catch (Exception ex)
		{
			Assert.Fail("Unexpected Exception was thrown. " + ex);
			return;
		}
		Assert.Fail("Expected JsonException was not thrown.");
	}
}
