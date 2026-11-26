using System.Globalization;
using System.Text;

namespace Unclassified.ObjectData.Lys;

public class Utf8LysWriter
{
	private enum State
	{
		Start,
		AfterPropertyName,
		AfterValue
	}

	private readonly Stream outputStream;
	private readonly LysWriterOptions options;
	private readonly byte[] newLine;

	private int lineNumber;
	private int lineStartIndex;
	private int written;
	private State state;
	private readonly bool[] levels;   // false: object, true: list
	private int usedLevels;
	private int pendingListStarts;

	public Utf8LysWriter(Stream outputStream, LysWriterOptions options)
	{
		this.outputStream = outputStream;
		this.options = options;

		newLine = Encoding.UTF8.GetBytes(options.NewLine);
		levels = new bool[options.MaxDepth];
	}

	public LysWriterOptions Options => options;

	public int BytesWritten => written;

	public int LineNumber => lineNumber + 1;

	public int BytePositionInLine => written - lineStartIndex + 1;

	public int CurrentDepth => usedLevels;

	private bool IsAtBeginningOfLine => written == lineStartIndex;

	private bool IsInObject => usedLevels > 0 && !levels[usedLevels - 1];

	private bool IsInList => usedLevels > 0 && levels[usedLevels - 1];

	public void WriteNewLine()
	{
		outputStream.Write(newLine);
		written += newLine.Length;
		lineNumber++;
		lineStartIndex = written;
		state = State.Start;
		pendingListStarts = 0;
	}

	public void WriteComment(string comment, string? spacePrefix = null, bool onSeparateLine = false)
	{
		// The reader ends a comment at the line break, so the rest would be read as data
		if (comment.IndexOfAny(['\r', '\n']) != -1)
			throw new ArgumentException("Comments cannot contain line breaks.", nameof(comment));
		if (!IsAtBeginningOfLine && onSeparateLine)
		{
			WriteNewLine();
		}
		if (!string.IsNullOrEmpty(spacePrefix))
		{
			if (!string.IsNullOrWhiteSpace(spacePrefix))
				throw new ArgumentException("Only whitespace allowed.", nameof(spacePrefix));
			WriteText(spacePrefix);
		}
		WriteChar('#');
		WriteText(comment);
		WriteNewLine();
	}

	public void StartObject()
	{
		if (usedLevels >= levels.Length)
			throw new InvalidOperationException("Nesting too deep.");

		if (IsInObject)
		{
			if (state == State.Start)
				throw new InvalidOperationException("Property name required.");
			if (state == State.AfterValue)
				throw new InvalidOperationException("Value already written.");
		}
		else if (IsInList)
		{
			pendingListStarts++;
		}

		if (!IsAtBeginningOfLine)
			WriteNewLine();

		levels[usedLevels] = false;
		usedLevels++;
	}

	public void StartList()
	{
		if (usedLevels >= levels.Length)
			throw new InvalidOperationException("Nesting too deep.");

		if (IsInObject)
		{
			if (state == State.Start)
				throw new InvalidOperationException("Property name required.");
			if (state == State.AfterValue)
				throw new InvalidOperationException("Value already written.");
		}
		else if (IsInList)
		{
			pendingListStarts++;
		}

		if (!IsAtBeginningOfLine)
			WriteNewLine();

		levels[usedLevels] = true;
		usedLevels++;
	}

	public void EndObjectOrList()
	{
		if (usedLevels <= 0)
			throw new InvalidOperationException("No object or list exists.");
		usedLevels--;

		if (!IsAtBeginningOfLine)
			WriteNewLine();
	}

	public void WritePropertyName(string propertyName)
	{
		if (propertyName.IndexOfAny([':', '"', '|', '#', '\r', '\n']) != -1)
			throw new ArgumentException("Invalid characters in property names.");
		// Utf8LysReader skips and trims these, so the name would not be read back unchanged
		if (propertyName.Trim(' ', '\t').Length != propertyName.Length)
			throw new ArgumentException("Property names cannot start or end with a space or tab.", nameof(propertyName));
		if (!IsInObject)
			throw new InvalidOperationException("No object started.");
		if (state == State.AfterPropertyName)
			throw new InvalidOperationException("Invalid operation after writing a property name.");

		if (state == State.AfterValue && !IsAtBeginningOfLine)
			WriteNewLine();

		WriteIndentation();
		WriteText(propertyName);
		WriteChar(':');
		state = State.AfterPropertyName;
	}

