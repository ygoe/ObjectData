using System.Globalization;
using System.Text;
using Unclassified.ObjectData.Lys;

namespace Unclassified.ObjectData.UnitTests.Lys;

[TestClass]
public class Utf8LysReaderShouldFailTo
{
	[TestMethod]
	public void ReadRootValue()
	{
		string source = ToCrLf("""
			123
			""");
		AssertLysException(() => RunReader(source), "Root level must be an object or a list.", 1, 1);
	}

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

	[TestMethod]
	public void ReadListAfterListObjectPropertyValue()
	{
		string source = ToCrLf("""
			- a: 1
			  - 2
			""");
		AssertLysException(() => RunReader(source), "Cannot define nested list when a value was already set.", 2, 5);
	}

	[TestMethod]
	public void ReadListAfterPropertyValue()
	{
		string source = ToCrLf("""
			a: 1
			  - 2
			""");
		AssertLysException(() => RunReader(source), "Cannot define nested object/list when a value was already set.", 2, 1);
	}

	[TestMethod]
	public void ReadObjectAfterPropertyValue()
	{
		string source = ToCrLf("""
			a: 1
			  b: 2
			""");
		AssertLysException(() => RunReader(source), "Cannot define nested object/list when a value was already set.", 2, 1);
	}

	[TestMethod]
	public void ReadIndentedValue()
	{
		string source = ToCrLf("""
			a:
			  2
			""");
		AssertLysException(() => RunReader(source), "More indentation must be an object with properties or a list.", 2, 1);
	}

	[TestMethod]
	public void ReadValueInsteadOfListItem()
	{
		string source = ToCrLf("""
			- 1
			2
			""");
		AssertLysException(() => RunReader(source), "Missing next list item.", 2, 1);
	}

	[TestMethod]
	public void ReadEmptyListItem()
	{
		string source = ToCrLf("""
			- 1
			-
			""" + " \n");
		AssertLysException(() => RunReader(source), "Missing value in list item.", 3, 1);
	}

	[TestMethod]
	public void ReadDataAfterValue()
	{
		string source = ToCrLf("""
			a: 1 2
			""");
		AssertLysException(() => RunReader(source), "Unexpected data after value.", 1, 6);
	}

	[TestMethod]
	public void ReadDataAfterRawStringStart()
	{
		string source = ToCrLf("""
			a: | 1
			""");
		AssertLysException(() => RunReader(source), "Unexpected data after raw string start.", 1, 5);
	}

	[TestMethod]
	public void ReadInvalidNumber()
	{
		string source = ToCrLf("""
			a: 1a
			""");
		AssertLysException(() => RunReader(source), "Invalid numeric format.", 1, 4);
	}

	[TestMethod]
	public void ReadInvalidNumberAfterMinus()
	{
		string source = ToCrLf("""
			a: -
			""" + "\t");
		AssertLysException(() => RunReader(source), "Invalid numeric format.", 1, 4);
	}

	[TestMethod]
	public void ReadInvalidNumberAtEof()
	{
		string source = ToCrLf("""
			a: 1.
			""");
		AssertLysException(() => RunReader(source), "Invalid numeric format.", 1, 4);
	}

	[TestMethod]
	public void ReadInvalidNumberAtCrLf()
	{
		string source = ToCrLf("""
			a: 1.

			""");
		AssertLysException(() => RunReader(source), "Invalid numeric format.", 1, 4);
	}

	[TestMethod]
	public void ReadInvalidNumberAtHash()
	{
		string source = ToCrLf("""
			a: 1.#
			""");
		AssertLysException(() => RunReader(source), "Invalid numeric format.", 1, 4);
	}

	[TestMethod]
	public void ReadIncompleteDateTimeAfterYearDash()
	{
		string source = ToCrLf("""
			a: 2024-
			""");
		AssertLysException(() => RunReader(source), "Invalid numeric format.", 1, 4);
	}

	[TestMethod]
	public void ReadIncompleteDateTimeAfterMonth()
	{
		string source = ToCrLf("""
			a: 2024-01
			""");
		AssertLysException(() => RunReader(source), "Invalid numeric format.", 1, 4);
	}

	[TestMethod]
	public void ReadIncompleteDateTimeAfterMonthDash()
	{
		string source = ToCrLf("""
			a: 2024-01-
			""");
		AssertLysException(() => RunReader(source), "Invalid numeric format.", 1, 4);
	}

	[TestMethod]
	public void ReadIncompleteDateTimeAfterT()
	{
		string source = ToCrLf("""
			a: 2024-01-01T
			""");
		AssertLysException(() => RunReader(source), "Invalid numeric format.", 1, 4);
	}

	[TestMethod]
	public void ReadIncompleteDateTimeAfterHours()
	{
		string source = ToCrLf("""
			a: 2024-01-01T12
			""");
		AssertLysException(() => RunReader(source), "Invalid numeric format.", 1, 4);
	}

	[TestMethod]
	public void ReadIncompleteDateTimeAfterHoursColon()
	{
		string source = ToCrLf("""
			a: 2024-01-01T12:
			""");
		AssertLysException(() => RunReader(source), "Invalid numeric format.", 1, 4);
	}

