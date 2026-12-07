using System.Text;
using Unclassified.ObjectData.Lys;

namespace Unclassified.ObjectData.UnitTests.Lys;

/// <summary>
/// Shows how Utf8LysReader rejects invalid Lys text and values.
/// </summary>
[TestClass]
public class Utf8LysReaderShouldFailTo
{
	/// <summary>
	/// Checks that a document that is a single value instead of an object or list throws a
	/// LysException.
	/// </summary>
	[TestMethod]
	public void ReadRootValue()
	{
		string source = ToCrLf("""
			123
			""");
		AssertLysException(() => RunReader(source), "Root level must be an object or a list.", 1, 1);
	}

	/// <summary>
	/// Checks that a CR that is not followed by an LF throws a LysException at the CR.
	/// </summary>
	[TestMethod]
	[DataRow("a: 1\rb: 2", 1, 5)]
	[DataRow("a: \"x\"\rb: 2", 1, 7)]
	[DataRow("a:\r\n  b: 1\r", 2, 7)]
	public void ReadCarriageReturnWithoutLineFeed(
		string source,
		int lineNumber,
		int bytePositionInLine)
	{
		AssertLysException(
			() => RunReader(source),
			"Invalid line break.",
			lineNumber, bytePositionInLine);
	}

	/// <summary>
	/// Checks that a property name with a quote or pipe is not accepted as a property and throws a
	/// LysException.
	/// </summary>
	[TestMethod]
	[DataRow("x: 1\na\"b: 1\n")]
	[DataRow("x: 1\na|b: 1\n")]
	public void ReadPropertyNameWithQuoteOrPipe(string source)
	{
		AssertLysException(() => RunReader(source), "Objects must have properties.", 2, 1);
	}

	/// <summary>
	/// Checks that an indentation of 64 spaces throws a LysException.
	/// </summary>
	[TestMethod]
	public void ReadIndentationTooDeep()
	{
		string source = "a:\n" + new string(' ', 64) + "b: 1\n";

		AssertLysException(() => RunReader(source), "Indentation too deep.", 2, 1);
	}

	/// <summary>
	/// Checks that a value outdented to the root of a list instead of another list item throws a
	/// LysException.
	/// </summary>
	[TestMethod]
	public void ReadOutdentedValueInsteadOfListItem()
	{
		string source = ToCrLf("""
			- - 123
			  - 234
			345
			""");
		AssertLysException(() => RunReader(source), "Unexpected data instead of another list item.", 3, 1);
	}

	/// <summary>
	/// Checks that a line whose indentation matches no open level throws a LysException.
	/// </summary>
	[TestMethod]
	public void ReadInconsistentIndentation()
	{
		string source = ToCrLf("""
			a:
			  b: 1
			 2
			""");
		AssertLysException(() => RunReader(source), "Inconsistent indentation.", 3, 1);
	}

	/// <summary>
	/// Checks that a nested list after a property with a value in a list item object throws a
	/// LysException.
	/// </summary>
	[TestMethod]
	public void ReadListAfterListObjectPropertyValue()
	{
		string source = ToCrLf("""
			- a: 1
			  - 2
			""");
		AssertLysException(() => RunReader(source), "Cannot define nested list when a value was already set.", 2, 5);
	}

	/// <summary>
	/// Checks that a nested list or object after a property that already has a value throws a
	/// LysException.
	/// </summary>
	[TestMethod]
	[DataRow("a: 1\n  - 2")]
	[DataRow("a: 1\n  b: 2")]
	public void ReadNestedObjectOrListAfterPropertyValue(string source)
	{
		AssertLysException(
			() => RunReader(ToCrLf(source)),
			"Cannot define nested object/list when a value was already set.",
			2, 1);
	}

	/// <summary>
	/// Checks that an indented plain value below a property name throws a LysException.
	/// </summary>
	[TestMethod]
	public void ReadIndentedValue()
	{
		string source = ToCrLf("""
			a:
			  2
			""");
		AssertLysException(() => RunReader(source), "More indentation must be an object with properties or a list.", 2, 1);
	}

	/// <summary>
	/// Checks that a value without a dash after a list item at the same level throws a
	/// LysException.
	/// </summary>
	[TestMethod]
	public void ReadValueInsteadOfListItem()
	{
		string source = ToCrLf("""
			- 1
			2
			""");
		AssertLysException(() => RunReader(source), "Missing next list item.", 2, 1);
	}