	public void WriteStringValue(string value)
	{
		if (options.WriteMultiLineAsRawString && value.Contains('\n'))
		{
			WriteRawStringValue(value);
			return;
		}
		WriteQuotedStringValue(value);
	}

	public void WriteStringProperty(string propertyName, string? value)
	{
		WritePropertyName(propertyName);
		if (value != null)
			WriteStringValue(value);
		else
			WriteNullValue();
	}

	/// <summary>
	/// Writes a string value as raw string, or as quoted string if the reader could not read it
	/// back unchanged from a raw string.
	/// </summary>
	/// <remarks>
	/// The reader drops the trailing empty lines and the last line break of a raw string, and
	/// trims the common indentation of all lines, so a value that ends with a space, tab or line
	/// break, or whose lines all start with a space or tab, is written as quoted string.
	/// </remarks>
	public void WriteRawStringValue(string value)
	{
		if (!CanReadBackFromRawString(value))
		{
			WriteQuotedStringValue(value);
			return;
		}
		PrepareWriteValue();
		WriteChar('|');
		WriteNewLine();
		string indentation = new(options.IndentCharacter, options.IndentSize * usedLevels);
		WriteText(indentation + value.Replace("\n", "\n" + indentation));
		lineNumber += value.Count(c => c == '\n');
		WriteNewLine();
		state = State.AfterValue;
	}

	public void WriteRawStringProperty(string propertyName, string? value)
	{
		WritePropertyName(propertyName);
		if (value != null)
			WriteRawStringValue(value);
		else
			WriteNullValue();
	}

	public void WriteNumberValue(int value)
	{
		PrepareWriteValue();
		WriteText(value.ToString(CultureInfo.InvariantCulture));
		state = State.AfterValue;
	}

	public void WriteNumberProperty(string propertyName, int value)
	{
		WritePropertyName(propertyName);
		WriteNumberValue(value);
	}

	public void WriteNumberProperty(string propertyName, int? value)
	{
		WritePropertyName(propertyName);
		if (value != null)
			WriteNumberValue(value.Value);
		else
			WriteNullValue();
	}

	public void WriteNumberValue(uint value)
	{
		PrepareWriteValue();
		WriteText(value.ToString(CultureInfo.InvariantCulture));
		state = State.AfterValue;
	}

	public void WriteNumberProperty(string propertyName, uint value)
	{
		WritePropertyName(propertyName);
		WriteNumberValue(value);
	}

	public void WriteNumberProperty(string propertyName, uint? value)
	{
		WritePropertyName(propertyName);
		if (value != null)
			WriteNumberValue(value.Value);
		else
			WriteNullValue();
	}

	public void WriteNumberValue(long value)
	{
		PrepareWriteValue();
		WriteText(value.ToString(CultureInfo.InvariantCulture));
		state = State.AfterValue;
	}

	public void WriteNumberProperty(string propertyName, long value)
	{
		WritePropertyName(propertyName);
		WriteNumberValue(value);
	}

	public void WriteNumberProperty(string propertyName, long? value)
	{
		WritePropertyName(propertyName);
		if (value != null)
			WriteNumberValue(value.Value);
		else
			WriteNullValue();
	}

	public void WriteNumberValue(ulong value)
	{
		PrepareWriteValue();
		WriteText(value.ToString(CultureInfo.InvariantCulture));
		state = State.AfterValue;
	}

	public void WriteNumberProperty(string propertyName, ulong value)
	{
		WritePropertyName(propertyName);
		WriteNumberValue(value);
	}

	public void WriteNumberProperty(string propertyName, ulong? value)
	{
		WritePropertyName(propertyName);
		if (value != null)
			WriteNumberValue(value.Value);
		else
			WriteNullValue();
	}

