using System.Text;
using System.Text.Json;
using Unclassified.ObjectData.Lys;

namespace Unclassified.ObjectData.UnitTests;

/// <summary>
/// Tests the camelCase names of serialized properties and enum values.
/// </summary>
[TestClass]
public class SerializedNamesShould
{
	private const string MeasurementJson =
		"""{"co2":1.5,"httpServer":"a","gas":"tvoc","gases":"co2,tvoc"}""";

	private const string MeasurementLys =
		"co2: 1.5\nhttpServer: \"a\"\ngas: \"tvoc\"\ngases: \"co2,tvoc\"\n";

	/// <summary>
	/// Checks that JSON names of properties and enum values with acronyms are written in camelCase.
	/// </summary>
	[TestMethod]
	public void WriteAcronymsInCamelCase()
	{
		var measurement = new Measurement
		{
			CO2 = 1.5,
			HTTPServer = "a",
			Gas = Gas.TVOC,
			Gases = Gases.CO2 | Gases.TVOC
		};
		using var stream = new MemoryStream();

		using (var writer = new Utf8JsonWriter(stream))
		{
			writer.WriteStartObject();
			((IJsonSerializableObject)measurement).Serialize(writer);
			writer.WriteEndObject();
		}
		string json = Encoding.UTF8.GetString(stream.ToArray());

		Assert.AreEqual(MeasurementJson, json);
	}

	/// <summary>
	/// Checks that JSON names of properties and enum values with acronyms are read in camelCase.
	/// </summary>
	[TestMethod]
	public void ReadAcronymsInCamelCase()
	{
		var measurement = new Measurement();
		var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(MeasurementJson));
		reader.Read();

		((IJsonSerializableObject)measurement).Deserialize(ref reader);

		Assert.AreEqual(1.5, measurement.CO2);
		Assert.AreEqual("a", measurement.HTTPServer);
		Assert.AreEqual(Gas.TVOC, measurement.Gas);
		Assert.AreEqual(Gases.CO2 | Gases.TVOC, measurement.Gases);
	}

	/// <summary>
	/// Checks that Lys names of properties and enum values with acronyms are written in camelCase.
	/// </summary>
	[TestMethod]
	public void WriteAcronymsInCamelCaseInLys()
	{
		var measurement = new Measurement
		{
			CO2 = 1.5,
			HTTPServer = "a",
			Gas = Gas.TVOC,
			Gases = Gases.CO2 | Gases.TVOC
		};
		using var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, new() { NewLine = "\n" });

		writer.StartObject();
		((ILysSerializableObject)measurement).Serialize(writer);
		writer.EndObjectOrList();
		string lys = Encoding.UTF8.GetString(stream.ToArray());

		Assert.AreEqual(MeasurementLys, lys);
	}

	/// <summary>
	/// Checks that Lys names of properties and enum values with acronyms are read in camelCase.
	/// </summary>
	[TestMethod]
	public void ReadAcronymsInCamelCaseInLys()
	{
		var measurement = new Measurement();
		var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(MeasurementLys), new LysReaderOptions());
		reader.Read();

		((ILysSerializableObject)measurement).Deserialize(ref reader);

		Assert.AreEqual(1.5, measurement.CO2);
		Assert.AreEqual("a", measurement.HTTPServer);
		Assert.AreEqual(Gas.TVOC, measurement.Gas);
		Assert.AreEqual(Gases.CO2 | Gases.TVOC, measurement.Gases);
	}
}
