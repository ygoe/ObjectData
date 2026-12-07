using System.Globalization;
using System.Text;
using Unclassified.ObjectData.Lys;

namespace Unclassified.ObjectData.UnitTests.Lys;

/// <summary>
/// Shows the tokens and values that Utf8LysReader reads from Lys text.
/// </summary>
[TestClass]
public class Utf8LysReaderShould
{
	/// <summary>
	/// Checks that the reader reports its options, depth, line, position in line and bytes consumed
	/// before and after each token.
	/// </summary>
	[TestMethod]
	public void GetStatus()
	{
		string source = ToCrLf("""
			a: 1
			b: 2
			""");

		var options = GetReaderOptions();
		var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), options);

		Assert.AreEqual(options, reader.Options);

		Assert.AreEqual(0, reader.CurrentDepth);
		Assert.AreEqual(1, reader.LineNumber);
		Assert.AreEqual(1, reader.BytePositionInLine);
		Assert.AreEqual(0, reader.BytesConsumed);

		reader.Read();
		Assert.AreEqual(LysTokenType.StartObject, reader.TokenType);
		Assert.AreEqual(1, reader.CurrentDepth);
		Assert.AreEqual(1, reader.LineNumber);
		Assert.AreEqual(1, reader.BytePositionInLine);
		Assert.AreEqual(0, reader.BytesConsumed);

		reader.Read();
		Assert.AreEqual(LysTokenType.PropertyName, reader.TokenType);
		Assert.AreEqual(1, reader.CurrentDepth);
		Assert.AreEqual(1, reader.LineNumber);
		Assert.AreEqual(4, reader.BytePositionInLine);
		Assert.AreEqual(3, reader.BytesConsumed);

		reader.Read();
		Assert.AreEqual(LysTokenType.NumberValue, reader.TokenType);
		Assert.AreEqual(1, reader.CurrentDepth);
		Assert.AreEqual(2, reader.LineNumber);
		Assert.AreEqual(1, reader.BytePositionInLine);
		Assert.AreEqual(6, reader.BytesConsumed);
	}

	/// <summary>
	/// Checks that a UTF-8 byte order mark at the start of the source is skipped.
	/// </summary>
	[TestMethod]
	public void ReadByteOrderMark()
	{
		string source = "\ufeff#comment";
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 0, LysTokenType.Comment, "comment"),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that comments on their own lines, also indented ones, are read as comment tokens
	/// without the hash.
	/// </summary>
	[TestMethod]
	public void ReadComments()
	{
		string source = ToCrLf("""
			# This is a comment.
			  # This is another comment.
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(2, 0, LysTokenType.Comment, " This is a comment."),
			(2, 0, LysTokenType.Comment, " This is another comment."),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that spaces and tabs between a property name and its colon are not part of the name.
	/// </summary>
	[TestMethod]
	public void ReadPropertyNameWithTrailingSpace()
	{
		string source = ToCrLf("""
			a b 	: 1
			list :
			  - id : 2
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(1, 1, LysTokenType.PropertyName, "a b"),
			(2, 1, LysTokenType.NumberValue, "1"),
			(3, 1, LysTokenType.PropertyName, "list"),
			(3, 2, LysTokenType.StartList, null),
			(3, 3, LysTokenType.StartObject, null),
			(3, 3, LysTokenType.PropertyName, "id"),
			(3, 3, LysTokenType.NumberValue, "2"),
			(3, 2, LysTokenType.EndObjectOrList, null),
			(3, 1, LysTokenType.EndObjectOrList, null),
			(3, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that a quoted string value is read without its quotes.
	/// </summary>
	[TestMethod]
	public void ReadQuotedString()
	{
		string source = ToCrLf("""
			key: "Sample string"
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(1, 1, LysTokenType.PropertyName, "key"),
			(1, 1, LysTokenType.StringValue, "Sample string"),
			(1, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that a hash inside a quoted string is part of the string and does not start a
	/// comment.
	/// </summary>
	[TestMethod]
	public void ReadQuotedStringWithHash()
	{
		string source = ToCrLf("""
			key: "This is # not a comment"
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(1, 1, LysTokenType.PropertyName, "key"),
			(1, 1, LysTokenType.StringValue, "This is # not a comment"),
			(1, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that escape sequences in a quoted string are read as the characters they stand for.
	/// </summary>
	[TestMethod]
	public void ReadQuotedEscapedString()
	{
		string source = ToCrLf("""
			key: "Sample \"string\" \\\t\r\n."
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(1, 1, LysTokenType.PropertyName, "key"),
			(1, 1, LysTokenType.StringValue, "Sample \"string\" \\\t\r\n."),
			(1, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that a quoted string with an escape sequence that is longer than 400 characters is
	/// read completely.
	/// </summary>
	[TestMethod]
	public void ReadQuotedEscapedStringLong()
	{
		string source = "key: \"\\\\" +
			"---------1---------2---------3---------4---------5---------6---------7---------8" +
			"---------1---------2---------3---------4---------5---------6---------7---------8" +
			"---------1---------2---------3---------4---------5---------6---------7---------8" +
			"---------1---------2---------3---------4---------5---------6---------7---------8" +
			"---------1---------2---------3---------4---------5---------6---------7---------8\"";
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(1, 1, LysTokenType.PropertyName, "key"),
			(1, 1, LysTokenType.StringValue, "\\" +
			"---------1---------2---------3---------4---------5---------6---------7---------8" +
			"---------1---------2---------3---------4---------5---------6---------7---------8" +
			"---------1---------2---------3---------4---------5---------6---------7---------8" +
			"---------1---------2---------3---------4---------5---------6---------7---------8" +
			"---------1---------2---------3---------4---------5---------6---------7---------8"),
			(1, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that a raw string is read as its lines without their common indentation.
	/// </summary>
	[TestMethod]
	public void ReadRawStringNoIndent()
	{
		string source = ToCrLf("""
			key: |
			  Line 1
			  Line 2
			  Line 3
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(1, 1, LysTokenType.PropertyName, "key"),
			(4, 1, LysTokenType.RawStringValue, "Line 1\r\nLine 2\r\nLine 3"),
			(4, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that a raw string keeps the extra indentation of a middle line and the LF line breaks
	/// of the source.
	/// </summary>
	[TestMethod]
	public void ReadRawStringIndentMiddle()
	{
		string source = ToLf("""
			key: |
			  Line 1
			   Line 2
			  Line 3
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(1, 1, LysTokenType.PropertyName, "key"),
			(4, 1, LysTokenType.RawStringValue, "Line 1\n Line 2\nLine 3"),
			(4, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that a raw string keeps the extra indentation of its first lines relative to the
	/// least indented line.
	/// </summary>
	[TestMethod]
	public void ReadRawStringIndentFirst()
	{
		string source = ToCrLf("""
			key: |
			    Line 1
			   Line 2
			  Line 3
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(1, 1, LysTokenType.PropertyName, "key"),
			(4, 1, LysTokenType.RawStringValue, "  Line 1\r\n Line 2\r\nLine 3"),
			(4, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that a raw string with several lines of 80 characters is read completely.
	/// </summary>
	[TestMethod]
	public void ReadRawStringLong()
	{
		string source = ToCrLf("""
			key: |
			  ---------1---------2---------3---------4---------5---------6---------7---------8
			  ---------1---------2---------3---------4---------5---------6---------7---------8
			  ---------1---------2---------3---------4---------5---------6---------7---------8
			  ---------1---------2---------3---------4---------5---------6---------7---------8
			  ---------1---------2---------3---------4---------5---------6---------7---------8
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(1, 1, LysTokenType.PropertyName, "key"),
			(6, 1, LysTokenType.RawStringValue, ToCrLf("""
				---------1---------2---------3---------4---------5---------6---------7---------8
				---------1---------2---------3---------4---------5---------6---------7---------8
				---------1---------2---------3---------4---------5---------6---------7---------8
				---------1---------2---------3---------4---------5---------6---------7---------8
				---------1---------2---------3---------4---------5---------6---------7---------8
				""")),
			(6, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that an empty first line of a raw string is kept as a leading line break.
	/// </summary>
	[TestMethod]
	public void ReadRawStringWithEmptyLine()
	{
		string source = ToCrLf("""
			key: |

			   Line 1
			  Line 2
			  Line 3
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(1, 1, LysTokenType.PropertyName, "key"),
			(5, 1, LysTokenType.RawStringValue, "\r\n Line 1\r\nLine 2\r\nLine 3"),
			(5, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that an empty line in the middle of a raw string is kept.
	/// </summary>
	[TestMethod]
	public void ReadRawStringWithEmptyLineInMiddle()
	{
		string source = ToCrLf("""
			key: |
			  Line 1

			  Line 2
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(1, 1, LysTokenType.PropertyName, "key"),
			(4, 1, LysTokenType.RawStringValue, "Line 1\r\n\r\nLine 2"),
			(4, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that a line break at the end of the source is not part of a raw string.
	/// </summary>
	[TestMethod]
	public void ReadRawStringWithTrailingNewLine()
	{
		string source = ToCrLf("""
			key: |
			  Line 1
			  Line 2
			  Line 3
			""" + "\n");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(1, 1, LysTokenType.PropertyName, "key"),
			(5, 1, LysTokenType.RawStringValue, "Line 1\r\nLine 2\r\nLine 3"),
			(5, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that a line break and a space at the end of the source are not part of a nested raw
	/// string.
	/// </summary>
	[TestMethod]
	public void ReadRawStringWithTrailingNewLineAndSpace()
	{
		string source = ToCrLf("""
			a:
			  key: |
			    Line 1
			    Line 2
			    Line 3
			""" + "\n ");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(2, 1, LysTokenType.PropertyName, "a"),
			(2, 2, LysTokenType.StartObject, null),
			(2, 2, LysTokenType.PropertyName, "key"),
			(6, 2, LysTokenType.RawStringValue, "Line 1\r\nLine 2\r\nLine 3"),
			(6, 1, LysTokenType.EndObjectOrList, null),
			(6, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that a raw string ends at the next line with less indentation, which is read as the
	/// next property.
	/// </summary>
	[TestMethod]
	public void ReadRawStringWithFollowingContent()
	{
		string source = ToCrLf("""
			key: |
			  Line 1
			  Line 2
			  Line 3
			key2: 2
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(1, 1, LysTokenType.PropertyName, "key"),
			(5, 1, LysTokenType.RawStringValue, "Line 1\r\nLine 2\r\nLine 3"),
			(5, 1, LysTokenType.PropertyName, "key2"),
			(5, 1, LysTokenType.NumberValue, "2"),
			(5, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that empty lines between a raw string and the next property are not part of the raw
	/// string.
	/// </summary>
	[TestMethod]
	public void ReadRawStringWithTrailingEmptyLinesAndFollowingContent()
	{
		string source = ToCrLf("""
			key: |
			  Line 1


			key2: 2
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(1, 1, LysTokenType.PropertyName, "key"),
			(5, 1, LysTokenType.RawStringValue, "Line 1"),
			(5, 1, LysTokenType.PropertyName, "key2"),
			(5, 1, LysTokenType.NumberValue, "2"),
			(5, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that a comment after the pipe that starts a raw string is read before the raw string.
	/// </summary>
	[TestMethod]
	public void ReadRawStringWithComment()
	{
		string source = ToCrLf("""
			key: | #Comment
			  Line 1
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(1, 1, LysTokenType.PropertyName, "key"),
			(2, 1, LysTokenType.Comment, "Comment"),
			(2, 1, LysTokenType.RawStringValue, "Line 1"),
			(2, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that an empty first line of a raw string is kept, with or without a comment after the
	/// pipe.
	/// </summary>
	[TestMethod]
	[DataRow("key: |")]
	[DataRow("key: | # comment")]
	public void KeepEmptyLinesAtRawStringStart(string firstLine)
	{
		string source = firstLine + "\n\n   Line 1\n  Line 2";
		var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), new() { SkipComments = true });
		while (reader.Read() && reader.TokenType != LysTokenType.RawStringValue)
		{
		}

		Assert.AreEqual(LysTokenType.RawStringValue, reader.TokenType);
		Assert.AreEqual("\n Line 1\nLine 2", reader.GetString());
	}

	/// <summary>
	/// Checks that a pipe at the end of the source, also with trailing spaces or a comment, is read
	/// as an empty raw string.
	/// </summary>
	[TestMethod]
	[DataRow("key: |\n")]
	[DataRow("key: |")]
	[DataRow("key: |  ")]
	[DataRow("key: | # comment\n")]
	[DataRow("key: | # comment")]
	public void ReadEmptyRawStringAtEnd(string source)
	{
		var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), new() { SkipComments = true });
		var tokens = new List<(LysTokenType TokenType, string? Value)>();

		while (reader.Read())
		{
			tokens.Add((
				reader.TokenType,
				reader.TokenType == LysTokenType.RawStringValue ? reader.GetString() : null));
		}

		Assert.AreSequenceEqual(
			[
				(LysTokenType.StartObject, null),
				(LysTokenType.PropertyName, null),
				(LysTokenType.RawStringValue, ""),
				(LysTokenType.EndObjectOrList, null),
			],
			tokens);
	}

	/// <summary>
	/// Checks that a raw string is read as a list item, followed by another item.
	/// </summary>
	[TestMethod]
	public void ReadRawStringAsListItem()
	{
		string source = ToCrLf("""
			- |
			  Line 1
			  Line 2
			- 2
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartList, null),
			(4, 1, LysTokenType.RawStringValue, "Line 1\r\nLine 2"),
			(4, 1, LysTokenType.NumberValue, "2"),
			(4, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that positive and negative integers are read as number tokens.
	/// </summary>
	[TestMethod]
	public void ReadInteger()
	{
		string source = ToCrLf("""
			a: 12345
			b: -2
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(1, 1, LysTokenType.PropertyName, "a"),
			(2, 1, LysTokenType.NumberValue, "12345"),
			(2, 1, LysTokenType.PropertyName, "b"),
			(2, 1, LysTokenType.NumberValue, "-2"),
			(2, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that a number with a fraction is read as a number token.
	/// </summary>
	[TestMethod]
	public void ReadDouble()
	{
		string source = ToCrLf("""
			key: 123.45
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(1, 1, LysTokenType.PropertyName, "key"),
			(1, 1, LysTokenType.NumberValue, "123.45"),
			(1, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that a date with a time is read as a DateTime token.
	/// </summary>
	[TestMethod]
	public void ReadDateTime()
	{
		string source = ToCrLf("""
			key: 2024-06-30T12:34:56.123456
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(1, 1, LysTokenType.PropertyName, "key"),
			(1, 1, LysTokenType.DateTimeValue, "2024-06-30T12:34:56.123456"),
			(1, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that a DateTime token is followed by the next property with CRLF or LF line breaks.
	/// </summary>
	[TestMethod]
	[DataRow("\r\n")]
	[DataRow("\n")]
	public void ReadDateTimeFollowedByLineBreak(string lineBreak)
	{
		string source = ToLf("""
			key: 2024-06-30T12:34:56.123456
			unused: null
			""").Replace("\n", lineBreak);
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(1, 1, LysTokenType.PropertyName, "key"),
			(2, 1, LysTokenType.DateTimeValue, "2024-06-30T12:34:56.123456"),
			(2, 1, LysTokenType.PropertyName, "unused"),
			(2, 1, LysTokenType.NullValue, null),
			(2, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that a date-time with a positive, negative or Z offset is read as a DateTimeOffset
	/// token, with any precision of the time.
	/// </summary>
	[TestMethod]
	public void ReadDateTimeWithOffset()
	{
		string source = ToCrLf("""
			key1p: 2024-06-30T12:34:56.123+05:15
			key1n: 2024-06-30T12:34:56.123-12:00
			key1z: 2024-06-30T12:34:56.123Z
			key2p: 2024-06-30T12:34:56+05:15
			key2n: 2024-06-30T12:34:56-12:00
			key2z: 2024-06-30T12:34:56Z
			key3p: 2024-06-30T12:34+05:15
			key3n: 2024-06-30T12:34-12:00
			key3z: 2024-06-30T12:34Z
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(1, 1, LysTokenType.PropertyName, "key1p"),
			(2, 1, LysTokenType.DateTimeOffsetValue, "2024-06-30T12:34:56.123000+05:15"),
			(2, 1, LysTokenType.PropertyName, "key1n"),
			(3, 1, LysTokenType.DateTimeOffsetValue, "2024-06-30T12:34:56.123000-12:00"),
			(3, 1, LysTokenType.PropertyName, "key1z"),
			(4, 1, LysTokenType.DateTimeOffsetValue, "2024-06-30T12:34:56.123000+00:00"),
			(4, 1, LysTokenType.PropertyName, "key2p"),
			(5, 1, LysTokenType.DateTimeOffsetValue, "2024-06-30T12:34:56.000000+05:15"),
			(5, 1, LysTokenType.PropertyName, "key2n"),
			(6, 1, LysTokenType.DateTimeOffsetValue, "2024-06-30T12:34:56.000000-12:00"),
			(6, 1, LysTokenType.PropertyName, "key2z"),
			(7, 1, LysTokenType.DateTimeOffsetValue, "2024-06-30T12:34:56.000000+00:00"),
			(7, 1, LysTokenType.PropertyName, "key3p"),
			(8, 1, LysTokenType.DateTimeOffsetValue, "2024-06-30T12:34:00.000000+05:15"),
			(8, 1, LysTokenType.PropertyName, "key3n"),
			(9, 1, LysTokenType.DateTimeOffsetValue, "2024-06-30T12:34:00.000000-12:00"),
			(9, 1, LysTokenType.PropertyName, "key3z"),
			(9, 1, LysTokenType.DateTimeOffsetValue, "2024-06-30T12:34:00.000000+00:00"),
			(9, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that a date is read as a Date token, also when a comment follows it directly or after
	/// a space.
	/// </summary>
	[TestMethod]
	public void ReadDate()
	{
		string source = ToCrLf("""
			key1: 2024-06-30
			key2: 2024-06-30#Comment 1
			key3: 2024-06-30 #Comment 2
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(1, 1, LysTokenType.PropertyName, "key1"),
			(2, 1, LysTokenType.DateValue, "2024-06-30"),
			(2, 1, LysTokenType.PropertyName, "key2"),
			(2, 1, LysTokenType.DateValue, "2024-06-30"),
			(3, 1, LysTokenType.Comment, "Comment 1"),
			(3, 1, LysTokenType.PropertyName, "key3"),
			(3, 1, LysTokenType.DateValue, "2024-06-30"),
			(3, 1, LysTokenType.Comment, "Comment 2"),
			(3, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that a time with seconds, fractions or only minutes is read as a Time token.
	/// </summary>
	[TestMethod]
	public void ReadTime()
	{
		string source = ToCrLf("""
			key1: 12:34:56
			key2: 12:34:56.123456
			key3: 12:34
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(1, 1, LysTokenType.PropertyName, "key1"),
			(2, 1, LysTokenType.TimeValue, "12:34:56.000000"),
			(2, 1, LysTokenType.PropertyName, "key2"),
			(3, 1, LysTokenType.TimeValue, "12:34:56.123456"),
			(3, 1, LysTokenType.PropertyName, "key3"),
			(3, 1, LysTokenType.TimeValue, "12:34:00.000000"),
			(3, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that yes and no are read as boolean tokens, also as property names.
	/// </summary>
	[TestMethod]
	public void ReadBoolean()
	{
		string source = ToLf("""
			yes: yes

			no: no
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(1, 1, LysTokenType.PropertyName, "yes"),
			(1, 1, LysTokenType.BooleanValue, "True"),
			(3, 1, LysTokenType.PropertyName, "no"),
			(3, 1, LysTokenType.BooleanValue, "False"),
			(3, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that null is read as a null token.
	/// </summary>
	[TestMethod]
	public void ReadNull()
	{
		string source = ToCrLf("""
			key: null
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(1, 1, LysTokenType.PropertyName, "key"),
			(1, 1, LysTokenType.NullValue, null),
			(1, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that a space or tab after null at the end of the source is ignored.
	/// </summary>
	[TestMethod]
	[DataRow(" ")]
	[DataRow("\t")]
	public void ReadNullWithTrailingWhitespace(string whitespace)
	{
		string source = ToCrLf("""
			key: null
			""") + whitespace;
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(1, 1, LysTokenType.PropertyName, "key"),
			(1, 1, LysTokenType.NullValue, null),
			(1, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that a CRLF or LF after null at the end of the source ends the document on the next
	/// line.
	/// </summary>
	[TestMethod]
	[DataRow("\r\n")]
	[DataRow("\n")]
	public void ReadNullWithTrailingNewLine(string lineBreak)
	{
		string source = "key: null" + lineBreak;
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(1, 1, LysTokenType.PropertyName, "key"),
			(1, 1, LysTokenType.NullValue, null),
			(2, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that a line break and a space after null at the end of the source are ignored.
	/// </summary>
	[TestMethod]
	public void ReadNullWithTrailingNewLineAndSpace()
	{
		string source = ToCrLf("""
			key: null
			""" + "\n ");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(1, 1, LysTokenType.PropertyName, "key"),
			(1, 1, LysTokenType.NullValue, null),
			(2, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that a hash directly after null starts an empty comment.
	/// </summary>
	[TestMethod]
	public void ReadNullWithTrailingHash()
	{
		string source = ToCrLf("""
			key: null#
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(1, 1, LysTokenType.PropertyName, "key"),
			(1, 1, LysTokenType.NullValue, null),
			(1, 1, LysTokenType.Comment, ""),
			(1, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that a property without a value, also with a trailing space, is read as null.
	/// </summary>
	[TestMethod]
	public void ReadNullImplicit()
	{
		string source = ToCrLf("""
			key1:
			key2:
			key3: no
			""");
		// Trailing space after key2 would be trimmed on file save
		source = source.Replace("key2:", "key2: ");

		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(2, 1, LysTokenType.PropertyName, "key1"),
			(2, 1, LysTokenType.NullValue, null),
			(2, 1, LysTokenType.PropertyName, "key2"),
			(3, 1, LysTokenType.NullValue, null),
			(3, 1, LysTokenType.PropertyName, "key3"),
			(3, 1, LysTokenType.BooleanValue, "False"),
			(3, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that a property without a value in a nested object is read as null before the object
	/// ends.
	/// </summary>
	[TestMethod]
	public void ReadNullImplicitInSubObject()
	{
		string source = ToLf("""
			a:#
			  b:
			c: 1

			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(1, 1, LysTokenType.PropertyName, "a"),
			(2, 1, LysTokenType.Comment, ""),
			(2, 2, LysTokenType.StartObject, null),
			(3, 2, LysTokenType.PropertyName, "b"),
			(3, 2, LysTokenType.NullValue, null),
			(3, 1, LysTokenType.EndObjectOrList, null),
			(3, 1, LysTokenType.PropertyName, "c"),
			(4, 1, LysTokenType.NumberValue, "1"),
			(4, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that a property without a value at the end of the source is read as null.
	/// </summary>
	[TestMethod]
	public void ReadNullImplicitAtEnd()
	{
		string source = ToCrLf("""
			key:
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(1, 1, LysTokenType.PropertyName, "key"),
			(1, 1, LysTokenType.NullValue, null),
			(1, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that an indented property block is read as a nested object, with comments and unusual
	/// characters in property names.
	/// </summary>
	[TestMethod]
	public void ReadSubObject()
	{
		string source = ToCrLf("""
			demo:
			  key1: 1 # Comment
			  .key\2: 2#
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(2, 1, LysTokenType.PropertyName, "demo"),
			(2, 2, LysTokenType.StartObject, null),
			(2, 2, LysTokenType.PropertyName, "key1"),
			(2, 2, LysTokenType.NumberValue, "1"),
			(3, 2, LysTokenType.Comment, " Comment"),
			(3, 2, LysTokenType.PropertyName, @".key\2"),
			(3, 2, LysTokenType.NumberValue, "2"),
			(3, 2, LysTokenType.Comment, ""),
			(3, 1, LysTokenType.EndObjectOrList, null),
			(3, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that several levels of nested objects are closed together when the indentation
	/// returns to the root.
	/// </summary>
	[TestMethod]
	public void ReadSubObjectNesting()
	{
		string source = ToCrLf("""
			a:
			  b: # Comment
			    c:
			      d: 1
			e: 2
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(2, 1, LysTokenType.PropertyName, "a"),
			(2, 2, LysTokenType.StartObject, null),
			(2, 2, LysTokenType.PropertyName, "b"),
			(3, 2, LysTokenType.Comment, " Comment"),
			(3, 3, LysTokenType.StartObject, null),
			(4, 3, LysTokenType.PropertyName, "c"),
			(4, 4, LysTokenType.StartObject, null),
			(4, 4, LysTokenType.PropertyName, "d"),
			(5, 4, LysTokenType.NumberValue, "1"),
			(5, 3, LysTokenType.EndObjectOrList, null),
			(5, 2, LysTokenType.EndObjectOrList, null),
			(5, 1, LysTokenType.EndObjectOrList, null),
			(5, 1, LysTokenType.PropertyName, "e"),
			(5, 1, LysTokenType.NumberValue, "2"),
			(5, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that all nested objects are closed at the end of the source.
	/// </summary>
	[TestMethod]
	public void ReadSubObjectOpenEnd()
	{
		string source = ToCrLf("""
			a:
			  b:
			    c:
			      d: 1
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(2, 1, LysTokenType.PropertyName, "a"),
			(2, 2, LysTokenType.StartObject, null),
			(3, 2, LysTokenType.PropertyName, "b"),
			(3, 3, LysTokenType.StartObject, null),
			(4, 3, LysTokenType.PropertyName, "c"),
			(4, 4, LysTokenType.StartObject, null),
			(4, 4, LysTokenType.PropertyName, "d"),
			(4, 4, LysTokenType.NumberValue, "1"),
			(4, 3, LysTokenType.EndObjectOrList, null),
			(4, 2, LysTokenType.EndObjectOrList, null),
			(4, 1, LysTokenType.EndObjectOrList, null),
			(4, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that a nested object ends at the next less indented line after an empty line.
	/// </summary>
	[TestMethod]
	public void ReadSubObjectEndAfterEmptyLine()
	{
		string source = ToCrLf("""
			a:
			  b: 1

			c: 2
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(2, 1, LysTokenType.PropertyName, "a"),
			(2, 2, LysTokenType.StartObject, null),
			(2, 2, LysTokenType.PropertyName, "b"),
			(3, 2, LysTokenType.NumberValue, "1"),
			(4, 1, LysTokenType.EndObjectOrList, null),
			(4, 1, LysTokenType.PropertyName, "c"),
			(4, 1, LysTokenType.NumberValue, "2"),
			(4, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that a comment after a nested object is read before the object ends.
	/// </summary>
	[TestMethod]
	public void ReadSubObjectEndAfterComment()
	{
		string source = ToCrLf("""
			a:
			  b: 1
			# x
			c: 2
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(2, 1, LysTokenType.PropertyName, "a"),
			(2, 2, LysTokenType.StartObject, null),
			(2, 2, LysTokenType.PropertyName, "b"),
			(3, 2, LysTokenType.NumberValue, "1"),
			(4, 2, LysTokenType.Comment, " x"),
			(4, 1, LysTokenType.EndObjectOrList, null),
			(4, 1, LysTokenType.PropertyName, "c"),
			(4, 1, LysTokenType.NumberValue, "2"),
			(4, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that a property without a value after a nested object is read as null when an empty
	/// line and a skipped comment follow.
	/// </summary>
	[TestMethod]
	public void ReadNullImplicitAfterSubObjectBeforeSkippedComment()
	{
		string source = ToCrLf("""
			a:
			  b: 1
			c:

			# x
			d: 2
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(2, 1, LysTokenType.PropertyName, "a"),
			(2, 2, LysTokenType.StartObject, null),
			(2, 2, LysTokenType.PropertyName, "b"),
			(3, 2, LysTokenType.NumberValue, "1"),
			(3, 1, LysTokenType.EndObjectOrList, null),
			(4, 1, LysTokenType.PropertyName, "c"),
			(6, 1, LysTokenType.NullValue, null),
			(6, 1, LysTokenType.PropertyName, "d"),
			(6, 1, LysTokenType.NumberValue, "2"),
			(6, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source, skipComments: true);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that dash lines at the root are read as a list of values.
	/// </summary>
	[TestMethod]
	public void ReadList()
	{
		string source = ToCrLf("""
			- 11
			- -22
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartList, null),
			(2, 1, LysTokenType.NumberValue, "11"),
			(2, 1, LysTokenType.NumberValue, "-22"),
			(2, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that indented dash lines below a property name are read as a list, with a trailing
	/// comment.
	/// </summary>
	[TestMethod]
	public void ReadListInObject()
	{
		string source = ToCrLf("""
			list:
			  - 11
			  - 22 # Comment
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(2, 1, LysTokenType.PropertyName, "list"),
			(2, 2, LysTokenType.StartList, null),
			(3, 2, LysTokenType.NumberValue, "11"),
			(3, 2, LysTokenType.NumberValue, "22"),
			(3, 2, LysTokenType.Comment, " Comment"),
			(3, 1, LysTokenType.EndObjectOrList, null),
			(3, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that a list in an object property in a list item is read with the right depths.
	/// </summary>
	[TestMethod]
	public void ReadListInObjectInList()
	{
		string source = ToCrLf("""
			- list:
			    - 11
			    - 22
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartList, null),
			(1, 2, LysTokenType.StartObject, null),
			(2, 2, LysTokenType.PropertyName, "list"),
			(2, 3, LysTokenType.StartList, null),
			(3, 3, LysTokenType.NumberValue, "11"),
			(3, 3, LysTokenType.NumberValue, "22"),
			(3, 2, LysTokenType.EndObjectOrList, null),
			(3, 1, LysTokenType.EndObjectOrList, null),
			(3, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that a list that starts on the line of an outer item's dash continues at that
	/// indentation.
	/// </summary>
	[TestMethod]
	public void ReadListInListSameIndent()
	{
		string source = ToCrLf("""
			- - 11
			  - 12
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartList, null),
			(1, 2, LysTokenType.StartList, null),
			(2, 2, LysTokenType.NumberValue, "11"),
			(2, 2, LysTokenType.NumberValue, "12"),
			(2, 1, LysTokenType.EndObjectOrList, null),
			(2, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that nested lists started on one line end one by one as the indentation decreases.
	/// </summary>
	[TestMethod]
	public void ReadListInListLessIndent()
	{
		string source = ToCrLf("""
			- - - 11
			  - 22
			- 33
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartList, null),
			(1, 2, LysTokenType.StartList, null),
			(1, 3, LysTokenType.StartList, null),
			(2, 3, LysTokenType.NumberValue, "11"),
			(2, 2, LysTokenType.EndObjectOrList, null),
			(3, 2, LysTokenType.NumberValue, "22"),
			(3, 1, LysTokenType.EndObjectOrList, null),
			(3, 1, LysTokenType.NumberValue, "33"),
			(3, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that a list in a list in an object property ends before the next item of the outer
	/// list.
	/// </summary>
	[TestMethod]
	public void ReadListInListInObject()
	{
		string source = ToCrLf("""
			list:
			  - - 1
			    - 2
			  - 3
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(2, 1, LysTokenType.PropertyName, "list"),
			(2, 2, LysTokenType.StartList, null),
			(2, 3, LysTokenType.StartList, null),
			(3, 3, LysTokenType.NumberValue, "1"),
			(4, 3, LysTokenType.NumberValue, "2"),
			(4, 2, LysTokenType.EndObjectOrList, null),
			(4, 2, LysTokenType.NumberValue, "3"),
			(4, 1, LysTokenType.EndObjectOrList, null),
			(4, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that objects that start on the line of a list item's dash continue on the following
	/// lines, also with a nested object.
	/// </summary>
	[TestMethod]
	public void ReadObjectInList()
	{
		string source = ToCrLf("""
			- id: 1
			  type: "normal"
			- details:
			    a: 1
			  type: "extended"
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartList, null),
			(1, 2, LysTokenType.StartObject, null),
			(1, 2, LysTokenType.PropertyName, "id"),
			(2, 2, LysTokenType.NumberValue, "1"),
			(2, 2, LysTokenType.PropertyName, "type"),
			(2, 2, LysTokenType.StringValue, "normal"),
			(3, 1, LysTokenType.EndObjectOrList, null),
			(3, 2, LysTokenType.StartObject, null),
			(4, 2, LysTokenType.PropertyName, "details"),
			(4, 3, LysTokenType.StartObject, null),
			(4, 3, LysTokenType.PropertyName, "a"),
			(5, 3, LysTokenType.NumberValue, "1"),
			(5, 2, LysTokenType.EndObjectOrList, null),
			(5, 2, LysTokenType.PropertyName, "type"),
			(5, 2, LysTokenType.StringValue, "extended"),
			(5, 1, LysTokenType.EndObjectOrList, null),
			(5, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that an explicit null as the first property of a list item object is followed by the
	/// item's next property.
	/// </summary>
	[TestMethod]
	public void ReadObjectInListWithExplicitNull()
	{
		string source = ToCrLf("""
			- a: null
			  b: 1
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartList, null),
			(1, 2, LysTokenType.StartObject, null),
			(1, 2, LysTokenType.PropertyName, "a"),
			(1, 2, LysTokenType.NullValue, null),
			(2, 2, LysTokenType.PropertyName, "b"),
			(2, 2, LysTokenType.NumberValue, "1"),
			(2, 1, LysTokenType.EndObjectOrList, null),
			(2, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that an object in a list in an object property is read with the right depths.
	/// </summary>
	[TestMethod]
	public void ReadObjectInListInObject()
	{
		string source = ToCrLf("""
			list:
			  - id: 1
			    type: "normal"
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(2, 1, LysTokenType.PropertyName, "list"),
			(2, 2, LysTokenType.StartList, null),
			(2, 3, LysTokenType.StartObject, null),
			(2, 3, LysTokenType.PropertyName, "id"),
			(3, 3, LysTokenType.NumberValue, "1"),
			(3, 3, LysTokenType.PropertyName, "type"),
			(3, 3, LysTokenType.StringValue, "normal"),
			(3, 2, LysTokenType.EndObjectOrList, null),
			(3, 1, LysTokenType.EndObjectOrList, null),
			(3, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that a property without a value at the end of the source, after a list of objects, is
	/// read as null.
	/// </summary>
	[TestMethod]
	public void ReadImplicitNullAfterListOfObjectsAtEndOfFile()
	{
		string source = ToCrLf("""
			universities:
			  - id: 1
			    name: "Uni 1"
			  - id: 2
			    name: "Uni 2"
			students:
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(2, 1, LysTokenType.PropertyName, "universities"),
			(2, 2, LysTokenType.StartList, null),
			(2, 3, LysTokenType.StartObject, null),
			(2, 3, LysTokenType.PropertyName, "id"),
			(3, 3, LysTokenType.NumberValue, "1"),
			(3, 3, LysTokenType.PropertyName, "name"),
			(3, 3, LysTokenType.StringValue, "Uni 1"),
			(4, 2, LysTokenType.EndObjectOrList, null),
			(4, 3, LysTokenType.StartObject, null),
			(4, 3, LysTokenType.PropertyName, "id"),
			(5, 3, LysTokenType.NumberValue, "2"),
			(5, 3, LysTokenType.PropertyName, "name"),
			(5, 3, LysTokenType.StringValue, "Uni 2"),
			(6, 2, LysTokenType.EndObjectOrList, null),
			(6, 1, LysTokenType.EndObjectOrList, null),
			(6, 1, LysTokenType.PropertyName, "students"),
			(6, 1, LysTokenType.NullValue, null),
			(6, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that comments inside and after a list item object, also indented deeper, belong to
	/// that object.
	/// </summary>
	[TestMethod]
	public void ReadObjectInListWithComments()
	{
		string source = ToCrLf("""
			- id: 1
			    # Comment 1
			  type: "normal"
			  # Comment 2
			- id: 2
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartList, null),
			(1, 2, LysTokenType.StartObject, null),
			(1, 2, LysTokenType.PropertyName, "id"),
			(2, 2, LysTokenType.NumberValue, "1"),
			(3, 2, LysTokenType.Comment, " Comment 1"),
			(3, 2, LysTokenType.PropertyName, "type"),
			(3, 2, LysTokenType.StringValue, "normal"),
			(5, 2, LysTokenType.Comment, " Comment 2"),
			(5, 1, LysTokenType.EndObjectOrList, null),
			(5, 2, LysTokenType.StartObject, null),
			(5, 2, LysTokenType.PropertyName, "id"),
			(5, 2, LysTokenType.NumberValue, "2"),
			(5, 1, LysTokenType.EndObjectOrList, null),
			(5, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that an indentation of 63 spaces is still accepted.
	/// </summary>
	[TestMethod]
	public void ReadMaxIndentation()
	{
		string source = "a:\n" + new string(' ', 63) + "b: 1\n";

		var tokens = RunReader(source);

		Assert.Contains((2, 2, LysTokenType.PropertyName, (string?)"b"), tokens);
	}

	/// <summary>
	/// Checks that lists nested up to the maximum depth on one line are read.
	/// </summary>
	[TestMethod]
	public void ReadListMaxDepth()
	{
		const int maxDepth = 24;   // LevelsArray.MaxDepth
		string source = string.Concat(Enumerable.Repeat("- ", maxDepth)) + "123";
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens = [];
		for (int depth = 1; depth <= maxDepth; depth++)
		{
			expectedTokens.Add((1, depth, LysTokenType.StartList, null));
		}
		expectedTokens.Add((1, maxDepth, LysTokenType.NumberValue, "123"));
		for (int depth = maxDepth - 1; depth >= 0; depth--)
		{
			expectedTokens.Add((1, depth, LysTokenType.EndObjectOrList, null));
		}

		var tokens = RunReader(source);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that comments are not returned as tokens when SkipComments is set.
	/// </summary>
	[TestMethod]
	public void SkipComments()
	{
		// Same as ReadObjectInListWithComments() without the comments in the result
		string source = ToCrLf("""
			- id: 1
			    # Comment 1
			  type: "normal"
			  # Comment 2
			- id: 2
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartList, null),
			(1, 2, LysTokenType.StartObject, null),
			(1, 2, LysTokenType.PropertyName, "id"),
			(2, 2, LysTokenType.NumberValue, "1"),
			(3, 2, LysTokenType.PropertyName, "type"),
			(3, 2, LysTokenType.StringValue, "normal"),
			(5, 1, LysTokenType.EndObjectOrList, null),
			(5, 2, LysTokenType.StartObject, null),
			(5, 2, LysTokenType.PropertyName, "id"),
			(5, 2, LysTokenType.NumberValue, "2"),
			(5, 1, LysTokenType.EndObjectOrList, null),
			(5, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source, skipComments: true);

		Assert.AreSequenceEqual(expectedTokens, tokens);
	}

	/// <summary>
	/// Checks that SkipCurrentLevel skips a nested object, so that the next token is the following
	/// property.
	/// </summary>
	[TestMethod]
	public void SkipCurrentLevel()
	{
		string source = ToCrLf("""
			a:
			  a1: 1
			  a2: 2
			b: 2
			""");

		var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());

		reader.Read();
		Assert.AreEqual(LysTokenType.StartObject, reader.TokenType);

		reader.Read();
		Assert.AreEqual(LysTokenType.PropertyName, reader.TokenType);
		Assert.AreEqual("a", reader.GetString());
		Assert.AreEqual(1, reader.CurrentDepth);

		reader.Read();
		Assert.AreEqual(LysTokenType.StartObject, reader.TokenType);
		Assert.AreEqual(2, reader.CurrentDepth);

		reader.SkipCurrentLevel();
		Assert.AreEqual(1, reader.CurrentDepth);

		reader.Read();
		Assert.AreEqual(LysTokenType.PropertyName, reader.TokenType);
		Assert.AreEqual("b", reader.GetString());

		reader.Read();
		Assert.AreEqual(LysTokenType.NumberValue, reader.TokenType);
		Assert.AreEqual(2, reader.GetInt32());
	}

	/// <summary>
	/// Checks that GetString returns null for a null token.
	/// </summary>
	[TestMethod]
	public void GetStringForNullValue()
	{
		string source = ToCrLf("""
			key: null
			""");

		var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());

		reader.Read();   // StartObject
		reader.Read();   // PropertyName
		reader.Read();   // NullValue

		Assert.IsNull(reader.GetString());
	}

	/// <summary>
	/// Checks that GetString returns a number token's text as written, while GetDouble returns its
	/// value.
	/// </summary>
	[TestMethod]
	public void GetStringForNumberValue()
	{
		string source = ToCrLf("""
			key: 0123.456
			""");

		var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());

		reader.Read();   // StartObject
		reader.Read();   // PropertyName
		reader.Read();   // NumberValue

		Assert.AreEqual("0123.456", reader.GetString());
		Assert.AreEqual(123.456, reader.GetDouble());
	}

	/// <summary>
	/// Checks that every numeric getter returns the value of a number token, up to the limits of
	/// its type.
	/// </summary>
	[TestMethod]
	[DataRow(nameof(Utf8LysReader.GetInt8), "-128")]
	[DataRow(nameof(Utf8LysReader.GetInt8), "127")]
	[DataRow(nameof(Utf8LysReader.GetUInt8), "0")]
	[DataRow(nameof(Utf8LysReader.GetUInt8), "255")]
	[DataRow(nameof(Utf8LysReader.GetInt16), "-32768")]
	[DataRow(nameof(Utf8LysReader.GetInt16), "32767")]
	[DataRow(nameof(Utf8LysReader.GetUInt16), "65535")]
	[DataRow(nameof(Utf8LysReader.GetInt32), "-2147483648")]
	[DataRow(nameof(Utf8LysReader.GetInt32), "2147483647")]
	[DataRow(nameof(Utf8LysReader.GetUInt32), "4294967295")]
	[DataRow(nameof(Utf8LysReader.GetInt64), "-9223372036854775808")]
	[DataRow(nameof(Utf8LysReader.GetInt64), "9223372036854775807")]
	[DataRow(nameof(Utf8LysReader.GetUInt64), "18446744073709551615")]
	[DataRow(nameof(Utf8LysReader.GetSingle), "-12.5")]
	[DataRow(nameof(Utf8LysReader.GetDouble), "-12.5")]
	[DataRow(nameof(Utf8LysReader.GetDecimal), "-12.5")]
	public void GetNumber(string getterName, string value)
	{
		string source = $"key: {value}";
		var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());
		reader.Read();   // StartObject
		reader.Read();   // PropertyName
		reader.Read();   // NumberValue

		string text = getterName switch
		{
			nameof(Utf8LysReader.GetInt8) => reader.GetInt8().ToString(CultureInfo.InvariantCulture),
			nameof(Utf8LysReader.GetUInt8) => reader.GetUInt8().ToString(CultureInfo.InvariantCulture),
			nameof(Utf8LysReader.GetInt16) => reader.GetInt16().ToString(CultureInfo.InvariantCulture),
			nameof(Utf8LysReader.GetUInt16) => reader.GetUInt16().ToString(CultureInfo.InvariantCulture),
			nameof(Utf8LysReader.GetInt32) => reader.GetInt32().ToString(CultureInfo.InvariantCulture),
			nameof(Utf8LysReader.GetUInt32) => reader.GetUInt32().ToString(CultureInfo.InvariantCulture),
			nameof(Utf8LysReader.GetInt64) => reader.GetInt64().ToString(CultureInfo.InvariantCulture),
			nameof(Utf8LysReader.GetUInt64) => reader.GetUInt64().ToString(CultureInfo.InvariantCulture),
			nameof(Utf8LysReader.GetSingle) => reader.GetSingle().ToString(CultureInfo.InvariantCulture),
			nameof(Utf8LysReader.GetDouble) => reader.GetDouble().ToString(CultureInfo.InvariantCulture),
			nameof(Utf8LysReader.GetDecimal) => reader.GetDecimal().ToString(CultureInfo.InvariantCulture),
			_ => throw new ArgumentOutOfRangeException(nameof(getterName), getterName, "Unknown getter name.")
		};

		Assert.AreEqual(value, text);
	}

	/// <summary>
	/// Checks that GetSingle reads .inf, -.inf and .nan as infinities and NaN.
	/// </summary>
	[TestMethod]
	public void GetSingleInfinityAndNaN()
	{
		string source = ToCrLf("""
			inf: .inf
			ninf: -.inf
			nan: .nan
			""");

		var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());

		reader.Read();   // StartObject
		reader.Read();   // PropertyName
		reader.Read();   // NumberValue

		Assert.IsTrue(float.IsPositiveInfinity(reader.GetSingle()));

		reader.Read();   // PropertyName
		reader.Read();   // NumberValue

		Assert.IsTrue(float.IsNegativeInfinity(reader.GetSingle()));

		reader.Read();   // PropertyName
		reader.Read();   // NumberValue

		Assert.IsTrue(float.IsNaN(reader.GetSingle()));
	}

	/// <summary>
	/// Checks that GetDouble reads .inf, -.inf and .nan as infinities and NaN.
	/// </summary>
	[TestMethod]
	public void GetDoubleInfinityAndNaN()
	{
		string source = ToCrLf("""
			inf: .inf
			ninf: -.inf
			nan: .nan
			""");

		var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());

		reader.Read();   // StartObject
		reader.Read();   // PropertyName
		reader.Read();   // NumberValue

		Assert.IsTrue(double.IsPositiveInfinity(reader.GetDouble()));

		reader.Read();   // PropertyName
		reader.Read();   // NumberValue

		Assert.IsTrue(double.IsNegativeInfinity(reader.GetDouble()));

		reader.Read();   // PropertyName
		reader.Read();   // NumberValue

		Assert.IsTrue(double.IsNaN(reader.GetDouble()));
	}

	/// <summary>
	/// Checks that GetDate returns the date part of a date-time with or without a zone.
	/// </summary>
	[TestMethod]
	[DataRow("2001-02-03T04:05:06")]
	[DataRow("2001-02-03T04:05:06Z")]
	public void GetDateForDateTimeToken(string value)
	{
		string source = $"key: {value}";

		var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());

		reader.Read();   // StartObject
		reader.Read();   // PropertyName
		reader.Read();   // DateTimeValue or DateTimeOffsetValue

		Assert.AreEqual(new DateOnly(2001, 2, 3), reader.GetDate());
	}

	/// <summary>
	/// Checks that GetTime returns the time part of a date-time with or without a zone.
	/// </summary>
	[TestMethod]
	[DataRow("2001-02-03T04:05:06")]
	[DataRow("2001-02-03T04:05:06Z")]
	public void GetTimeForDateTimeToken(string value)
	{
		string source = $"key: {value}";

		var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());

		reader.Read();   // StartObject
		reader.Read();   // PropertyName
		reader.Read();   // DateTimeValue or DateTimeOffsetValue

		Assert.AreEqual(new TimeOnly(4, 5, 6), reader.GetTime());
	}

	/// <summary>
	/// Checks that the token position of a raw string is the position of its pipe.
	/// </summary>
	[TestMethod]
	[DataRow("key: |\n  text", 1, 6)]
	[DataRow("key: | # comment\n  text", 1, 6)]
	[DataRow("a: 1\nkey:   |\n  text\nb: 2", 2, 8)]
	[DataRow("- |\n  text", 1, 3)]
	public void ReportRawStringPositionAtPipe(
		string source,
		int expectedLineNumber,
		int expectedBytePositionInLine)
	{
		var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), new() { SkipComments = true });
		while (reader.Read() && reader.TokenType != LysTokenType.RawStringValue)
		{
		}

		Assert.AreEqual(LysTokenType.RawStringValue, reader.TokenType);
		Assert.AreEqual(expectedLineNumber, reader.TokenLineNumber);
		Assert.AreEqual(expectedBytePositionInLine, reader.TokenBytePositionInLine);
	}

	/// <summary>
	/// Checks that GetDateTime returns the clock time as written, as UTC for Z and as Unspecified
	/// without a zone.
	/// </summary>
	[TestMethod]
	[DataRow("2001-02-03T04:05:06Z", "2001-02-03T04:05:06", DateTimeKind.Utc)]
	[DataRow("2001-02-03T04:05:06", "2001-02-03T04:05:06", DateTimeKind.Unspecified)]
	[DataRow("2001-02-03", "2001-02-03T00:00:00", DateTimeKind.Unspecified)]
	public void GetDateTimeIndependentOfLocalTimeZone(
		string value,
		string expectedClockTime,
		DateTimeKind expectedKind)
	{
		string source = $"key: {value}";
		var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());
		reader.Read();   // StartObject
		reader.Read();   // PropertyName
		reader.Read();   // Date or date-time token

		DateTime dateTime = reader.GetDateTime();

		Assert.AreEqual(
			expectedClockTime,
			dateTime.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture));
		Assert.AreEqual(expectedKind, dateTime.Kind);
	}

	/// <summary>
	/// Checks that GetDateTime returns a date-time with a numeric offset as the same instant in
	/// local time.
	/// </summary>
	[TestMethod]
	[DataRow("2001-02-03T04:05:06+02:00", "2001-02-03T02:05:06")]
	[DataRow("2001-02-03T04:05:06+00:00", "2001-02-03T04:05:06")]
	public void GetDateTimeWithOffsetAsLocal(string value, string expectedUtcClockTime)
	{
		string source = $"key: {value}";
		var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());
		reader.Read();   // StartObject
		reader.Read();   // PropertyName
		reader.Read();   // DateTimeOffsetValue

		DateTime dateTime = reader.GetDateTime();

		Assert.AreEqual(DateTimeKind.Local, dateTime.Kind);
		Assert.AreEqual(
			expectedUtcClockTime,
			dateTime.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture));
	}

	private static List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> RunReader(
		string source,
		bool skipComments = false)
	{
		var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions(skipComments));

		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> tokens = [];
		while (reader.Read())
		{
			tokens.Add((
				reader.LineNumber,
				reader.CurrentDepth,
				reader.TokenType,
				reader.TokenType switch
				{
					LysTokenType.BooleanValue => reader.GetBoolean().ToString(),
					LysTokenType.Comment => reader.GetString(),
					LysTokenType.DateTimeValue => reader.GetDateTime()
						.ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff", CultureInfo.InvariantCulture),
					LysTokenType.DateTimeOffsetValue => reader.GetDateTimeOffset()
						.ToString("yyyy-MM-dd'T'HH:mm:ss.ffffffK", CultureInfo.InvariantCulture),
					LysTokenType.DateValue => reader.GetDate()
						.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
					LysTokenType.NumberValue => reader.GetDouble().ToString(CultureInfo.InvariantCulture),
					LysTokenType.PropertyName => reader.GetString(),
					LysTokenType.RawStringValue => reader.GetString(),
					LysTokenType.StringValue => reader.GetString(),
					LysTokenType.TimeValue => reader.GetTime()
						.ToString("HH:mm:ss.ffffff", CultureInfo.InvariantCulture),
					_ => null
				}));
		}

		return tokens;
	}

	private static LysReaderOptions GetReaderOptions(bool skipComments = false) => new()
	{
		SkipComments = skipComments
	};

	private static string ToCrLf(string str) => str.Replace("\r", "").Replace("\n", "\r\n");

	private static string ToLf(string str) => str.Replace("\r", "");
}