	public void WriteNumberValue(float value)
	{
		PrepareWriteValue();
		if (float.IsPositiveInfinity(value))
		{
			WriteText(".inf"u8);
		}
		else if (float.IsNegativeInfinity(value))
		{
			WriteText("-.inf"u8);
		}
		else if (float.IsNaN(value))
		{
			WriteText(".nan"u8);
		}
		else
		{
			WriteText(ToPlainDecimal(value.ToString("R", CultureInfo.InvariantCulture)));
		}
		state = State.AfterValue;
	}

	public void WriteNumberProperty(string propertyName, float value)
	{
		WritePropertyName(propertyName);
		WriteNumberValue(value);
	}

	public void WriteNumberProperty(string propertyName, float? value)
	{
		WritePropertyName(propertyName);
		if (value != null)
			WriteNumberValue(value.Value);
		else
			WriteNullValue();
	}

	public void WriteNumberValue(double value)
	{
		PrepareWriteValue();
		if (double.IsPositiveInfinity(value))
		{
			WriteText(".inf"u8);
		}
		else if (double.IsNegativeInfinity(value))
		{
			WriteText("-.inf"u8);
		}
		else if (double.IsNaN(value))
		{
			WriteText(".nan"u8);
		}
		else
		{
			WriteText(ToPlainDecimal(value.ToString("R", CultureInfo.InvariantCulture)));
		}
		state = State.AfterValue;
	}

	public void WriteNumberProperty(string propertyName, double value)
	{
		WritePropertyName(propertyName);
		WriteNumberValue(value);
	}

	public void WriteNumberProperty(string propertyName, double? value)
	{
		WritePropertyName(propertyName);
		if (value != null)
			WriteNumberValue(value.Value);
		else
			WriteNullValue();
	}

	public void WriteNumberValue(decimal value)
	{
		PrepareWriteValue();
		// The default decimal format never uses exponential format and keeps all digits
		string text = value.ToString(CultureInfo.InvariantCulture);
		if (text.Contains('.'))
			text = text.TrimEnd('0').TrimEnd('.');
		WriteText(text);
		state = State.AfterValue;
	}

	public void WriteNumberProperty(string propertyName, decimal value)
	{
		WritePropertyName(propertyName);
		WriteNumberValue(value);
	}

	public void WriteNumberProperty(string propertyName, decimal? value)
	{
		WritePropertyName(propertyName);
		if (value != null)
			WriteNumberValue(value.Value);
		else
			WriteNullValue();
	}

	public void WriteBooleanValue(bool value)
	{
		PrepareWriteValue();
		WriteText(value ? "yes"u8 : "no"u8);
		state = State.AfterValue;
	}

	public void WriteBooleanProperty(string propertyName, bool value)
	{
		WritePropertyName(propertyName);
		WriteBooleanValue(value);
	}

	public void WriteBooleanProperty(string propertyName, bool? value)
	{
		WritePropertyName(propertyName);
		if (value != null)
			WriteBooleanValue(value.Value);
		else
			WriteNullValue();
	}

	/// <summary>
	/// Writes a date and time value, with its zone unless its kind is
	/// <see cref="DateTimeKind.Unspecified"/>.
	/// </summary>
	/// <remarks>
	/// A UTC value is written with "Z" and a local value with the offset of the local time zone at
	/// that time, so it reads back as the same instant.
	/// </remarks>
	public void WriteDateTimeValue(DateTime value)
	{
		if (value.Kind != DateTimeKind.Unspecified)
		{
			WriteDateTimeOffsetValue(new DateTimeOffset(value));
			return;
		}

		string timeFormat =
			value.Ticks % TimeSpan.TicksPerSecond != 0 ? "HH:mm:ss.FFFFFFF" :
			value.Second > 0 ? "HH:mm:ss" :
			"HH:mm";
		PrepareWriteValue();
		WriteText(value.ToString("yyyy-MM-dd'T'" + timeFormat, CultureInfo.InvariantCulture));
		state = State.AfterValue;
	}

	public void WriteDateTimeProperty(string propertyName, DateTime value)
	{
		WritePropertyName(propertyName);
		WriteDateTimeValue(value);
	}

