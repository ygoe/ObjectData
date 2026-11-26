namespace Unclassified.ObjectData.Lys;

/// <summary>
/// The options of a <see cref="Utf8LysWriter"/>.
/// </summary>
/// <remarks>
/// Create the options with <c>new()</c>, which sets the default values. The <c>default</c> value
/// of the struct has an indent size of 0 and no line break, and a writer cannot use it.
/// </remarks>
public struct LysWriterOptions
{
	/// <summary>
	/// Initializes the options with their default values.
	/// </summary>
	public LysWriterOptions()
	{
	}

	/// <summary>
	/// The character that indents nested levels, a space or a tab. The default is a space.
	/// </summary>
	public char IndentCharacter { get; set; } = ' ';

	/// <summary>
	/// The number of <see cref="IndentCharacter"/>s per nesting level. The default is 2.
	/// </summary>
	/// <remarks>
	/// <see cref="Utf8LysReader"/> accepts an indentation of up to 63 characters, which limits the
	/// nesting depth of a file that can be read back.
	/// </remarks>
	public int IndentSize { get; set; } = 2;

	/// <summary>
	/// The line break, <c>"\n"</c> or <c>"\r\n"</c>. The default is
	/// <see cref="Environment.NewLine"/>.
	/// </summary>
	/// <remarks>
	/// <see cref="Utf8LysReader"/> accepts no other line breaks.
	/// </remarks>
	public string NewLine { get; set; } = Environment.NewLine;

	/// <summary>
	/// The maximum number of nested objects and lists. The default is 24.
	/// </summary>
	/// <remarks>
	/// <see cref="Utf8LysReader"/> accepts no more than 24 levels.
	/// </remarks>
	public int MaxDepth { get; set; } = 24;

	/// <summary>
	/// Indicates whether <see cref="Utf8LysWriter.WriteStringValue"/> writes a string that contains
	/// a line break as raw string instead of as quoted string. The default is false.
	/// </summary>
	/// <remarks>
	/// Raw strings are easier to read and edit, but some values cannot be written as raw string,
	/// see <see cref="Utf8LysWriter.WriteRawStringValue"/>. They are still written as quoted
	/// string.
	/// </remarks>
	public bool WriteMultiLineAsRawString { get; set; }
}
