using System.Text;
using Unclassified.ObjectData.Lys;

namespace Unclassified.ObjectData.UnitTests;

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
			2, 14);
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
			2, 5);
	}

	[TestMethod]
	[DataRow("    field: \"unknown\"", "Invalid UniField value \"unknown\".", 12)]
	[DataRow("    score: 1.5", "Invalid Int32 value 1.5.", 12)]
	[DataRow("    score: 3000000000", "Value 3000000000 is out of range for Int32.", 12)]
	public void ReadInvalidPropertyValue(string propertyLine, string message, int bytePositionInLine)
	{
		string source = $"""
			universities:
			  - id: 1
			{propertyLine}
			    name: "Uni 1"
			""";

		var objectGraph = new MyObjectGraph();
		AssertLysException(
			() => objectGraph.ReadLys(Encoding.UTF8.GetBytes(source)),
			message,
			3, bytePositionInLine);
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
			1, 3);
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
			2, 1);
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
			2, 6);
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
			4, 1);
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
			2, 1);
	}

	private static void AssertLysException(Action action, string message, int lineNumber, int bytePositionInLine)
	{
		try
		{
			action();
		}
		catch (LysException ex)
		{
			Assert.IsTrue(ex.Message.StartsWith(message));
			Assert.AreEqual(lineNumber, ex.LineNumber);
			Assert.AreEqual(bytePositionInLine, ex.BytePositionInLine);
			return;
		}
		catch (Exception ex)
		{
			Assert.Fail("Unexpected Exception was thrown. " + ex);
			return;
		}
		Assert.Fail("Expected LysException was not thrown.");
	}
}
