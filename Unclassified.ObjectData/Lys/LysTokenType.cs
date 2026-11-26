namespace Unclassified.ObjectData.Lys;

/// <summary>
/// Defines the types of the tokens that <see cref="Utf8LysReader"/> reads.
/// </summary>
public enum LysTokenType
{
	/// <summary>
	/// No token has been read yet.
	/// </summary>
	None,

	/// <summary>
	/// The token is a comment.
	/// </summary>
	/// <remarks>
	/// The reader doesn't return comments if <see cref="LysReaderOptions.SkipComments"/> is set.
	/// </remarks>
	Comment,

	/// <summary>
	/// The token represents the start of an object.
	/// </summary>
	StartObject,

	/// <summary>
	/// The token represents the start of a list.
	/// </summary>
	StartList,

	/// <summary>
	/// The token represents the end of an object or a list.
	/// </summary>
	/// <remarks>
	/// Lys marks the end of a level only by indentation, so there is one token type for both.
	/// </remarks>
	EndObjectOrList,

	/// <summary>
	/// The token is a property name in an object.
	/// </summary>
	PropertyName,

	/// <summary>
	/// The token is a quoted string value.
	/// </summary>
	StringValue,

	/// <summary>
	/// The token is a multi-line raw string value.
	/// </summary>
	RawStringValue,

	/// <summary>
	/// The token is a number value.
	/// </summary>
	NumberValue,

	/// <summary>
	/// The token is a boolean value.
	/// </summary>
	BooleanValue,

	/// <summary>
	/// The token is a date and time value without zone.
	/// </summary>
	DateTimeValue,

	/// <summary>
	/// The token is a date and time value with a zone, <c>Z</c> or an offset like <c>+02:00</c>.
	/// </summary>
	DateTimeOffsetValue,

	/// <summary>
	/// The token is a date value.
	/// </summary>
	DateValue,

	/// <summary>
	/// The token is a time value.
	/// </summary>
	TimeValue,

	/// <summary>
	/// The token is a null value.
	/// </summary>
	NullValue,
}
