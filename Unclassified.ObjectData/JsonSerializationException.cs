using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace Unclassified.ObjectData;

[ExcludeFromCodeCoverage(Justification = "Trivial code")]
public class JsonSerializationException : JsonException
{
	public JsonSerializationException()
	{
	}

	public JsonSerializationException(string message)
		: base(message)
	{
	}

	public JsonSerializationException(string message, long? lineNumber, long? bytePositionInLine)
		: base(message, null, lineNumber, bytePositionInLine)
	{
	}

	public JsonSerializationException(string message, Exception inner)
		: base(message, inner)
	{
	}

	public JsonSerializationException(string message, long? lineNumber, long? bytePositionInLine, Exception inner)
		: base(message, null, lineNumber, bytePositionInLine, inner)
	{
	}
}