	[TestMethod]
	public void ReadIncompleteDateTimeAfterMinutesColon()
	{
		string source = ToCrLf("""
			a: 2024-01-01T12:34:
			""");
		AssertLysException(() => RunReader(source), "Invalid numeric format.", 1, 4);
	}

	[TestMethod]
	public void ReadIncompleteDateTimeAfterSecondsDot()
	{
		string source = ToCrLf("""
			a: 2024-01-01T12:34:56.
			""");
		AssertLysException(() => RunReader(source), "Invalid numeric format.", 1, 4);
	}

	[TestMethod]
	public void ReadDataAfterDateTime()
	{
		string source = ToCrLf("""
			a: 2024-01-01T00:00:00x
			""");
		AssertLysException(() => RunReader(source), "Invalid numeric format.", 1, 4);
	}

	[TestMethod]
	public void ReadDataAfterTime()
	{
		string source = ToCrLf("""
			a: 00:00:00x
			""");
		AssertLysException(() => RunReader(source), "Invalid numeric format.", 1, 4);
	}

	[TestMethod]
	public void ReadDataAfterPropertyName()
	{
		string source = ToCrLf("""
			a: x
			""");
		AssertLysException(() => RunReader(source), "Unexpected data after property name.", 1, 4);
	}

	[TestMethod]
	public void ReadDataInListItem()
	{
		string source = ToCrLf("""
			- x
			""");
		AssertLysException(() => RunReader(source), "Unexpected data in list item.", 1, 3);
	}

	[TestMethod]
	public void ReadObjectWithoutProperty()
	{
		string source = ToCrLf("""
			a: 1
			b
			""");
		AssertLysException(() => RunReader(source), "Objects must have properties.", 2, 1);
	}

	[TestMethod]
	public void ReadObjectNestingTooDeep()
	{
		string source = ToCrLf("""
			- - - - - - - - - - - - - - - - - - - - - - - a:
			                                                b: 1
			""");
		AssertLysException(() => RunReader(source), "Nesting too deep.", 2, 1);
	}

	[TestMethod]
	public void ReadListNestingTooDeep()
	{
		string source = ToCrLf("""
			- - - - - - - - - - - - - - - - - - - - - - - - - 1
			""");
		AssertLysException(() => RunReader(source), "Nesting too deep.", 1, 51);
	}

	[TestMethod]
	public void ReadUnterminatedQuotedStringAtNewLine()
	{
		string source = ToCrLf("""
			- "a

			""");
		AssertLysException(() => RunReader(source), "Unterminated quoted string.", 1, 4);
	}

	[TestMethod]
	public void ReadMultiLineQuotedString()
	{
		string source = ToCrLf("""
			- "a
			  b"
			""");
		AssertLysException(() => RunReader(source), "Unterminated quoted string.", 1, 4);
	}

	[TestMethod]
	public void ReadUnterminatedQuotedStringAtEof()
	{
		string source = ToCrLf("""
			- "a
			""");
		AssertLysException(() => RunReader(source), "Unterminated quoted string.", 1, 4);
	}

	[TestMethod]
	public void ReadIncompleteEscapeSequence()
	{
		string source = ToCrLf("""
			- "\
			""");
		AssertLysException(() => RunReader(source), "Incomplete backslash escape sequence found.", 1, 4);
	}

	[TestMethod]
	public void ReadInvalidEscapeSequence()
	{
		string source = ToCrLf("""
			- "a\z"
			""");
		AssertLysException(() => RunReader(source), "Invalid backslash escape sequence found.", 1, 5);
	}

	[TestMethod]
	public void ReadEscapedLineBreak()
	{
		string source = ToCrLf("""
			- "a\
			  b"
			""");
		AssertLysException(() => RunReader(source), "Invalid backslash escape sequence found.", 1, 5);
	}

	[TestMethod]
	public void ReadListItemPropertyWithoutValue()
	{
		string source = ToCrLf("""
			- a:
			- b: 1
			""");
		AssertLysException(() => RunReader(source), "Missing value for the first property in a list item.", 2, 1);
	}

	[TestMethod]
	public void ReadListItemPropertyWithoutValueBeforeOutdent()
	{
		string source = ToCrLf("""
			list:
			  - a:
			b: 1
			""");
		AssertLysException(() => RunReader(source), "Missing value for the first property in a list item.", 3, 1);
	}

	[TestMethod]
	public void ReadListItemPropertyWithoutValueAtEof()
	{
		string source = ToCrLf("""
			- a:
			""");
		AssertLysException(() => RunReader(source), "Missing value for the first property in a list item.", 1, 5);
	}

	[TestMethod]
	public void ReadListItemPropertyWithAlignedObject()
	{
		string source = ToCrLf("""
			- a:
			  b: 1
			""");
		AssertLysException(() => RunReader(source), "Missing value for the first property in a list item.", 2, 1);
	}

	[TestMethod]
	public void ReadListItemPropertyWithLessIndentedObject()
	{
		string source = ToCrLf("""
			- a:
			 b: 1
			""");
		AssertLysException(() => RunReader(source), "Missing value for the first property in a list item.", 2, 1);
	}

