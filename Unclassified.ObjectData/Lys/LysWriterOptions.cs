namespace Unclassified.ObjectData.Lys;

public struct LysWriterOptions
{
	public LysWriterOptions()
	{
	}

	public char IndentCharacter { get; set; } = ' ';

	public int IndentSize { get; set; } = 2;

	public string NewLine { get; set; } = Environment.NewLine;

	public int MaxDepth { get; set; } = 24;

	public bool WriteMultiLineAsRawString { get; set; }
}
