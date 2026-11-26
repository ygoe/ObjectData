using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace Unclassified.ObjectData;

/// <summary>
/// The exception that ObjectData throws for invalid JSON data.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Utf8JsonReader"/> knows only the index of a token in the source, not its line. So
/// the code that reads a token throws with <see cref="SourceIndex"/>, and
/// <see cref="ObjectGraph.ReadJson(ReadOnlySpan{byte})"/>, which has the source, converts it into
/// <see cref="JsonException.LineNumber"/> and <see cref="JsonException.BytePositionInLine"/>.
/// </para>
/// <para>
/// Unlike in other <see cref="JsonException"/>s, both start at 1, like the positions of
/// LysException and of text editors, and the message ends with them.
/// </para>
/// <para>
/// Errors in the JSON syntax are reported by <see cref="Utf8JsonReader"/> with a plain
/// <see cref="JsonException"/>, whose positions start at 0, so catch <see cref="JsonException"/>
/// to handle all errors in JSON data.
/// </para>
/// </remarks>
[ExcludeFromCodeCoverage(Justification = "Trivial code")]
public class JsonSerializationException : JsonException
{
	/// <summary>
	/// Initializes an exception without message and position.
	/// </summary>
	public JsonSerializationException()
	{
	}

	/// <summary>
	/// Initializes an exception without position.
	/// </summary>
	public JsonSerializationException(string message)
		: base(message)
	{
	}

	/// <summary>
	/// Initializes an exception without position, caused by <paramref name="inner"/>.
	/// </summary>
	public JsonSerializationException(string message, Exception inner)
		: base(message, inner)
	{
	}

	/// <summary>
	/// Initializes an exception at the token that starts at <paramref name="sourceIndex"/>.
	/// </summary>
	public JsonSerializationException(string message, long sourceIndex)
		: base(message)
	{
		SourceIndex = sourceIndex;
	}

	/// <summary>
	/// Initializes an exception at the token that starts at <paramref name="sourceIndex"/>.
	/// </summary>
	public JsonSerializationException(string message, long sourceIndex, Exception inner)
		: base(message, inner)
	{
		SourceIndex = sourceIndex;
	}

	private JsonSerializationException(
		string message,
		int lineNumber,
		int bytePositionInLine,
		Exception inner)
		: base(
			$"{message} (line {lineNumber}, col {bytePositionInLine})",
			null,
			lineNumber,
			bytePositionInLine,
			inner)
	{
	}

	/// <summary>
	/// The index in the source of the token that the exception is about, until it is converted
	/// into a line and byte position.
	/// </summary>
	public long? SourceIndex { get; }

	/// <summary>
	/// Creates an exception with the line and byte position of <see cref="SourceIndex"/>, with
	/// this exception as inner exception.
	/// </summary>
	internal JsonSerializationException WithPosition(ReadOnlySpan<byte> source)
	{
		int index = (int)SourceIndex!.Value;
		var (lineNumber, bytePositionInLine) = SourcePosition.FromIndex(source, index);
		return new JsonSerializationException(Message, lineNumber, bytePositionInLine, this);
	}
}
