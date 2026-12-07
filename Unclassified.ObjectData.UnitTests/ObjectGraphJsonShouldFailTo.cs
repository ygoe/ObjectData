using System.Text;
using System.Text.Json;

namespace Unclassified.ObjectData.UnitTests;

/// <summary>
/// Shows how ObjectGraph rejects invalid JSON documents and files.
/// </summary>
[TestClass]
public class ObjectGraphJsonShouldFailTo
{
	/// <summary>
	/// Checks that a type name that is not a string throws a JsonSerializationException at the type
	/// name's value.
	/// </summary>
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

	/// <summary>
	/// Checks that a type name without a derived type throws a JsonSerializationException at the
	/// type name's value.
	/// </summary>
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

	/// <summary>
	/// Checks that a document that is a list instead of an object throws a
	/// JsonSerializationException at its start.
	/// </summary>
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

	/// <summary>
	/// Checks that a collection that is an object instead of a list throws a
	/// JsonSerializationException at the object.
	/// </summary>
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

	/// <summary>
	/// Checks that a collection item that is not an object throws a JsonSerializationException at
	/// the item.
	/// </summary>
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

	/// <summary>
	/// Checks that a collection name that the graph does not have throws a
	/// JsonSerializationException at the name.
	/// </summary>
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

	/// <summary>
	/// Checks that a collection file that contains another collection throws a
	/// JsonSerializationException at the collection name.
	/// </summary>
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

	/// <summary>
	/// Checks that an empty source throws a JsonException.
	/// </summary>
	[TestMethod]
	public void ReadEmptySource()
	{
		var objectGraph = new MyObjectGraph();

		// Utf8JsonReader throws an internal type derived from JsonException and documents only the base type
		Assert.Throws<JsonException>(() => objectGraph.ReadJson([]));
	}

	/// <summary>
	/// Checks that a second item with the same key throws a JsonSerializationException at that
	/// item's key.
	/// </summary>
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

	/// <summary>
	/// Checks that a type name that is an object throws a JsonSerializationException at the object.
	/// </summary>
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

	/// <summary>
	/// Checks that an invalid, out-of-range or wrongly typed property value throws a
	/// JsonSerializationException with the position of the value.
	/// </summary>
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
		var ex = Assert.ThrowsExactly<JsonSerializationException>(action);
		Assert.StartsWith(message, ex.Message);
		Assert.EndsWith($" (line {lineNumber}, col {bytePositionInLine})", ex.Message);
		Assert.AreEqual(lineNumber, ex.LineNumber);
		Assert.AreEqual(bytePositionInLine, ex.BytePositionInLine);
	}
}
