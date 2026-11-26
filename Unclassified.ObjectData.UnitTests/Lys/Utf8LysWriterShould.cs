using System.Globalization;
using System.Text;
using Unclassified.ObjectData.Lys;

namespace Unclassified.ObjectData.UnitTests.Lys;

/// <summary>
/// Shows the Lys text that Utf8LysWriter writes for each kind of value.
/// </summary>
[TestClass]
public class Utf8LysWriterShould
{
	[TestMethod]
	public async Task WriteComments()
	{
		var stream = new MemoryStream();
		var options = GetWriterOptions();
		options.NewLine = "\r\n";
		var writer = new Utf8LysWriter(stream, options);

		Assert.AreEqual(options, writer.Options);

		writer.StartObject();
		writer.WriteComment("Comment 1");
		writer.WriteComment(" Comment 2", onSeparateLine: true);
		writer.WriteComment("Comment 3", spacePrefix: "   ");
		writer.EndObjectOrList();
		writer.Flush();
		await writer.FlushAsync();

		string lys = Encoding.UTF8.GetString(stream.ToArray());
		Assert.AreEqual(ToCrLf("""
			#Comment 1
			# Comment 2
			   #Comment 3
			""", true), lys);
	}

	[TestMethod]
	public void WriteObjectWithSingleProperty()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, GetWriterOptions());

		writer.StartObject();
		writer.WriteStringProperty("key", "value");
		writer.EndObjectOrList();

		string lys = Encoding.UTF8.GetString(stream.ToArray());
		Assert.AreEqual(ToLf("""
			key: "value"
			""", true), lys);
	}

	[TestMethod]
	public void WriteObjectWithMultipleProperties()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, GetWriterOptions());

		Assert.AreEqual(0, writer.CurrentDepth);
		writer.StartObject();
		Assert.AreEqual(1, writer.LineNumber);
		Assert.AreEqual(1, writer.BytePositionInLine);
		Assert.AreEqual(1, writer.CurrentDepth);
		writer.WriteStringProperty("key1", "value1");
		Assert.AreEqual(1, writer.LineNumber);
		Assert.AreEqual(15, writer.BytePositionInLine);
		Assert.AreEqual(14, writer.BytesWritten);
		writer.WriteStringProperty("key2", "value2");
		Assert.AreEqual(29, writer.BytesWritten);
		writer.WriteComment("Comment 1");
		Assert.AreEqual(3, writer.LineNumber);
		Assert.AreEqual(1, writer.BytePositionInLine);
		writer.WriteStringProperty("key3", "value3");
		writer.EndObjectOrList();
		Assert.AreEqual(0, writer.CurrentDepth);

		string lys = Encoding.UTF8.GetString(stream.ToArray());
		Assert.AreEqual(ToLf("""
			key1: "value1"
			key2: "value2"#Comment 1
			key3: "value3"
			""", true), lys);
	}

	[TestMethod]
	public void WriteEscapedString()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, GetWriterOptions());

		writer.StartObject();
		writer.WriteStringProperty("key", "value\"\\\n\r\t");
		writer.EndObjectOrList();

		string lys = Encoding.UTF8.GetString(stream.ToArray());
		Assert.AreEqual(ToLf("""
			key: "value\"\\\n\r\t"
			""", true), lys);
	}

	[TestMethod]
	public void WriteRawString()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, GetWriterOptions());

		writer.StartObject();
		writer.WriteRawStringProperty("key", "line1\nline2\n  line3");
		writer.EndObjectOrList();

		string lys = Encoding.UTF8.GetString(stream.ToArray());
		Assert.AreEqual(ToLf("""
			key: |
			  line1
			  line2
			    line3
			""", true), lys);
	}

	[TestMethod]
	public void WriteAutoRawString()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, new()
		{
			NewLine = "\n",
			WriteMultiLineAsRawString = true
		});

		writer.StartObject();
		writer.WriteStringProperty("key", "line1\nline2\n  line3");
		writer.EndObjectOrList();

		string lys = Encoding.UTF8.GetString(stream.ToArray());
		Assert.AreEqual(ToLf("""
			key: |
			  line1
			  line2
			    line3
			""", true), lys);
	}

	[TestMethod]
	public void WriteRawStringNull()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, GetWriterOptions());

		writer.StartObject();
		writer.WriteRawStringProperty("key", null);
		writer.EndObjectOrList();

		string lys = Encoding.UTF8.GetString(stream.ToArray());
		Assert.AreEqual(ToLf("""
			key: null
			""", true), lys);
	}

	[TestMethod]
	[DataRow("a\nb", true)]
	[DataRow("a\nb", false)]
	[DataRow("a\nb\n", true)]
	[DataRow("a\nb  ", true)]
	[DataRow("a\n\nb", false)]
	[DataRow("a\r\nb", false)]
	[DataRow(" a\n b", true)]
	[DataRow("a\n b\n\t\n", false)]
	public void WriteMultiLineStringThatReadsBackUnchanged(string value, bool hasFollowingProperty)
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, new()
		{
			NewLine = "\n",
			WriteMultiLineAsRawString = true
		});

		writer.StartObject();
		writer.WriteStringProperty("key", value);
		if (hasFollowingProperty)
			writer.WriteStringProperty("next", "x");
		writer.EndObjectOrList();

		var reader = new Utf8LysReader(stream.ToArray(), new LysReaderOptions());
		string? readValue = null;
		while (reader.Read())
		{
			if (reader.TokenType is LysTokenType.StringValue or LysTokenType.RawStringValue)
			{
				readValue = reader.GetString();
				break;
			}
		}

		Assert.AreEqual(value, readValue);
	}

	[TestMethod]
	public void WriteIntegerNumber()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, GetWriterOptions());

		writer.StartObject();
		writer.WriteNumberProperty("key_zero", 0);
		writer.WriteNumberProperty("key_int", -12345);
		writer.WriteNumberProperty("key_uint", (uint)12345);
		writer.WriteNumberProperty("key_uint?", (uint?)12345);
		writer.WriteNumberProperty("key_uint?n", (uint?)null);
		writer.WriteNumberProperty("key_long", -1234567890123456789L);
		writer.WriteNumberProperty("key_long?", (long?)-1234567890123456789L);
		writer.WriteNumberProperty("key_long?n", (long?)null);
		writer.WriteNumberProperty("key_ulong", (ulong)1234567890123456789);
		writer.WriteNumberProperty("key_ulong?", (ulong?)1234567890123456789);
		writer.WriteNumberProperty("key_ulong?n", (ulong?)null);
		writer.EndObjectOrList();

		string lys = Encoding.UTF8.GetString(stream.ToArray());
		Assert.AreEqual(ToLf("""
			key_zero: 0
			key_int: -12345
			key_uint: 12345
			key_uint?: 12345
			key_uint?n: null
			key_long: -1234567890123456789
			key_long?: -1234567890123456789
			key_long?n: null
			key_ulong: 1234567890123456789
			key_ulong?: 1234567890123456789
			key_ulong?n: null
			""", true), lys);
	}

	[TestMethod]
	public void WriteDecimalNumber()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, GetWriterOptions());

		writer.StartObject();
		writer.WriteNumberProperty("key_double1", 123.456);
		writer.WriteNumberProperty("key_double2", 789.0);
		writer.WriteNumberProperty("key_double?", (double?)789.0);
		writer.WriteNumberProperty("key_double?n", (double?)null);
		writer.WriteNumberProperty("key_float", -12.34f);
		writer.WriteNumberProperty("key_float?", (float?)-12.34f);
		writer.WriteNumberProperty("key_float?n", (float?)null);
		writer.WriteNumberProperty("key_decimal", 12.3400m);
		writer.WriteNumberProperty("key_decimal?", (decimal?)12.3400m);
		writer.WriteNumberProperty("key_decimal?n", (decimal?)null);
		writer.EndObjectOrList();

		string lys = Encoding.UTF8.GetString(stream.ToArray());
		Assert.AreEqual(ToLf("""
			key_double1: 123.456
			key_double2: 789
			key_double?: 789
			key_double?n: null
			key_float: -12.34
			key_float?: -12.34
			key_float?n: null
			key_decimal: 12.34
			key_decimal?: 12.34
			key_decimal?n: null
			""", true), lys);
	}

	[TestMethod]
	[DataRow(' ', 2, "list:\n  - id: 1\n    n: 2\n  - 3\n")]
	[DataRow(' ', 4, "list:\n    -   id: 1\n        n: 2\n    -   3\n")]
	[DataRow(' ', 1, "list:\n - id: 1\n  n: 2\n - 3\n")]
	[DataRow('\t', 1, "list:\n\t-\tid: 1\n\t\tn: 2\n\t-\t3\n")]
	[DataRow('\t', 2, "list:\n\t\t-\t\tid: 1\n\t\t\t\tn: 2\n\t\t-\t\t3\n")]
	public void WriteListItemDashPaddedToIndentSize(
		char indentCharacter,
		int indentSize,
		string expectedLys)
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, new()
		{
			NewLine = "\n",
			IndentCharacter = indentCharacter,
			IndentSize = indentSize
		});

		writer.StartObject();
		writer.WritePropertyName("list");
		writer.StartList();
		writer.StartObject();
		writer.WriteNumberProperty("id", 1);
		writer.WriteNumberProperty("n", 2);
		writer.EndObjectOrList();
		writer.WriteNumberValue(3);
		writer.EndObjectOrList();
		writer.EndObjectOrList();

		string lys = Encoding.UTF8.GetString(stream.ToArray());
		Assert.AreEqual(expectedLys, lys);
	}

	[TestMethod]
	[DataRow(' ', 4)]
	[DataRow('\t', 1)]
	[DataRow('\t', 2)]
	public void WriteListWithPaddedDashThatReadsBack(char indentCharacter, int indentSize)
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, new()
		{
			NewLine = "\n",
			IndentCharacter = indentCharacter,
			IndentSize = indentSize
		});

		writer.StartObject();
		writer.WritePropertyName("list");
		writer.StartList();
		writer.StartObject();
		writer.WriteNumberProperty("id", 1);
		writer.WriteNumberProperty("n", 2);
		writer.EndObjectOrList();
		writer.WriteNumberValue(3);
		writer.EndObjectOrList();
		writer.EndObjectOrList();

		var reader = new Utf8LysReader(stream.ToArray(), new LysReaderOptions());
		var tokens = new List<(int CurrentDepth, LysTokenType TokenType)>();
		while (reader.Read())
		{
			tokens.Add((reader.CurrentDepth, reader.TokenType));
		}

		CollectionAssert.AreEqual(
			new List<(int CurrentDepth, LysTokenType TokenType)>
			{
				(1, LysTokenType.StartObject),
				(1, LysTokenType.PropertyName),
				(2, LysTokenType.StartList),
				(3, LysTokenType.StartObject),
				(3, LysTokenType.PropertyName),
				(3, LysTokenType.NumberValue),
				(3, LysTokenType.PropertyName),
				(3, LysTokenType.NumberValue),
				(2, LysTokenType.EndObjectOrList),
				(2, LysTokenType.NumberValue),
				(1, LysTokenType.EndObjectOrList),
				(0, LysTokenType.EndObjectOrList),
			},
			tokens);
	}

	[TestMethod]
	[DataRow(0.1, "0.1")]
	[DataRow(0.3, "0.3")]
	[DataRow(0.1 + 0.2, "0.30000000000000004")]
	[DataRow(1e-20, "0.00000000000000000001")]
	[DataRow(-1.5e-7, "-0.00000015")]
	[DataRow(1e15, "1000000000000000")]
	[DataRow(1.2345e20, "123450000000000000000")]
	[DataRow(-0.0, "-0")]
	public void WriteDoubleNumberWithShortestExactDigits(double value, string expectedText)
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, GetWriterOptions());

		writer.StartObject();
		writer.WriteNumberProperty("key", value);
		writer.EndObjectOrList();

		string lys = Encoding.UTF8.GetString(stream.ToArray());
		Assert.AreEqual($"key: {expectedText}\n", lys);
	}

	[TestMethod]
	[DataRow(-12.34f, "-12.34")]
	[DataRow(1e-7f, "0.0000001")]
	[DataRow(3.4028235e38f, "340282350000000000000000000000000000000")]
	public void WriteSingleNumberWithShortestExactDigits(float value, string expectedText)
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, GetWriterOptions());

		writer.StartObject();
		writer.WriteNumberProperty("key", value);
		writer.EndObjectOrList();

		string lys = Encoding.UTF8.GetString(stream.ToArray());
		Assert.AreEqual($"key: {expectedText}\n", lys);
	}

	[TestMethod]
	[DataRow(double.Epsilon)]
	[DataRow(double.MaxValue)]
	[DataRow(double.MinValue)]
	[DataRow(1.0 / 3)]
	[DataRow(-0.0)]
	public void WriteDoubleNumberThatReadsBackUnchanged(double value)
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, GetWriterOptions());

		writer.StartObject();
		writer.WriteNumberProperty("key", value);
		writer.EndObjectOrList();

		var reader = new Utf8LysReader(stream.ToArray(), new LysReaderOptions());
		reader.Read();   // StartObject
		reader.Read();   // PropertyName
		reader.Read();   // NumberValue
		double readValue = reader.GetDouble();

		Assert.AreEqual(
			BitConverter.DoubleToInt64Bits(value),
			BitConverter.DoubleToInt64Bits(readValue));
	}

	[TestMethod]
	[DataRow(float.Epsilon)]
	[DataRow(float.MaxValue)]
	[DataRow(float.MinValue)]
	[DataRow(1.0f / 3)]
	public void WriteSingleNumberThatReadsBackUnchanged(float value)
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, GetWriterOptions());

		writer.StartObject();
		writer.WriteNumberProperty("key", value);
		writer.EndObjectOrList();

		var reader = new Utf8LysReader(stream.ToArray(), new LysReaderOptions());
		reader.Read();   // StartObject
		reader.Read();   // PropertyName
		reader.Read();   // NumberValue
		float readValue = reader.GetSingle();

		Assert.AreEqual(BitConverter.SingleToInt32Bits(value), BitConverter.SingleToInt32Bits(readValue));
	}

	[TestMethod]
	[DataRow("0.000000000000001", "0.000000000000001")]
	[DataRow("-0.0000000000000000000000000001", "-0.0000000000000000000000000001")]
	[DataRow("1.234567890123456789", "1.234567890123456789")]
	[DataRow("79228162514264337593543950335", "79228162514264337593543950335")]
	[DataRow("100", "100")]
	[DataRow("100.500", "100.5")]
	public void WriteDecimalNumberWithAllDigits(string value, string expectedText)
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, GetWriterOptions());

		writer.StartObject();
		writer.WriteNumberProperty("key", decimal.Parse(value, CultureInfo.InvariantCulture));
		writer.EndObjectOrList();

		string lys = Encoding.UTF8.GetString(stream.ToArray());
		Assert.AreEqual($"key: {expectedText}\n", lys);
	}

	[TestMethod]
	public void WriteSingleNumberInfinityAndNaN()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, GetWriterOptions());

		writer.StartObject();
		writer.WriteNumberProperty("inf", float.PositiveInfinity);
		writer.WriteNumberProperty("ninf", float.NegativeInfinity);
		writer.WriteNumberProperty("nan", float.NaN);
		writer.EndObjectOrList();

		string lys = Encoding.UTF8.GetString(stream.ToArray());
		Assert.AreEqual(ToLf("""
			inf: .inf
			ninf: -.inf
			nan: .nan
			""", true), lys);
	}

	[TestMethod]
	public void WriteDoubleNumberInfinityAndNaN()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, GetWriterOptions());

		writer.StartObject();
		writer.WriteNumberProperty("inf", double.PositiveInfinity);
		writer.WriteNumberProperty("ninf", double.NegativeInfinity);
		writer.WriteNumberProperty("nan", double.NaN);
		writer.EndObjectOrList();

		string lys = Encoding.UTF8.GetString(stream.ToArray());
		Assert.AreEqual(ToLf("""
			inf: .inf
			ninf: -.inf
			nan: .nan
			""", true), lys);
	}

	[TestMethod]
	public void WriteBooleans()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, GetWriterOptions());

		writer.StartObject();
		writer.WriteBooleanProperty("key1", true);
		writer.WriteBooleanProperty("key1?", (bool?)true);
		writer.WriteBooleanProperty("key2", false);
		writer.WriteBooleanProperty("key2?", (bool?)false);
		writer.WriteBooleanProperty("key2?n", (bool?)null);
		writer.EndObjectOrList();

		string lys = Encoding.UTF8.GetString(stream.ToArray());
		Assert.AreEqual(ToLf("""
			key1: yes
			key1?: yes
			key2: no
			key2?: no
			key2?n: null
			""", true), lys);
	}

	[TestMethod]
	public void WriteNull()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, GetWriterOptions());

		writer.StartObject();
		writer.WriteNullProperty("key");
		writer.EndObjectOrList();

		string lys = Encoding.UTF8.GetString(stream.ToArray());
		Assert.AreEqual(ToLf("""
			key: null
			""", true), lys);
	}

	[TestMethod]
	public void WriteDateTime()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, GetWriterOptions());

		writer.StartObject();
		writer.WriteDateTimeProperty("key1", new DateTime(2024, 7, 31, 23, 58, 0));
		writer.WriteDateTimeProperty("key2", new DateTime(2024, 7, 31, 23, 58, 59));
		writer.WriteComment(" Comment 1", spacePrefix: "   ");
		writer.WriteDateTimeProperty("key3", new DateTime(2024, 7, 31, 23, 58, 59, 123));
		writer.WriteDateTimeProperty("key4", new DateTime(2024, 7, 31, 23, 58, 59, 123, 450));
		writer.WriteDateTimeProperty("key5", new DateTime(2024, 7, 31, 23, 58, 59, 123, 456));
		writer.WriteDateTimeProperty("key5?", (DateTime?)new DateTime(2024, 7, 31, 23, 58, 59, 123, 456));
		writer.WriteDateTimeProperty("key5?n", (DateTime?)null);
		writer.EndObjectOrList();

		string lys = Encoding.UTF8.GetString(stream.ToArray());
		Assert.AreEqual(ToLf("""
			key1: 2024-07-31T23:58
			key2: 2024-07-31T23:58:59   # Comment 1
			key3: 2024-07-31T23:58:59.123
			key4: 2024-07-31T23:58:59.12345
			key5: 2024-07-31T23:58:59.123456
			key5?: 2024-07-31T23:58:59.123456
			key5?n: null
			""", true), lys);
	}

	[TestMethod]
	public void WriteUtcDateTimeWithZone()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, GetWriterOptions());

		writer.StartObject();
		writer.WriteDateTimeProperty("key", new DateTime(2024, 7, 31, 23, 58, 0, DateTimeKind.Utc));
		writer.EndObjectOrList();

		string lys = Encoding.UTF8.GetString(stream.ToArray());
		Assert.AreEqual("key: 2024-07-31T23:58Z\n", lys);
	}

	[TestMethod]
	public void WriteLocalDateTimeAsSameInstant()
	{
		var localDateTime = new DateTime(2024, 7, 31, 23, 58, 0, DateTimeKind.Local);
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, GetWriterOptions());

		writer.StartObject();
		writer.WriteDateTimeProperty("key", localDateTime);
		writer.EndObjectOrList();

		var reader = new Utf8LysReader(stream.ToArray(), new LysReaderOptions());
		reader.Read();   // StartObject
		reader.Read();   // PropertyName
		reader.Read();   // DateTimeOffsetValue
		Assert.AreEqual(LysTokenType.DateTimeOffsetValue, reader.TokenType);
		Assert.AreEqual(new DateTimeOffset(localDateTime), reader.GetDateTimeOffset());
	}

	[TestMethod]
	public void WriteLocalDateTimeWithNumericOffset()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, GetWriterOptions());

		writer.StartObject();
		writer.WriteDateTimeProperty("key", new DateTime(2024, 7, 31, 23, 58, 0, DateTimeKind.Local));
		writer.EndObjectOrList();

		// Also in a local time zone without offset, which "Z" would make unreadable as local
		string lys = Encoding.UTF8.GetString(stream.ToArray());
		Assert.MatchesRegex(@"^key: 2024-07-31T23:58[+-][0-9]{2}:[0-9]{2}\n\z", lys);
	}

	[TestMethod]
	public void WriteRawStringInList()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, GetWriterOptions());

		writer.StartList();
		writer.WriteRawStringValue("line1\nline2");
		writer.WriteNumberValue(2);
		writer.EndObjectOrList();

		string lys = Encoding.UTF8.GetString(stream.ToArray());
		Assert.AreEqual(ToLf("""
			- |
			  line1
			  line2
			- 2
			""", true), lys);
	}

	[TestMethod]
	public void WriteDateTimeWithOffset()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, GetWriterOptions());

		writer.StartObject();
		writer.WriteDateTimeOffsetProperty("key1", new DateTimeOffset(2024, 7, 31, 23, 58, 0, TimeSpan.FromHours(2)));
		writer.WriteDateTimeOffsetProperty("key2", new DateTimeOffset(2024, 7, 31, 23, 58, 0, TimeSpan.FromHours(-12.5)));
		writer.WriteDateTimeOffsetProperty("key3", new DateTimeOffset(2024, 7, 31, 23, 58, 59, 123, 400, TimeSpan.Zero));
		writer.WriteDateTimeOffsetProperty("key4", (DateTimeOffset?)new DateTimeOffset(2024, 7, 31, 23, 58, 59, 123, 400, TimeSpan.Zero));
		writer.WriteDateTimeOffsetProperty("key5", (DateTimeOffset?)null);
		writer.EndObjectOrList();

		string lys = Encoding.UTF8.GetString(stream.ToArray());
		Assert.AreEqual(ToLf("""
			key1: 2024-07-31T23:58+02:00
			key2: 2024-07-31T23:58-12:30
			key3: 2024-07-31T23:58:59.1234Z
			key4: 2024-07-31T23:58:59.1234Z
			key5: null
			""", true), lys);
	}

	[TestMethod]
	public void WriteDate()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, GetWriterOptions());

		writer.StartObject();
		writer.WriteDateProperty("key", new DateOnly(2024, 7, 31));
		writer.WriteDateProperty("key?", (DateOnly?)new DateOnly(2024, 7, 31));
		writer.WriteDateProperty("key?n", (DateOnly?)null);
		writer.EndObjectOrList();

		string lys = Encoding.UTF8.GetString(stream.ToArray());
		Assert.AreEqual(ToLf("""
			key: 2024-07-31
			key?: 2024-07-31
			key?n: null
			""", true), lys);
	}

	[TestMethod]
	public void WriteTime()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, GetWriterOptions());

		writer.StartObject();
		writer.WriteTimeProperty("key1", new TimeOnly(23, 58, 0));
		writer.WriteTimeProperty("key2", new TimeOnly(23, 58, 59));
		writer.WriteTimeProperty("key3", new TimeOnly(23, 58, 59, 123));
		writer.WriteComment(" Comment 1", onSeparateLine: true);
		writer.WriteTimeProperty("key4", new TimeOnly(23, 58, 59, 123, 450));
		writer.WriteTimeProperty("key5", new TimeOnly(23, 58, 59, 123, 456));
		writer.WriteTimeProperty("key5?", (TimeOnly?)new TimeOnly(23, 58, 59, 123, 456));
		writer.WriteTimeProperty("key5?n", (TimeOnly?)null);
		writer.EndObjectOrList();

		string lys = Encoding.UTF8.GetString(stream.ToArray());
		Assert.AreEqual(ToLf("""
			key1: 23:58
			key2: 23:58:59
			key3: 23:58:59.123
			# Comment 1
			key4: 23:58:59.12345
			key5: 23:58:59.123456
			key5?: 23:58:59.123456
			key5?n: null
			""", true), lys);
	}

	[TestMethod]
	public void WriteListWithSingleItem()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, GetWriterOptions());

		writer.StartList();
		writer.WriteStringValue("value");
		writer.EndObjectOrList();

		string lys = Encoding.UTF8.GetString(stream.ToArray());
		Assert.AreEqual(ToLf("""
			- "value"
			""", true), lys);
	}

	[TestMethod]
	public void WriteListWithMultipleItems()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, GetWriterOptions());

		writer.StartList();
		writer.WriteStringValue("value1");
		writer.WriteStringValue("value2");
		writer.WriteStringValue("value3");
		writer.EndObjectOrList();

		string lys = Encoding.UTF8.GetString(stream.ToArray());
		Assert.AreEqual(ToLf("""
			- "value1"
			- "value2"
			- "value3"
			""", true), lys);
	}

	[TestMethod]
	public void WriteListInObject()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, GetWriterOptions());

		writer.StartObject();
		writer.WritePropertyName("list");
		writer.StartList();
		writer.WriteStringValue("value1");
		writer.WriteStringValue("value2");
		writer.WriteStringValue("value3");
		writer.EndObjectOrList();
		writer.EndObjectOrList();

		string lys = Encoding.UTF8.GetString(stream.ToArray());
		Assert.AreEqual(ToLf("""
			list:
			  - "value1"
			  - "value2"
			  - "value3"
			""", true), lys);
	}

	[TestMethod]
	public void WriteListInList()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, GetWriterOptions());

		writer.StartList();
		writer.StartList();
		writer.WriteStringValue("value1");
		writer.WriteStringValue("value2");
		writer.WriteStringValue("value3");
		writer.EndObjectOrList();
		writer.EndObjectOrList();

		string lys = Encoding.UTF8.GetString(stream.ToArray());
		Assert.AreEqual(ToLf("""
			- - "value1"
			  - "value2"
			  - "value3"
			""", true), lys);
	}

	[TestMethod]
	public void WriteListInListInList()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, GetWriterOptions());

		writer.StartList();
		writer.StartList();
		writer.StartList();
		writer.WriteStringValue("value1");
		writer.WriteStringValue("value2");
		writer.EndObjectOrList();
		writer.StartList();
		writer.WriteStringValue("value3");
		writer.EndObjectOrList();
		writer.EndObjectOrList();
		writer.WriteStringValue("value4");
		writer.EndObjectOrList();

		string lys = Encoding.UTF8.GetString(stream.ToArray());
		Assert.AreEqual(ToLf("""
			- - - "value1"
			    - "value2"
			  - - "value3"
			- "value4"
			""", true), lys);
	}

	[TestMethod]
	public void WriteObjectInList()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, GetWriterOptions());

		writer.StartList();
		writer.StartObject();
		writer.WriteStringProperty("key1", "value1");
		writer.WriteStringProperty("key2", "value2");
		writer.WriteStringProperty("key3", "value3");
		writer.EndObjectOrList();
		writer.EndObjectOrList();

		string lys = Encoding.UTF8.GetString(stream.ToArray());
		Assert.AreEqual(ToLf("""
			- key1: "value1"
			  key2: "value2"
			  key3: "value3"
			""", true), lys);
	}

	[TestMethod]
	public void WriteObjectInObject()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, GetWriterOptions());

		writer.StartObject();
		writer.WritePropertyName("parent");
		writer.StartObject();
		writer.WriteStringProperty("key1", "value1");
		writer.WriteStringProperty("key2", "value2");
		writer.WriteStringProperty("key3", "value3");
		writer.EndObjectOrList();
		writer.EndObjectOrList();

		string lys = Encoding.UTF8.GetString(stream.ToArray());
		Assert.AreEqual(ToLf("""
			parent:
			  key1: "value1"
			  key2: "value2"
			  key3: "value3"
			""", true), lys);
	}

	[TestMethod]
	public void WriteObjectInObjectInObject()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, GetWriterOptions());

		writer.StartObject();
		writer.WritePropertyName("parent");
		writer.StartObject();
		writer.WritePropertyName("child");
		writer.StartObject();
		writer.WriteStringProperty("key1", "value1");
		writer.WriteStringProperty("key2", "value2");
		writer.EndObjectOrList();
		writer.EndObjectOrList();
		writer.EndObjectOrList();

		string lys = Encoding.UTF8.GetString(stream.ToArray());
		Assert.AreEqual(ToLf("""
			parent:
			  child:
			    key1: "value1"
			    key2: "value2"
			""", true), lys);
	}

	[TestMethod]
	public void WriteObjectInListInObject()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, GetWriterOptions());

		writer.StartObject();
		writer.WritePropertyName("parent");
		writer.StartList();
		writer.StartObject();
		writer.WriteStringProperty("key1", "value1");
		writer.WriteStringProperty("key2", "value2");
		writer.EndObjectOrList();
		writer.EndObjectOrList();
		writer.EndObjectOrList();

		string lys = Encoding.UTF8.GetString(stream.ToArray());
		Assert.AreEqual(ToLf("""
			parent:
			  - key1: "value1"
			    key2: "value2"
			""", true), lys);
	}

	[TestMethod]
	public void WriteEmptyList()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, GetWriterOptions());

		writer.StartObject();
		writer.WritePropertyName("list");
		writer.StartList();
		writer.EndObjectOrList();
		writer.EndObjectOrList();

		string lys = Encoding.UTF8.GetString(stream.ToArray());
		Assert.AreEqual(ToLf("""
			list:
			""", true), lys);
	}

	[TestMethod]
	public void WriteEmptyObject()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, GetWriterOptions());

		writer.StartObject();
		writer.WritePropertyName("obj");
		writer.StartObject();
		writer.EndObjectOrList();
		writer.WritePropertyName("obj2");
		writer.StartObject();
		writer.EndObjectOrList();
		writer.EndObjectOrList();

		string lys = Encoding.UTF8.GetString(stream.ToArray());
		Assert.AreEqual(ToLf("""
			obj:
			obj2:
			""", true), lys);
	}

	private static LysWriterOptions GetWriterOptions() => new()
	{
		NewLine = "\n",
	};

	private static string ToCrLf(string str, bool addFinal = false)
	{
		str = str.Replace("\r", "").Replace("\n", "\r\n");
		if (addFinal && !str.EndsWith("\r\n"))
			str += "\r\n";
		return str;
	}

	private static string ToLf(string str, bool addFinal = false)
	{
		str = str.Replace("\r", "");
		if (addFinal && !str.EndsWith('\n'))
			str += "\n";
		return str;
	}
}