	public void WriteDateTimeProperty(string propertyName, DateTime? value)
	{
		WritePropertyName(propertyName);
		if (value != null)
			WriteDateTimeValue(value.Value);
		else
			WriteNullValue();
	}

	public void WriteDateTimeOffsetValue(DateTimeOffset value)
	{
		string timeFormat =
			value.Ticks % TimeSpan.TicksPerSecond != 0 ? "HH:mm:ss.FFFFFFF" :
			value.Second > 0 ? "HH:mm:ss" :
			"HH:mm";
		PrepareWriteValue();
		WriteText(value.ToString("yyyy-MM-dd'T'" + timeFormat, CultureInfo.InvariantCulture));
		if (value.Offset == TimeSpan.Zero)
			WriteChar('Z');
		else
			WriteText(value.ToString("%K", CultureInfo.InvariantCulture));
		state = State.AfterValue;
	}

	public void WriteDateTimeOffsetProperty(string propertyName, DateTimeOffset value)
	{
		WritePropertyName(propertyName);
		WriteDateTimeOffsetValue(value);
	}

	public void WriteDateTimeOffsetProperty(string propertyName, DateTimeOffset? value)
	{
		WritePropertyName(propertyName);
		if (value != null)
			WriteDateTimeOffsetValue(value.Value);
		else
			WriteNullValue();
	}

