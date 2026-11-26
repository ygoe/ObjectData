using System.Text;

namespace Unclassified.ObjectData.UnitTests.TestSupport;

/// <summary>
/// Writes and reads the shared test model as a single Lys or JSON document.
/// </summary>
/// <remarks>
/// The format names "Lys" and "Json" are the values of the DataRows that run a test for both
/// formats.
/// </remarks>
internal static class GraphRoundTrip
{
	/// <summary>
	/// Writes the graph and reads the result into a new graph.
	/// </summary>
	public static MyObjectGraph Copy(MyObjectGraph objectGraph, string format) =>
		Read(Write(objectGraph, format), format);

	/// <summary>
	/// Writes the graph as a single document in the format.
	/// </summary>
	public static string Write(MyObjectGraph objectGraph, string format)
	{
		var stream = new MemoryStream();
		switch (format)
		{
			case "Lys":
				objectGraph.WriteLys(stream);
				break;
			case "Json":
				objectGraph.WriteJson(stream);
				break;
			default:
				throw new ArgumentOutOfRangeException(nameof(format), format, "Unknown format.");
		}
		return Encoding.UTF8.GetString(stream.ToArray());
	}

	/// <summary>
	/// Reads a single document in the format into a new graph.
	/// </summary>
	public static MyObjectGraph Read(string text, string format)
	{
		var objectGraph = new MyObjectGraph();
		byte[] source = Encoding.UTF8.GetBytes(text);
		switch (format)
		{
			case "Lys":
				objectGraph.ReadLys(source);
				break;
			case "Json":
				objectGraph.ReadJson(source);
				break;
			default:
				throw new ArgumentOutOfRangeException(nameof(format), format, "Unknown format.");
		}
		return objectGraph;
	}

	/// <summary>
	/// Writes the graph to one file per collection in the format.
	/// </summary>
	public static void WriteToFiles(MyObjectGraph objectGraph, string directoryPath, string format)
	{
		if (format == "Lys")
			objectGraph.WriteToLysFiles(directoryPath);
		else
			objectGraph.WriteToJsonFiles(directoryPath);
	}

	/// <summary>
	/// Reads the files of all collections in the format into a new graph.
	/// </summary>
	public static MyObjectGraph ReadFromFiles(string directoryPath, string format)
	{
		var objectGraph = new MyObjectGraph();
		if (format == "Lys")
			objectGraph.ReadFromLysFiles(directoryPath);
		else
			objectGraph.ReadFromJsonFiles(directoryPath);
		return objectGraph;
	}
}
