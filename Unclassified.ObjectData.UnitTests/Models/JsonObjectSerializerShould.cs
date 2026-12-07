using System.Text;
using System.Text.Json.Nodes;
using Unclassified.ObjectData.Lys;

namespace Unclassified.ObjectData.UnitTests.Models;

/// <summary>
/// Shows how the test model's JsonObject serializer reads Lys data.
/// </summary>
[TestClass]
public class JsonObjectSerializerShould
{
	/// <summary>
	/// Checks that a Lys document with nested objects and lists is read into an equal JsonObject.
	/// </summary>
	[TestMethod]
	public void ReadNestedObjectsAndLists()
	{
		string source = """
			a:
			  - b: 1
			    c:
			      - d: 2
			        e: "x"
			f: yes
			""";
		var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), new());
		reader.Read();   // StartObject of the document
		JsonObject jsonObject = [];

		jsonObject.DeserializeObject(ref reader);

		Assert.AreEqual(
			"""{"a":[{"b":1,"c":[{"d":2,"e":"x"}]}],"f":true}""",
			jsonObject.ToJsonString());
	}
}
