namespace Unclassified.ObjectData.Lys;

/// <summary>
/// The exception that is thrown for invalid Lys data.
/// </summary>
/// <remarks>
/// <see cref="Utf8LysReader"/> throws it for invalid syntax and values, and
/// <see cref="ObjectGraph.ReadLys"/> for data that doesn't match the object graph. The generated
/// serialization code throws the derived <see cref="LysSerializationException"/>.
/// </remarks>
[Serializable]
public class LysException : Exception
{
	/// <summary>
	/// Initializes an exception without message and position.
	/// </summary>
	public LysException()
	{
	}

	/// <summary>
	/// Initializes an exception without position.
	/// </summary>
	public LysException(string message)
		: base(message)
	{
	}

	/// <summary>
	/// Initializes an exception at a position in the Lys source.
	/// </summary>
	/// <remarks>
	/// The position is appended to <paramref name="message"/> as <c>(line X, col Y)</c>.
	/// </remarks>
	/// <param name="message">The description of the error, ending with a period.</param>
	/// <param name="lineNumber">The line of the error, starting at 1.</param>
	/// <param name="bytePositionInLine">The byte position of the error in its line, starting at 1.</param>
	public LysException(string message, int? lineNumber, int? bytePositionInLine)
		: base($"{message} (line {lineNumber}, col {bytePositionInLine})")
	{
		LineNumber = lineNumber;
		BytePositionInLine = bytePositionInLine;
	}

	/// <summary>
	/// Initializes an exception without position, caused by <paramref name="inner"/>.
	/// </summary>
	public LysException(string message, Exception inner)
		: base(message, inner)
	{
	}

	/// <summary>
	/// Initializes an exception at a position in the Lys source, caused by
	/// <paramref name="inner"/>.
	/// </summary>
	/// <remarks>
	/// The position is appended to <paramref name="message"/> as <c>(line X, col Y)</c>.
	/// </remarks>
	/// <param name="message">The description of the error, ending with a period.</param>
	/// <param name="lineNumber">The line of the error, starting at 1.</param>
	/// <param name="bytePositionInLine">The byte position of the error in its line, starting at 1.</param>
	/// <param name="inner">The exception that caused this exception.</param>
	public LysException(string message, int? lineNumber, int? bytePositionInLine, Exception inner)
		: base($"{message} (line {lineNumber}, col {bytePositionInLine})", inner)
	{
		LineNumber = lineNumber;
		BytePositionInLine = bytePositionInLine;
	}

	/// <summary>
	/// The number of the line that the error is in, starting at 1; or null if the position is
	/// unknown.
	/// </summary>
	/// <remarks>
	/// For an error about a token, this is the line that the token starts in.
	/// </remarks>
	public int? LineNumber { get; internal set; }

	/// <summary>
	/// The byte position of the error in its line, starting at 1; or null if the position is
	/// unknown.
	/// </summary>
	/// <remarks>
	/// For an error about a token, this is the position where the token starts. It counts bytes of
	/// the UTF-8 source, not characters, so it is past the column that an editor displays if the
	/// line has non-ASCII characters before it.
	/// </remarks>
	public int? BytePositionInLine { get; internal set; }
}
