using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Unclassified.ObjectData.Lys;

namespace Unclassified.ObjectData.UnitTests.Models;

[TestClass]
public class JsonObjectSerializerShould
{
	[TestMethod]
	public void ReadData()
	{
		string lysFile =
"""
- a:
    - b: 1
      c:
        - d: 2
          e: 3
""";

		var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(lysFile), new());
		JsonObject jsonObject = [];
		JsonObjectSerializer.DeserializeObject(jsonObject, ref reader);

		string json = jsonObject.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
	}
}