	/// <summary>
	/// Checks that a list item with only a dash and a space throws a LysException.
	/// </summary>
	[TestMethod]
	public void ReadEmptyListItem()
	{
		string source = ToCrLf("""
			- 1
			-
			""" + " \n");
		AssertLysException(() => RunReader(source), "Missing value in list item.", 3, 1);
	}

	/// <summary>
	/// Checks that more data after a value on the same line throws a LysException.
	/// </summary>
	[TestMethod]
	public void ReadDataAfterValue()
	{
		string source = ToCrLf("""
			a: 1 2
			""");
		AssertLysException(() => RunReader(source), "Unexpected data after value.", 1, 6);
	}

	/// <summary>
	/// Checks that data after the pipe that starts a raw string throws a LysException.
	/// </summary>
	[TestMethod]
	public void ReadDataAfterRawStringStart()
	{
		string source = ToCrLf("""
			a: | 1
			""");
		AssertLysException(() => RunReader(source), "Unexpected data after raw string start.", 1, 5);
	}

	/// <summary>
	/// Checks that a malformed number throws a LysException at the number.
	/// </summary>
	[TestMethod]
	[DataRow("a: 1a")]
	[DataRow("a: -\t")]
	[DataRow("a: 1.")]
	[DataRow("a: 1.\n")]
	[DataRow("a: 1.#")]
	public void ReadInvalidNumber(string source)
	{
		AssertLysException(() => RunReader(ToCrLf(source)), "Invalid numeric format.", 1, 4);
	}

	/// <summary>
	/// Checks that an incomplete date or time throws a LysException at the value.
	/// </summary>
	[TestMethod]
	[DataRow("a: 2024-")]
	[DataRow("a: 2024-01")]
	[DataRow("a: 2024-01-")]
	[DataRow("a: 2024-01-01T")]
	[DataRow("a: 2024-01-01T12")]
	[DataRow("a: 2024-01-01T12:")]
	[DataRow("a: 2024-01-01T12:34:")]
	[DataRow("a: 2024-01-01T12:34:56.")]
	public void ReadIncompleteDateTime(string source)
	{
		AssertLysException(() => RunReader(ToCrLf(source)), "Invalid numeric format.", 1, 4);
	}

	/// <summary>
	/// Checks that data directly after a date-time or time throws a LysException at the value.
	/// </summary>
	[TestMethod]
	[DataRow("a: 2024-01-01T00:00:00x")]
	[DataRow("a: 00:00:00x")]
	public void ReadDataAfterDateTime(string source)
	{
		AssertLysException(() => RunReader(ToCrLf(source)), "Invalid numeric format.", 1, 4);
	}

	/// <summary>
	/// Checks that an unquoted word after a property name throws a LysException.
	/// </summary>
	[TestMethod]
	public void ReadDataAfterPropertyName()
	{
		string source = ToCrLf("""
			a: x
			""");
		AssertLysException(() => RunReader(source), "Unexpected data after property name.", 1, 4);
	}

	/// <summary>
	/// Checks that an unquoted word in a list item throws a LysException.
	/// </summary>
	[TestMethod]
	public void ReadDataInListItem()
	{
		string source = ToCrLf("""
			- x
			""");
		AssertLysException(() => RunReader(source), "Unexpected data in list item.", 1, 3);
	}

	/// <summary>
	/// Checks that a line without a colon in an object throws a LysException.
	/// </summary>
	[TestMethod]
	public void ReadObjectWithoutProperty()
	{
		string source = ToCrLf("""
			a: 1
			b
			""");
		AssertLysException(() => RunReader(source), "Objects must have properties.", 2, 1);
	}

	/// <summary>
	/// Checks that an object nested beyond the maximum depth throws a LysException.
	/// </summary>
	[TestMethod]
	public void ReadObjectNestingTooDeep()
	{
		string source = ToCrLf("""
			- - - - - - - - - - - - - - - - - - - - - - - a:
			                                                b: 1
			""");
		AssertLysException(() => RunReader(source), "Nesting too deep.", 2, 1);
	}

	/// <summary>
	/// Checks that a list nested beyond the maximum depth throws a LysException.
	/// </summary>
	[TestMethod]
	public void ReadListNestingTooDeep()
	{
		string source = ToCrLf("""
			- - - - - - - - - - - - - - - - - - - - - - - - - 1
			""");
		AssertLysException(() => RunReader(source), "Nesting too deep.", 1, 51);
	}

