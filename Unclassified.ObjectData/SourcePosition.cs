namespace Unclassified.ObjectData;

/// <summary>
/// Converts an index in UTF-8 source text into the line and byte position that exceptions report.
/// </summary>
/// <remarks>
/// Both values start at 1, as text editors display them. The byte position counts bytes, not
/// characters, from the start of the line, after a UTF-8 BOM in the first line.
/// </remarks>
internal static class SourcePosition
{
	/// <summary>
	/// Returns the line number and byte position in the line of <paramref name="index"/>.
	/// </summary>
	public static (int LineNumber, int BytePositionInLine) FromIndex(
		ReadOnlySpan<byte> source,
		int index)
	{
		ReadOnlySpan<byte> beforeIndex = source[..index];
		int lineStart = beforeIndex.LastIndexOf((byte)'\n') + 1;
		if (lineStart == 0 && source.StartsWith("\uFEFF"u8))   // UTF-8 BOM
			lineStart = 3;
		return (beforeIndex.Count((byte)'\n') + 1, index - lineStart + 1);
	}
}
