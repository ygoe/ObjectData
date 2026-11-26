using System.Text;
using System.Text.Json;

namespace Unclassified.ObjectData.UnitTests;

/// <summary>
/// Shows how ObjectGraph rejects invalid JSON documents and files.
/// </summary>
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

	[TestMethod]
	public void ReadEmptySource()
	{
		var objectGraph = new MyObjectGraph();

		Assert.Throws<JsonException>(() => objectGraph.ReadJson([]));
	}

	[TestMethod]
	public void ReadDuplicateKey()
	{
		string source = """{"universities":[{"id":1},{"id":1}]}""";

		var objectGraph = new MyObjectGraph();
		AssertJsonException(
			() => objectGraph.ReadJson(Encoding.UTF8.GetBytes(source)),
			"Duplicate key 1 in collection \"universities\".");
	}

	[TestMethod]
	public void ReadObjectAsTypeName()
	{
		string source = """{"students":[{"id":1,"type":{"a":1}}]}""";

		var objectGraph = new MyObjectGraph();
		AssertJsonException(
			() => objectGraph.ReadJson(Encoding.UTF8.GetBytes(source)),
			"Unexpected JSON token StartObject for derived object type, expecting String.");
	}

	[TestMethod]
	[DataRow("""{"universities":[{"id":1,"field":"unknown"}]}""", "Invalid UniField value \"unknown\".")]
	[DataRow("""{"universities":[{"id":1,"score":1.5}]}""", "Invalid Int32 value 1.5.")]
	[DataRow("""{"universities":[{"id":1,"score":3000000000}]}""", "Value 3000000000 is out of range for Int32.")]
	[DataRow("""{"universities":[{"id":1.5}]}""", "Invalid Int32 value 1.5.")]
	[DataRow("""{"students":[{"id":1,"externalIds":[1,-1.5]}]}""", "Invalid Int64 value -1.5.")]
	[DataRow(
		"""{"students":[{"id":1,"type":"withBirthDate","birthDate":"2024-13-45"}]}""",
		"Invalid DateOnly value 2024-13-45.")]
	[DataRow(
		"""{"students":[{"id":1,"type":"withBirthDate","dateTime":"2024-13-45T00:00"}]}""",
		"Invalid DateTime value 2024-13-45T00:00.")]
	public void ReadInvalidPropertyValue(string source, string message)
	{
		var objectGraph = new MyObjectGraph();

		var exception = Assert.ThrowsExactly<JsonSerializationException>(
			() => objectGraph.ReadJson(Encoding.UTF8.GetBytes(source)));

		Assert.StartsWith(message, exception.Message);
	}

	private static void AssertJsonException(Action action, string message)
	{
		try
		{
			action();
		}
		catch (JsonException ex)
		{
			Assert.StartsWith(message, ex.Message);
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