	/// <summary>
	/// Checks that a quoted string without a closing quote on its line throws a LysException.
	/// </summary>
	[TestMethod]
	[DataRow("- \"a\n")]
	[DataRow("- \"a\n  b\"")]
	[DataRow("- \"a")]
	public void ReadUnterminatedQuotedString(string source)
	{
		AssertLysException(() => RunReader(ToCrLf(source)), "Unterminated quoted string.", 1, 4);
	}

	/// <summary>
	/// Checks that a backslash at the end of the source throws a LysException.
	/// </summary>
	[TestMethod]
	public void ReadIncompleteEscapeSequence()
	{
		string source = ToCrLf("""
			- "\
			""");
		AssertLysException(() => RunReader(source), "Incomplete backslash escape sequence found.", 1, 4);
	}

	/// <summary>
	/// Checks that a backslash followed by an unknown character or a line break throws a
	/// LysException.
	/// </summary>
	[TestMethod]
	[DataRow("- \"a\\z\"")]
	[DataRow("- \"a\\\n  b\"")]
	public void ReadInvalidEscapeSequence(string source)
	{
		AssertLysException(
			() => RunReader(ToCrLf(source)),
			"Invalid backslash escape sequence found.",
			1, 5);
	}

	/// <summary>
	/// Checks that the first property of a list item object without a value throws a LysException.
	/// </summary>
	[TestMethod]
	[DataRow("- a:\n- b: 1", 2, 1)]
	[DataRow("list:\n  - a:\nb: 1", 3, 1)]
	[DataRow("- a:", 1, 5)]
	[DataRow("- a:\n  b: 1", 2, 1)]
	[DataRow("- a:\n b: 1", 2, 1)]
	public void ReadListItemPropertyWithoutValue(
		string source,
		int lineNumber,
		int bytePositionInLine)
	{
		AssertLysException(
			() => RunReader(ToCrLf(source)),
			"Missing value for the first property in a list item.",
			lineNumber, bytePositionInLine);
	}