	[TestMethod]
	public void GetInt8ForStringToken()
	{
		ExpectInvalidOperationException(source =>
		{
			var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());
			reader.Read();   // StartList
			reader.Read();   // StringValue
			reader.GetInt8();
		});
	}

	[TestMethod]
	public void GetUInt8ForStringToken()
	{
		ExpectInvalidOperationException(source =>
		{
			var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());
			reader.Read();   // StartList
			reader.Read();   // StringValue
			reader.GetUInt8();
		});
	}

	[TestMethod]
	public void GetInt16ForStringToken()
	{
		ExpectInvalidOperationException(source =>
		{
			var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());
			reader.Read();   // StartList
			reader.Read();   // StringValue
			reader.GetInt16();
		});
	}

	[TestMethod]
	public void GetUInt16ForStringToken()
	{
		ExpectInvalidOperationException(source =>
		{
			var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());
			reader.Read();   // StartList
			reader.Read();   // StringValue
			reader.GetUInt16();
		});
	}

	[TestMethod]
	public void GetInt32ForStringToken()
	{
		ExpectInvalidOperationException(source =>
		{
			var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());
			reader.Read();   // StartList
			reader.Read();   // StringValue
			reader.GetInt32();
		});
	}

	[TestMethod]
	public void GetUInt32ForStringToken()
	{
		ExpectInvalidOperationException(source =>
		{
			var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());
			reader.Read();   // StartList
			reader.Read();   // StringValue
			reader.GetUInt32();
		});
	}

	[TestMethod]
	public void GetInt64ForStringToken()
	{
		ExpectInvalidOperationException(source =>
		{
			var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());
			reader.Read();   // StartList
			reader.Read();   // StringValue
			reader.GetInt64();
		});
	}

	[TestMethod]
	public void GetUInt64ForStringToken()
	{
		ExpectInvalidOperationException(source =>
		{
			var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());
			reader.Read();   // StartList
			reader.Read();   // StringValue
			reader.GetUInt64();
		});
	}

	[TestMethod]
	public void GetSingleForStringToken()
	{
		ExpectInvalidOperationException(source =>
		{
			var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());
			reader.Read();   // StartList
			reader.Read();   // StringValue
			reader.GetSingle();
		});
	}

	[TestMethod]
	public void GetDoubleForStringToken()
	{
		ExpectInvalidOperationException(source =>
		{
			var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());
			reader.Read();   // StartList
			reader.Read();   // StringValue
			reader.GetDouble();
		});
	}

	[TestMethod]
	public void GetDecimalForStringToken()
	{
		ExpectInvalidOperationException(source =>
		{
			var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());
			reader.Read();   // StartList
			reader.Read();   // StringValue
			reader.GetDecimal();
		});
	}

	[TestMethod]
	public void GetBooleanForStringToken()
	{
		ExpectInvalidOperationException(source =>
		{
			var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());
			reader.Read();   // StartList
			reader.Read();   // StringValue
			reader.GetBoolean();
		});
	}

	[TestMethod]
	public void GetDateTimeForStringToken()
	{
		ExpectInvalidOperationException(source =>
		{
			var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());
			reader.Read();   // StartList
			reader.Read();   // StringValue
			reader.GetDateTime();
		});
	}

	[TestMethod]
	public void GetDateTimeOffsetForStringToken()
	{
		ExpectInvalidOperationException(source =>
		{
			var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());
			reader.Read();   // StartList
			reader.Read();   // StringValue
			reader.GetDateTimeOffset();
		});
	}

	[TestMethod]
	public void GetDateForStringToken()
	{
		ExpectInvalidOperationException(source =>
		{
			var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());
			reader.Read();   // StartList
			reader.Read();   // StringValue
			reader.GetDate();
		});
	}

	[TestMethod]
	public void GetTimeForStringToken()
	{
		ExpectInvalidOperationException(source =>
		{
			var reader = new Utf8LysReader(Encoding.UTF8.GetBytes(source), GetReaderOptions());
			reader.Read();   // StartList
			reader.Read();   // StringValue
			reader.GetTime();
		});
	}

	private static void ExpectInvalidOperationException(Action<string> action)
	{
		string source = ToCrLf("""
			- ""
			""");

		try
		{
			action(source);
		}
		catch (InvalidOperationException)
		{
			return;
		}
		catch (Exception ex)
		{
			Assert.Fail("Unexpected Exception was thrown. " + ex);
			return;
		}
		Assert.Fail("Expected InvalidOperationException was not thrown.");
	}

	private static void AssertLysException(Action action, string message, int lineNumber, int bytePositionInLine)
	{
		try
		{
			action();
		}
		catch (LysException ex)
		{
			Assert.IsTrue(ex.Message.StartsWith(message));
			Assert.AreEqual(lineNumber, ex.LineNumber);
			Assert.AreEqual(bytePositionInLine, ex.BytePositionInLine);
			return;
		}
		catch (Exception ex)
		{
			Assert.Fail("Unexpected Exception was thrown. " + ex);
			return;
		}
		Assert.Fail("Expected LysException was not thrown.");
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
