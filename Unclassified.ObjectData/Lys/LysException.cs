namespace Unclassified.ObjectData.Lys;

[Serializable]
public class LysException : Exception
{
	public LysException()
	{
	}

	public LysException(string message)
		: base(message)
	{
	}

	public LysException(string message, int? lineNumber, int? bytePositionInLine)
		: base($"{message} (line {lineNumber}, col {bytePositionInLine})")
	{
		LineNumber = lineNumber;
		BytePositionInLine = bytePositionInLine;
	}

	public LysException(string message, Exception inner)
		: base(message, inner)
	{
	}

	public LysException(string message, int? lineNumber, int? bytePositionInLine, Exception inner)
		: base($"{message} (line {lineNumber}, col {bytePositionInLine})", inner)
	{
		LineNumber = lineNumber;
		BytePositionInLine = bytePositionInLine;
	}

	/// <summary>
	/// The number of lines read so far before the exception, starting at 1.
	/// </summary>
	public int? LineNumber { get; internal set; }

	/// <summary>
	/// The number of bytes read within the current line before the exception, starting at 1.
	/// </summary>
	public int? BytePositionInLine { get; internal set; }
}