	/// <summary>
	/// Checks that every typed getter throws an InvalidOperationException for a string token.
	/// </summary>
	[TestMethod]
	[DataRow(nameof(Utf8LysReader.GetInt8))]
	[DataRow(nameof(Utf8LysReader.GetUInt8))]
	[DataRow(nameof(Utf8LysReader.GetInt16))]
	[DataRow(nameof(Utf8LysReader.GetUInt16))]
	[DataRow(nameof(Utf8LysReader.GetInt32))]
	[DataRow(nameof(Utf8LysReader.GetUInt32))]
	[DataRow(nameof(Utf8LysReader.GetInt64))]
	[DataRow(nameof(Utf8LysReader.GetUInt64))]
	[DataRow(nameof(Utf8LysReader.GetSingle))]
	[DataRow(nameof(Utf8LysReader.GetDouble))]
	[DataRow(nameof(Utf8LysReader.GetDecimal))]
	[DataRow(nameof(Utf8LysReader.GetBoolean))]
	[DataRow(nameof(Utf8LysReader.GetDateTime))]
	[DataRow(nameof(Utf8LysReader.GetDateTimeOffset))]
	[DataRow(nameof(Utf8LysReader.GetDate))]
	[DataRow(nameof(Utf8LysReader.GetTime))]
	public void GetValueForStringToken(string getterName)
	{
		ExpectInvalidOperationException(source =>
		{
			var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());
			reader.Read();   // StartList
			reader.Read();   // StringValue
			CallGetter(reader, getterName);
		});
	}

	private static object CallGetter(Utf8LysReader reader, string getterName) => getterName switch
	{
		nameof(Utf8LysReader.GetInt8) => reader.GetInt8(),
		nameof(Utf8LysReader.GetUInt8) => reader.GetUInt8(),
		nameof(Utf8LysReader.GetInt16) => reader.GetInt16(),
		nameof(Utf8LysReader.GetUInt16) => reader.GetUInt16(),
		nameof(Utf8LysReader.GetInt32) => reader.GetInt32(),
		nameof(Utf8LysReader.GetUInt32) => reader.GetUInt32(),
		nameof(Utf8LysReader.GetInt64) => reader.GetInt64(),
		nameof(Utf8LysReader.GetUInt64) => reader.GetUInt64(),
		nameof(Utf8LysReader.GetSingle) => reader.GetSingle(),
		nameof(Utf8LysReader.GetDouble) => reader.GetDouble(),
		nameof(Utf8LysReader.GetDecimal) => reader.GetDecimal(),
		nameof(Utf8LysReader.GetBoolean) => reader.GetBoolean(),
		nameof(Utf8LysReader.GetDateTime) => reader.GetDateTime(),
		nameof(Utf8LysReader.GetDateTimeOffset) => reader.GetDateTimeOffset(),
		nameof(Utf8LysReader.GetDate) => reader.GetDate(),
		nameof(Utf8LysReader.GetTime) => reader.GetTime(),
		_ => throw new ArgumentOutOfRangeException(
			nameof(getterName),
			getterName,
			"Unknown getter name.")
	};

	private static void ExpectInvalidOperationException(Action<string> action)
	{
		string source = ToCrLf("""
			- ""
			""");

		Assert.ThrowsExactly<InvalidOperationException>(() => action(source));
	}

	/// <summary>
	/// Checks that a getter throws a LysException with the value's position when the value is out
	/// of range or invalid for the requested type, after the reader has moved on.
	/// </summary>
	[TestMethod]
	[DataRow(nameof(Utf8LysReader.GetInt8), "300", "Value 300 is out of range for SByte.")]
	[DataRow(nameof(Utf8LysReader.GetUInt8), "-1", "Value -1 is out of range for Byte.")]
	[DataRow(nameof(Utf8LysReader.GetInt32), "1.5", "Invalid Int32 value 1.5.")]
	[DataRow(nameof(Utf8LysReader.GetUInt64), "18446744073709551616", "Value 18446744073709551616 is out of range for UInt64.")]
	[DataRow(nameof(Utf8LysReader.GetDate), "2024-13-45", "Invalid DateOnly value 2024-13-45.")]
	[DataRow(nameof(Utf8LysReader.GetTime), "25:00:00", "Invalid TimeOnly value 25:00:00.")]
	[DataRow(nameof(Utf8LysReader.GetEnum), "\"unknown\"", "Invalid DayOfWeek value \"unknown\".")]
	public void ConvertValue(string getterName, string value, string message)
	{
		string source = ToCrLf($"""
			a: 1
			b: {value}
			c: 2
			""");
		var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());
		while (reader.Read() &&
			!(reader.TokenType == LysTokenType.PropertyName && reader.GetString() == "b"))
		{
		}
		reader.Read();   // Value token; the reader has moved on to the next line already

		LysException? exception = null;
		try
		{
			CallGetter(ref reader, getterName);
		}
		catch (LysException ex)
		{
			exception = ex;
		}

		Assert.IsNotNull(exception);
		Assert.AreEqual($"{message} (line 2, col 4)", exception.Message);
		Assert.AreEqual(2, exception.LineNumber);
		Assert.AreEqual(4, exception.BytePositionInLine);
	}

	private static void CallGetter(ref Utf8LysReader reader, string getterName)
	{
		switch (getterName)
		{
			case nameof(Utf8LysReader.GetInt8):
				reader.GetInt8();
				break;
			case nameof(Utf8LysReader.GetUInt8):
				reader.GetUInt8();
				break;
			case nameof(Utf8LysReader.GetInt32):
				reader.GetInt32();
				break;
			case nameof(Utf8LysReader.GetUInt64):
				reader.GetUInt64();
				break;
			case nameof(Utf8LysReader.GetDate):
				reader.GetDate();
				break;
			case nameof(Utf8LysReader.GetTime):
				reader.GetTime();
				break;
			case nameof(Utf8LysReader.GetEnum):
				reader.GetEnum<DayOfWeek>();
				break;
			default:
				throw new ArgumentOutOfRangeException(
					nameof(getterName),
					getterName,
					"Unknown getter name.");
		}
	}

	private static void AssertLysException(Action action, string message, int lineNumber, int bytePositionInLine)
	{
		var ex = Assert.ThrowsExactly<LysException>(action);
		Assert.StartsWith(message, ex.Message);
		Assert.AreEqual(lineNumber, ex.LineNumber);
		Assert.AreEqual(bytePositionInLine, ex.BytePositionInLine);
	}

	private static void RunReader(
		string source,
		bool skipComments = false)
	{
		var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions(skipComments));

		while (reader.Read())
		{
		}
	}

	private static LysReaderOptions GetReaderOptions(bool skipComments = false) => new()
	{
		SkipComments = skipComments
	};

	private static string ToCrLf(string str) => str.Replace("\r", "").Replace("\n", "\r\n");

	private static string ToLf(string str) => str.Replace("\r", "");
}
