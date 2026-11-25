using System.Diagnostics.CodeAnalysis;
using Unclassified.ObjectData.Lys;

namespace Unclassified.ObjectData;

[ExcludeFromCodeCoverage(Justification = "Trivial code")]
public class LysSerializationException : LysException
{
	public LysSerializationException()
	{
	}

	public LysSerializationException(string message)
		: base(message)
	{
	}

	public LysSerializationException(string message, int? lineNumber, int? bytePositionInLine)
		: base(message, lineNumber, bytePositionInLine)
	{
	}

	public LysSerializationException(string message, Exception inner)
		: base(message, inner)
	{
	}

	public LysSerializationException(string message, int? lineNumber, int? bytePositionInLine, Exception inner)
		: base(message, lineNumber, bytePositionInLine, inner)
	{
	}
}
