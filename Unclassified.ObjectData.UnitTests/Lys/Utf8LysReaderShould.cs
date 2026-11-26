using System.Globalization;
using System.Text;
using Unclassified.ObjectData.Lys;

namespace Unclassified.ObjectData.UnitTests.Lys;

[TestClass]
public class Utf8LysReaderShould
{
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

	[TestMethod]
	public void ReadByteOrderMark()
	{
		string source = "\ufeff#comment";
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 0, LysTokenType.Comment, "comment"),
		];

		var tokens = RunReader(source);

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

	[TestMethod]
	public void ReadDateTimeCrLf()
	{
		string source = ToCrLf("""
			key: 2024-06-30T12:34:56.123456
			unused: null
			""");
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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

	[TestMethod]
	public void ReadDateTimeLf()
	{
		string source = ToLf("""
			key: 2024-06-30T12:34:56.123456
			unused: null
			""");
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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

	[TestMethod]
	public void ReadTime()
	{
		string source = ToCrLf("""
			key1: 12:34:56
			key2: 12:34:56.123456
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(1, 1, LysTokenType.PropertyName, "key1"),
			(2, 1, LysTokenType.TimeValue, "12:34:56.000000"),
			(2, 1, LysTokenType.PropertyName, "key2"),
			(2, 1, LysTokenType.TimeValue, "12:34:56.123456"),
			(2, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

	[TestMethod]
	public void ReadNullWithTrailingSpace()
	{
		string source = ToCrLf("""
			key: null
			""" + " ");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(1, 1, LysTokenType.PropertyName, "key"),
			(1, 1, LysTokenType.NullValue, null),
			(1, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

	[TestMethod]
	public void ReadNullWithTrailingNewLineLf()
	{
		string source = ToLf("""
			key: null
			""" + "\n");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(1, 1, LysTokenType.PropertyName, "key"),
			(1, 1, LysTokenType.NullValue, null),
			(2, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

	[TestMethod]
	public void ReadNullWithTrailingNewLine()
	{
		string source = ToCrLf("""
			key: null
			""" + "\n");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(1, 1, LysTokenType.PropertyName, "key"),
			(1, 1, LysTokenType.NullValue, null),
			(2, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

	[TestMethod]
	public void ReadNullWithTrailingTab()
	{
		string source = ToCrLf("""
			key: null
			""" + "\t");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartObject, null),
			(1, 1, LysTokenType.PropertyName, "key"),
			(1, 1, LysTokenType.NullValue, null),
			(1, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

	[TestMethod]
	public void ReadObjectInListInObject2()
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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

	[TestMethod]
	public void ReadListMaxDepth()
	{
		string source = ToCrLf("""
			- - - - - - - - - - - - - - - - 123
			""");
		List<(int LineNumber, int CurrentDepth, LysTokenType TokenType, string? StringValue)> expectedTokens =
		[
			(1, 1, LysTokenType.StartList, null),
			(1, 2, LysTokenType.StartList, null),
			(1, 3, LysTokenType.StartList, null),
			(1, 4, LysTokenType.StartList, null),
			(1, 5, LysTokenType.StartList, null),
			(1, 6, LysTokenType.StartList, null),
			(1, 7, LysTokenType.StartList, null),
			(1, 8, LysTokenType.StartList, null),
			(1, 9, LysTokenType.StartList, null),
			(1, 10, LysTokenType.StartList, null),
			(1, 11, LysTokenType.StartList, null),
			(1, 12, LysTokenType.StartList, null),
			(1, 13, LysTokenType.StartList, null),
			(1, 14, LysTokenType.StartList, null),
			(1, 15, LysTokenType.StartList, null),
			(1, 16, LysTokenType.StartList, null),
			(1, 16, LysTokenType.NumberValue, "123"),
			(1, 15, LysTokenType.EndObjectOrList, null),
			(1, 14, LysTokenType.EndObjectOrList, null),
			(1, 13, LysTokenType.EndObjectOrList, null),
			(1, 12, LysTokenType.EndObjectOrList, null),
			(1, 11, LysTokenType.EndObjectOrList, null),
			(1, 10, LysTokenType.EndObjectOrList, null),
			(1, 9, LysTokenType.EndObjectOrList, null),
			(1, 8, LysTokenType.EndObjectOrList, null),
			(1, 7, LysTokenType.EndObjectOrList, null),
			(1, 6, LysTokenType.EndObjectOrList, null),
			(1, 5, LysTokenType.EndObjectOrList, null),
			(1, 4, LysTokenType.EndObjectOrList, null),
			(1, 3, LysTokenType.EndObjectOrList, null),
			(1, 2, LysTokenType.EndObjectOrList, null),
			(1, 1, LysTokenType.EndObjectOrList, null),
			(1, 0, LysTokenType.EndObjectOrList, null),
		];

		var tokens = RunReader(source);

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		CollectionAssert.AreEqual(expectedTokens, tokens);
	}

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

		Assert.AreEqual(null, reader.GetString());
	}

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

	[TestMethod]
	public void GetInt8()
	{
		string source = ToCrLf("""
			key: 123
			""");

		var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());

		reader.Read();   // StartObject
		reader.Read();   // PropertyName
		reader.Read();   // NumberValue

		Assert.AreEqual(123, reader.GetInt8());
	}

	[TestMethod]
	public void GetUInt8()
	{
		string source = ToCrLf("""
			key: 123
			""");

		var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());

		reader.Read();   // StartObject
		reader.Read();   // PropertyName
		reader.Read();   // NumberValue

		Assert.AreEqual(123, reader.GetUInt8());
	}

	[TestMethod]
	public void GetInt16()
	{
		string source = ToCrLf("""
			key: 123
			""");

		var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());

		reader.Read();   // StartObject
		reader.Read();   // PropertyName
		reader.Read();   // NumberValue

		Assert.AreEqual(123, reader.GetInt16());
	}

	[TestMethod]
	public void GetUInt16()
	{
		string source = ToCrLf("""
			key: 123
			""");

		var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());

		reader.Read();   // StartObject
		reader.Read();   // PropertyName
		reader.Read();   // NumberValue

		Assert.AreEqual(123, reader.GetUInt16());
	}

	[TestMethod]
	public void GetInt32()
	{
		string source = ToCrLf("""
			key: 123
			""");

		var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());

		reader.Read();   // StartObject
		reader.Read();   // PropertyName
		reader.Read();   // NumberValue

		Assert.AreEqual(123, reader.GetInt32());
	}

	[TestMethod]
	public void GetUInt32()
	{
		string source = ToCrLf("""
			key: 123
			""");

		var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());

		reader.Read();   // StartObject
		reader.Read();   // PropertyName
		reader.Read();   // NumberValue

		Assert.AreEqual(123L, reader.GetUInt32());
	}

	[TestMethod]
	public void GetInt64()
	{
		string source = ToCrLf("""
			key: 123
			""");

		var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());

		reader.Read();   // StartObject
		reader.Read();   // PropertyName
		reader.Read();   // NumberValue

		Assert.AreEqual(123, reader.GetInt64());
	}

	[TestMethod]
	public void GetUInt64()
	{
		string source = ToCrLf("""
			key: 123
			""");

		var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());

		reader.Read();   // StartObject
		reader.Read();   // PropertyName
		reader.Read();   // NumberValue

		Assert.AreEqual(123UL, reader.GetUInt64());
	}

	[TestMethod]
	public void GetSingle()
	{
		string source = ToCrLf("""
			key: 123
			""");

		var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());

		reader.Read();   // StartObject
		reader.Read();   // PropertyName
		reader.Read();   // NumberValue

		Assert.AreEqual(123f, reader.GetSingle());
	}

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

	[TestMethod]
	public void GetDouble()
	{
		string source = ToCrLf("""
			key: 123
			""");

		var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());

		reader.Read();   // StartObject
		reader.Read();   // PropertyName
		reader.Read();   // NumberValue

		Assert.AreEqual(123.0, reader.GetDouble());
	}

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

	[TestMethod]
	public void GetDecimal()
	{
		string source = ToCrLf("""
			key: 123
			""");

		var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());

		reader.Read();   // StartObject
		reader.Read();   // PropertyName
		reader.Read();   // NumberValue

		Assert.AreEqual(123m, reader.GetDecimal());
	}

	[TestMethod]
	public void GetDateForDateTimeToken()
	{
		string source = ToCrLf("""
			key: 2001-02-03T04:05:06
			""");

		var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());

		reader.Read();   // StartObject
		reader.Read();   // PropertyName
		reader.Read();   // DateTimeValue

		Assert.AreEqual(new DateOnly(2001, 2, 3), reader.GetDate());
	}

	[TestMethod]
	public void GetDateForDateTimeOffsetToken()
	{
		string source = ToCrLf("""
			key: 2001-02-03T04:05:06Z
			""");

		var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());

		reader.Read();   // StartObject
		reader.Read();   // PropertyName
		reader.Read();   // DateTimeOffsetValue

		Assert.AreEqual(new DateOnly(2001, 2, 3), reader.GetDate());
	}

	[TestMethod]
	public void GetTimeForDateTimeToken()
	{
		string source = ToCrLf("""
			key: 2001-02-03T04:05:06
			""");

		var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());

		reader.Read();   // StartObject
		reader.Read();   // PropertyName
		reader.Read();   // DateTimeValue

		Assert.AreEqual(new TimeOnly(4, 5, 6), reader.GetTime());
	}

	[TestMethod]
	public void GetTimeForDateTimeOffsetToken()
	{
		string source = ToCrLf("""
			key: 2001-02-03T04:05:06Z
			""");

		var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());

		reader.Read();   // StartObject
		reader.Read();   // PropertyName
		reader.Read();   // DateTimeOffsetValue

		Assert.AreEqual(new TimeOnly(4, 5, 6), reader.GetTime());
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