	public void WriteDateValue(DateOnly value)
	{
		PrepareWriteValue();
		WriteText(value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
		state = State.AfterValue;
	}

	public void WriteDateProperty(string propertyName, DateOnly value)
	{
		WritePropertyName(propertyName);
		WriteDateValue(value);
	}

	public void WriteDateProperty(string propertyName, DateOnly? value)
	{
		WritePropertyName(propertyName);
		if (value != null)
			WriteDateValue(value.Value);
		else
			WriteNullValue();
	}

	public void WriteTimeValue(TimeOnly value)
	{
		string timeFormat =
			value.Ticks % TimeSpan.TicksPerSecond != 0 ? "HH:mm:ss.FFFFFFF" :
			value.Second > 0 ? "HH:mm:ss" :
			"HH:mm";
		PrepareWriteValue();
		WriteText(value.ToString(timeFormat, CultureInfo.InvariantCulture));
		state = State.AfterValue;
	}

	public void WriteTimeProperty(string propertyName, TimeOnly value)
	{
		WritePropertyName(propertyName);
		WriteTimeValue(value);
	}

	public void WriteTimeProperty(string propertyName, TimeOnly? value)
	{
		WritePropertyName(propertyName);
		if (value != null)
			WriteTimeValue(value.Value);
		else
			WriteNullValue();
	}

	public void WriteNullValue()
	{
		PrepareWriteValue();
		WriteText("null"u8);
		state = State.AfterValue;
	}

	public void WriteNullProperty(string propertyName)
	{
		WritePropertyName(propertyName);
		WriteNullValue();
	}

	public void Flush()
	{
		outputStream.Flush();
	}

	public Task FlushAsync(CancellationToken cancellationToken = default)
	{
		return outputStream.FlushAsync(cancellationToken);
	}

	private void PrepareWriteValue()
	{
		if (usedLevels == 0)
			throw new InvalidOperationException("No object or list started.");
		if (IsInObject)
		{
			if (state == State.Start)
				throw new InvalidOperationException("Property name required.");
			if (state == State.AfterValue)
				throw new InvalidOperationException("Value already written.");
		}

		if (IsInList)
		{
			if (!IsAtBeginningOfLine)
				WriteNewLine();
			WriteIndentation();
			WriteListDash();
		}
		else if (state == State.AfterPropertyName)
		{
			WriteChar(' ');
		}
	}

	private void WriteQuotedStringValue(string value)
	{
		PrepareWriteValue();
		WriteChar('"');
		WriteText(EscapeString(value));
		WriteChar('"');
		state = State.AfterValue;
	}

	private void WriteChar(char ch)
	{
		outputStream.WriteByte((byte)ch);
		written++;
	}

	private void WriteText(string text)
	{
		byte[] bytes = Encoding.UTF8.GetBytes(text);
		outputStream.Write(bytes);
		written += bytes.Length;
	}

	private void WriteText(ReadOnlySpan<byte> utf8Bytes)
	{
		outputStream.Write(utf8Bytes);
		written += utf8Bytes.Length;
	}

	private void WriteIndentation()
	{
		for (int i = 0; i < usedLevels - 1 - pendingListStarts; i++)
		{
			for (int j = 0; j < options.IndentSize; j++)
			{
				outputStream.WriteByte((byte)options.IndentCharacter);
				written++;
			}
		}
		for (int i = 0; i < pendingListStarts; i++)
		{
			WriteListDash();
		}
		pendingListStarts = 0;
	}

	/// <summary>
	/// Writes the dash of a list item, padded to take the width of one indentation level.
	/// </summary>
	/// <remarks>
	/// The padding aligns the item's content with the lines of the item's object below it. A tab
	/// after the dash moves to the next tab stop, so tabs need the full indent size, while spaces
	/// need one less for the dash. The reader accepts any whitespace after the dash.
	/// </remarks>
	private void WriteListDash()
	{
		int paddingLength = options.IndentCharacter == '\t' ?
			options.IndentSize :
			options.IndentSize - 1;
		paddingLength = Math.Max(paddingLength, 1);
		outputStream.WriteByte((byte)'-');
		for (int i = 0; i < paddingLength; i++)
		{
			outputStream.WriteByte((byte)options.IndentCharacter);
		}
		written += 1 + paddingLength;
	}

	/// <summary>
	/// Indicates whether the reader returns the value unchanged when it is written as raw string.
	/// </summary>
	/// <remarks>
	/// This must match the trimming in <see cref="Utf8LysReader"/> (<c>RawStringValueEnd</c> and
	/// <c>GetLeastIndentation</c>).
	/// </remarks>
	private static bool CanReadBackFromRawString(string value)
	{
		if (value.Length == 0 || value[^1] is ' ' or '\t' or '\n' or '\r')
			return false;
		foreach (string line in value.Split('\n'))
		{
			if (line.Length == 0 || line[0] is not (' ' or '\t'))
				return true;
		}
		return false;
	}

	/// <summary>
	/// Converts a number in round-trip format to plain decimal notation with the same digits.
	/// </summary>
	/// <remarks>
	/// The round-trip format ("R") gives the shortest digits that parse back to the same binary
	/// value, but uses exponential notation for very small and very large values, which Lys does
	/// not allow. Moving the decimal point keeps the digits, so the value stays exact.
	/// </remarks>
	/// <param name="roundTripText">A finite number formatted with "R" and the invariant culture.</param>
	private static string ToPlainDecimal(string roundTripText)
	{
		int exponentIndex = roundTripText.IndexOf('E');
		if (exponentIndex == -1)
			return roundTripText;

		string exponentText = roundTripText[(exponentIndex + 1)..];
		int exponent = int.Parse(exponentText, CultureInfo.InvariantCulture);
		string mantissa = roundTripText[..exponentIndex];
		bool isNegative = mantissa.StartsWith('-');
		if (isNegative)
			mantissa = mantissa[1..];

		int pointIndex = mantissa.IndexOf('.');
		int integerDigitCount = pointIndex != -1 ? pointIndex : mantissa.Length;
		string digits = mantissa.Replace(".", "");
		int newPointIndex = integerDigitCount + exponent;

		string plain =
			newPointIndex <= 0 ? "0." + new string('0', -newPointIndex) + digits :
			newPointIndex >= digits.Length ? digits + new string('0', newPointIndex - digits.Length) :
			digits[..newPointIndex] + "." + digits[newPointIndex..];
		return isNegative ? "-" + plain : plain;
	}

	private static string EscapeString(string str)
	{
		if (str.IndexOfAny(['\\', '"', '\n', '\r', '\t']) == -1)
			return str;

		var sb = new StringBuilder((int)(str.Length * 1.1));
		foreach (char ch in str)
		{
			sb.Append(ch switch
			{
				'\\' => "\\\\",
				'"' => "\\\"",
				'\n' => "\\n",
				'\r' => "\\r",
				'\t' => "\\t",
				_ => ch.ToString()
			});
		}
		return sb.ToString();
	}
}
