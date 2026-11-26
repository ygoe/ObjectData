namespace Unclassified.ObjectData.Lys;

/// <summary>
/// The options of a <see cref="Utf8LysReader"/>.
/// </summary>
public struct LysReaderOptions
{
	/// <summary>
	/// Initializes the options with their default values.
	/// </summary>
	public LysReaderOptions()
	{
	}

	/// <summary>
	/// Indicates whether the reader skips comments instead of returning them as
	/// <see cref="LysTokenType.Comment"/> tokens.
	/// </summary>
	public bool SkipComments { get; set; }
}
