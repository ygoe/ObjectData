using System.Diagnostics.CodeAnalysis;
using Unclassified.ObjectData.Lys;

namespace Unclassified.ObjectData;

/// <summary>
/// The exception that the generated serialization code throws for Lys data that doesn't match the
/// class, such as a value of the wrong type or one that cannot be converted.
/// </summary>
/// <remarks>
/// Errors in the Lys syntax and in the structure of the object graph throw the base class
/// <see cref="LysException"/>, so catching that handles all errors in Lys data.
/// </remarks>
[ExcludeFromCodeCoverage(Justification = "Trivial code")]
public class LysSerializationException : LysException
{
	/// <summary>
	/// Initializes an exception without message and position.
	/// </summary>
	public LysSerializationException()
	{
	}

	/// <summary>
	/// Initializes an exception without position.
	/// </summary>
	public LysSerializationException(string message)
		: base(message)
	{
	}

	/// <inheritdoc cref="LysException(string, int?, int?)"/>
	public LysSerializationException(string message, int? lineNumber, int? bytePositionInLine)
		: base(message, lineNumber, bytePositionInLine)
	{
	}

	/// <summary>
	/// Initializes an exception without position, caused by <paramref name="inner"/>.
	/// </summary>
	public LysSerializationException(string message, Exception inner)
		: base(message, inner)
	{
	}

	/// <inheritdoc cref="LysException(string, int?, int?, Exception)"/>
	public LysSerializationException(string message, int? lineNumber, int? bytePositionInLine, Exception inner)
		: base(message, lineNumber, bytePositionInLine, inner)
	{
	}

	/// <summary>
	/// Initializes an exception with the message and position of <paramref name="inner"/>, for a
	/// value that <see cref="Utf8LysReader"/> cannot convert.
	/// </summary>
	public LysSerializationException(LysException inner)
		: base(inner.Message, inner)
	{
		LineNumber = inner.LineNumber;
		BytePositionInLine = inner.BytePositionInLine;
	}
}
