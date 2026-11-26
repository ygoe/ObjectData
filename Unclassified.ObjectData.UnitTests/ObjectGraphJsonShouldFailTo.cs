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
			"Unexpected JSON token Number for derived object type, expecting String.",
			3, 13);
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
			"Type name \"abc\" for base class \"Student\" not recognised.",
			3, 13);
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
			"Unexpected JSON token StartArray for object, expecting StartObject.",
			1, 1);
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
			"Unexpected JSON token StartObject for ObjectCollection, expecting StartArray.",
			2, 19);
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
			"Unexpected JSON token Number for ObjectCollection item, expecting StartObject.",
			3, 5);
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
			"Unknown collection name \"something\".",
			5, 3);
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
			"Invalid collection name \"students\" in file ",
			2, 3);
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
			"Duplicate key 1 in collection \"universities\".",
			1, 33);
	}

	[TestMethod]
	public void ReadObjectAsTypeName()
	{
		string source = """{"students":[{"id":1,"type":{"a":1}}]}""";

		var objectGraph = new MyObjectGraph();
		AssertJsonException(
			() => objectGraph.ReadJson(Encoding.UTF8.GetBytes(source)),
			"Unexpected JSON token StartObject for derived object type, expecting String.",
			1, 29);
	}

	[TestMethod]
	[DataRow("""{"universities":[{"id":1,"field":"unknown"}]}""", "Invalid UniField value \"unknown\".", 34)]
	[DataRow("""{"universities":[{"id":1,"score":1.5}]}""", "Invalid Int32 value 1.5.", 34)]
	[DataRow(
		"""{"universities":[{"id":1,"score":3000000000}]}""",
		"Value 3000000000 is out of range for Int32.",
		34)]
	[DataRow("""{"universities":[{"id":1.5}]}""", "Invalid Int32 value 1.5.", 24)]
	[DataRow(
		"""{"universities":[{"id":1,"score":"x"}]}""",
		"Unexpected JSON token String for Score property, expecting Number.",
		34)]
	[DataRow("""{"students":[{"id":1,"externalIds":[1,-1.5]}]}""", "Invalid Int64 value -1.5.", 39)]
	[DataRow(
		"""{"students":[{"id":1,"type":"withBirthDate","birthDate":"2024-13-45"}]}""",
		"Invalid DateOnly value 2024-13-45.",
		57)]
	[DataRow(
		"""{"students":[{"id":1,"type":"withBirthDate","dateTime":"2024-13-45T00:00"}]}""",
		"Invalid DateTime value 2024-13-45T00:00.",
		56)]
	public void ReadInvalidPropertyValue(string source, string message, int bytePositionInLine)
	{
		var objectGraph = new MyObjectGraph();

		AssertJsonException(
			() => objectGraph.ReadJson(Encoding.UTF8.GetBytes(source)),
			message,
			1, bytePositionInLine);
	}

	private static void AssertJsonException(
		Action action,
		string message,
		int lineNumber,
		int bytePositionInLine)
	{
		try
		{
			action();
		}
		catch (JsonSerializationException ex)
		{
			Assert.StartsWith(message, ex.Message);
			Assert.EndsWith($" (line {lineNumber}, col {bytePositionInLine})", ex.Message);
			Assert.AreEqual(lineNumber, ex.LineNumber);
			Assert.AreEqual(bytePositionInLine, ex.BytePositionInLine);
			return;
		}
		catch (Exception ex)
		{
			Assert.Fail("Unexpected Exception was thrown. " + ex);
			return;
		}
		Assert.Fail("Expected JsonSerializationException was not thrown.");
	}
}
