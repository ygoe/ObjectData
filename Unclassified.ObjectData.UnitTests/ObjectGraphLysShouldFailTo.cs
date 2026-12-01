using System.Text;
using Unclassified.ObjectData.Lys;

namespace Unclassified.ObjectData.UnitTests;

/// <summary>
/// Shows how ObjectGraph rejects invalid Lys documents and files.
/// </summary>
[TestClass]
public class ObjectGraphLysShouldFailTo
{
	[TestMethod]
	public void ReadInvalidTypeNameType()
	{
		string source = """
			students:
			  - type: 123
			""";

		var objectGraph = new MyObjectGraph();
		AssertLysException(
			() => objectGraph.ReadLys(Encoding.UTF8.GetBytes(source)),
			"Unexpected Lys token NumberValue for derived object type, expecting StringValue.",
			2, 11);
	}

	[TestMethod]
	public void ReadUnknownTypeName()
	{
		string source = """
			students:
			  - type: "abc"
			""";

		var objectGraph = new MyObjectGraph();
		AssertLysException(
			() => objectGraph.ReadLys(Encoding.UTF8.GetBytes(source)),
			"Type name \"abc\" for base class \"Student\" not recognised.",
			2, 11);
	}

	[TestMethod]
	[DataRow("    field: \"unknown\"", "Invalid UniField value \"unknown\".", 12)]
	[DataRow("    score: 1.5", "Invalid Int32 value 1.5.", 12)]
	[DataRow(
		"    score: \"x\"",
		"Unexpected Lys token StringValue for Score property, expecting NumberValue.",
		12)]
	[DataRow("    score: 3000000000", "Value 3000000000 is out of range for Int32.", 12)]
	[DataRow(
		"    score: |\n      raw",
		"Unexpected Lys token RawStringValue for Score property, expecting NumberValue.",
		12)]
	public void ReadInvalidPropertyValue(string propertyLine, string message, int bytePositionInLine)
	{
		string source = $"""
			universities:
			  - id: 1
			{propertyLine}
			    name: "Uni 1"
			""";

		var objectGraph = new MyObjectGraph();
		AssertLysSerializationException(
			() => objectGraph.ReadLys(Encoding.UTF8.GetBytes(source)),
			message,
			3, bytePositionInLine);
	}

	[TestMethod]
	[DataRow("1.5", "Invalid Int32 value 1.5.")]
	[DataRow("3000000000", "Value 3000000000 is out of range for Int32.")]
	public void ReadInvalidKey(string key, string message)
	{
		string source = $"""
			universities:
			  - id: {key}
			""";

		var objectGraph = new MyObjectGraph();
		AssertLysSerializationException(
			() => objectGraph.ReadLys(Encoding.UTF8.GetBytes(source)),
			message,
			2, 9);
	}

	[TestMethod]
	public void ReadDuplicateKey()
	{
		string source = """
			universities:
			  - id: 1
			  - id: 1
			""";

		var objectGraph = new MyObjectGraph();
		AssertLysException(
			() => objectGraph.ReadLys(Encoding.UTF8.GetBytes(source)),
			"Duplicate key 1 in collection \"universities\".",
			3, 9);
	}

	[TestMethod]
	public void ReadObjectAsTypeName()
	{
		string source = """
			students:
			  - id: 1
			    type:
			      a: 1
			""";

		var objectGraph = new MyObjectGraph();
		AssertLysException(
			() => objectGraph.ReadLys(Encoding.UTF8.GetBytes(source)),
			"Unexpected Lys token StartObject for derived object type, expecting StringValue.",
			4, 7);
	}

	[TestMethod]
	public void ReadRootList()
	{
		string source = """
			- 1
			- 2
			""";

		var objectGraph = new MyObjectGraph();
		AssertLysException(
			() => objectGraph.ReadLys(Encoding.UTF8.GetBytes(source)),
			"Unexpected Lys token StartList for object, expecting StartObject.",
			1, 1);
	}

	[TestMethod]
	public void ReadNonListCollection()
	{
		string source = """
			universities:
			  a: 1
			""";

		var objectGraph = new MyObjectGraph();
		AssertLysException(
			() => objectGraph.ReadLys(Encoding.UTF8.GetBytes(source)),
			"Unexpected Lys token StartObject for ObjectCollection, expecting StartList.",
			2, 3);
	}

	[TestMethod]
	public void ReadNonObjectCollectionItem()
	{
		string source = """
			universities:
			  - 1
			""";

		var objectGraph = new MyObjectGraph();
		AssertLysException(
			() => objectGraph.ReadLys(Encoding.UTF8.GetBytes(source)),
			"Unexpected Lys token NumberValue for ObjectCollection item, expecting StartObject.",
			2, 5);
	}

	[TestMethod]
	public void ReadUnknownCollection()
	{
		string source = """
			students:
			  - id: 1
			something:
			  - id: 1
			""";

		var objectGraph = new MyObjectGraph();
		AssertLysException(
			() => objectGraph.ReadLys(Encoding.UTF8.GetBytes(source)),
			"Unknown collection name \"something\".",
			3, 1);
	}

	[TestMethod]
	public void ReadWrongCollectionFromFiles()
	{
		using var tempDir = new TempDirectory();
		File.WriteAllText(Path.Combine(tempDir.FullName, "universities.lys"), """
			students:
			  - id: 1
			    name: "Student 1"
			""");

		var objectGraph = new MyObjectGraph();
		AssertLysException(
			() => objectGraph.ReadFromLysFiles(tempDir.FullName),
			"Invalid collection name \"students\" in file ",
			1, 1);
	}

	private static void AssertLysException(Action action, string message, int lineNumber, int bytePositionInLine)
	{
		var ex = Assert.ThrowsExactly<LysException>(action);
		Assert.StartsWith(message, ex.Message);
		Assert.AreEqual(lineNumber, ex.LineNumber);
		Assert.AreEqual(bytePositionInLine, ex.BytePositionInLine);
	}

	private static void AssertLysSerializationException(
		Action action,
		string message,
		int lineNumber,
		int bytePositionInLine)
	{
		var ex = Assert.ThrowsExactly<LysSerializationException>(action);
		Assert.StartsWith(message, ex.Message);
		Assert.AreEqual(lineNumber, ex.LineNumber);
		Assert.AreEqual(bytePositionInLine, ex.BytePositionInLine);
	}
}
