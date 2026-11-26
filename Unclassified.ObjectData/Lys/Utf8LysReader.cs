using System.Buffers;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;

namespace Unclassified.ObjectData.Lys;

// Lys: Like YAML simplified (also Norwegian for "light")

/// <summary>
/// Reads UTF-8 encoded Lys text token by token, like <see cref="System.Text.Json.Utf8JsonReader"/>
/// reads JSON.
/// </summary>
/// <remarks>
/// <para>
/// Call <see cref="Read"/> to move to the next token, then check <see cref="TokenType"/> and get
/// its value with one of the <c>Get…</c> methods. The document is an object or a list, which is
/// returned as <see cref="LysTokenType.StartObject"/> or <see cref="LysTokenType.StartList"/>, and
/// ends with <see cref="LysTokenType.EndObjectOrList"/>. An empty document has no tokens.
/// </para>
/// <para>
/// The <c>Get…</c> methods throw an <see cref="InvalidOperationException"/> if the current token
/// has a type that they cannot convert, and a <see cref="LysException"/> at the position of the
/// token if its value is invalid or out of range for the requested type.
/// </para>
/// <para>
/// The reader is a <c>ref struct</c> that holds the whole source. Pass it by <c>ref</c> to methods
/// that read on; a copy is an independent reader that can scan ahead without moving the
/// original one. At most 24 levels of objects and lists can be nested, with an indentation of up
/// to 63 spaces or tabs.
/// </para>
/// </remarks>
public ref struct Utf8LysReader
{
	[Flags]
	private enum StateFlags
	{
		None = 0,
		FirstRelevantLine = 1,
		SkipLineStart = 2,
		AfterValueOnLine = 4,
		InRawString = 8,
		ValuePendingAfterPropertyName = 16,
	}

	[DebuggerDisplay("{GetDebugView(),nq}")]
	private struct LevelsArray
	{
		[ExcludeFromCodeCoverage(Justification = "Only used for debugging")]
		private string GetDebugView()
		{
			var sb = new StringBuilder();
			for (int i = 0; i < MaxDepth; i++)
			{
				if (sb.Length > 0)
					sb.Append("; ");
				sb.Append($@"[{i}] {(IsFlex(i) ? "≥" : "")}{GetIndentation(i)} {(IsList(i) ? "list" : "obj")}");
			}
			return sb.ToString();
		}

		public const int MaxDepth = 24;

		// The indentation shares a byte with ListBitMask and FlexBitMask
		public const int MaxIndentation = 0b00111111;

		private const int ListBitMask = 0b10000000;
		private const int FlexBitMask = 0b01000000;

		private byte item0;
		private byte item1;
		private byte item2;
		private byte item3;
		private byte item4;
		private byte item5;
		private byte item6;
		private byte item7;
		private byte item8;
		private byte item9;
		private byte item10;
		private byte item11;
		private byte item12;
		private byte item13;
		private byte item14;
		private byte item15;
		private byte item16;
		private byte item17;
		private byte item18;
		private byte item19;
		private byte item20;
		private byte item21;
		private byte item22;
		private byte item23;

		private byte this[int index]
		{
			readonly get
			{
				return index switch
				{
					0 => item0,
					1 => item1,
					2 => item2,
					3 => item3,
					4 => item4,
					5 => item5,
					6 => item6,
					7 => item7,
					8 => item8,
					9 => item9,
					10 => item10,
					11 => item11,
					12 => item12,
					13 => item13,
					14 => item14,
					15 => item15,
					16 => item16,
					17 => item17,
					18 => item18,
					19 => item19,
					20 => item20,
					21 => item21,
					22 => item22,
					23 => item23,
					_ => throw new IndexOutOfRangeException($"Only {MaxDepth} levels supported.")
				};
			}
			set
			{
				switch (index)
				{
					case 0: item0 = value; break;
					case 1: item1 = value; break;
					case 2: item2 = value; break;
					case 3: item3 = value; break;
					case 4: item4 = value; break;
					case 5: item5 = value; break;
					case 6: item6 = value; break;
					case 7: item7 = value; break;
					case 8: item8 = value; break;
					case 9: item9 = value; break;
					case 10: item10 = value; break;
					case 11: item11 = value; break;
					case 12: item12 = value; break;
					case 13: item13 = value; break;
					case 14: item14 = value; break;
					case 15: item15 = value; break;
					case 16: item16 = value; break;
					case 17: item17 = value; break;
					case 18: item18 = value; break;
					case 19: item19 = value; break;
					case 20: item20 = value; break;
					case 21: item21 = value; break;
					case 22: item22 = value; break;
					case 23: item23 = value; break;
					default: throw new IndexOutOfRangeException($"Only {MaxDepth} levels supported.");
				}
			}
		}

		public readonly int GetIndentation(int level) => this[level] & ~(ListBitMask | FlexBitMask);

		public void SetIndentation(int level, int indentation)
		{
			ArgumentOutOfRangeException.ThrowIfLessThan(indentation, 0);
			ArgumentOutOfRangeException.ThrowIfGreaterThan(indentation, MaxIndentation);
			this[level] = (byte)(indentation | this[level] & (ListBitMask | FlexBitMask));
		}

		public readonly bool IsList(int level) => (this[level] & ListBitMask) != 0;

		public void SetList(int level, bool isList)
		{
			if (isList)
				this[level] = (byte)(this[level] | ListBitMask);
			else
				this[level] = (byte)(this[level] & ~ListBitMask);
		}

		public readonly bool IsFlex(int level) => (this[level] & FlexBitMask) != 0;

		public void SetFlex(int level, bool isFlex)
		{
			if (isFlex)
				this[level] = (byte)(this[level] | FlexBitMask);
			else
				this[level] = (byte)(this[level] & ~FlexBitMask);
		}

		public void FixIndentation(int level, int indentation)
		{
			SetIndentation(level, indentation);
			SetFlex(level, false);
		}
	}

	private const int StackallocByteThreshold = 256;
	private const string MissingListItemPropertyValueMessage = "Missing value for the first property in a list item.";
	//private const int MaxNestingLevel = 40;

	private readonly ReadOnlySpan<byte> source;
	private readonly LysReaderOptions options;

	private int lineNumber;
	private int lineStartIndex;
	private int consumed;
	private StateFlags stateFlags = StateFlags.FirstRelevantLine;
	private int lineIndentation = -1;
	private int backupLineIndentation = -1;
	private int previousLineIndentation;
	private LevelsArray levels;
	private int usedLevels;
	private int levelsTerminated;
	private int lastReadListDashIndex = -1;
	private int lastReadPropertyNameIndex = -1;
	// Column of the first property of an object that started in a list item, as an indentation
	private int listItemPropertyIndentation;
	private LysTokenType tokenType;
	private int tokenLineNumber = 1;
	private int tokenLineStartIndex;
	// Position of the pipe of the current raw string, which its value doesn't include
	private int rawStringPipeLineNumber;
	private int rawStringPipeBytePositionInLine;
	// Start of the line after the pipe, or after the comment that follows the pipe
	private int rawStringStartIndex;

	/// <summary>
	/// Initializes a reader for a complete Lys document.
	/// </summary>
	/// <param name="source">The UTF-8 encoded Lys text, with or without a byte order mark.</param>
	/// <param name="options">The options of the reader.</param>
	public Utf8LysReader(ReadOnlySpan<byte> source, LysReaderOptions options)
	{
		this.source = source;
		this.options = options;
	}

	/// <summary>
	/// Gets the options that the reader was initialized with.
	/// </summary>
	public readonly LysReaderOptions Options => options;

	/// <summary>
	/// Gets the value of the last processed token as a <see cref="ReadOnlySpan{T}"/> slice of
	/// the input text. If the token has no value, this is an empty span.
	/// </summary>
	public ReadOnlySpan<byte> ValueSpan { get; private set; }

	/// <summary>
	/// Indicates whether the current <see cref="ValueSpan"/> property contains escape sequences,
	/// and therefore require unescaping before being consumed.
	/// </summary>
	public bool ValueIsEscaped { get; private set; }

	/// <summary>
	/// Returns the total amount of bytes consumed by the <see cref="Utf8LysReader"/> so far with
	/// the given UTF-8 encoded input text.
	/// </summary>
	public readonly int BytesConsumed => consumed;

	/// <summary>
	/// Returns the index that the last processed Lys token starts at within the given input text,
	/// skipping any white space.
	/// </summary>
	/// <remarks>
	/// For quoted strings, this points after the start quote.
	/// For comments, this points after the comment delimiter (i.e. '#').
	/// For raw strings, this points into the first line of the text, not to the '|'.
	/// </remarks>
	public int TokenStartIndex { get; private set; }

	/// <summary>
	/// Gets the type of the last processed Lys token in the Lys text.
	/// </summary>
	public readonly LysTokenType TokenType => tokenType;

	/// <summary>
	/// Gets the number of the line that the last processed Lys token starts in, starting with 1.
	/// </summary>
	/// <remarks>
	/// Exceptions about a token report this position, rather than <see cref="LineNumber"/>, which
	/// may already be past the token. For raw strings, this is the line of the <c>|</c>.
	/// </remarks>
	public readonly int TokenLineNumber =>
		TokenType == LysTokenType.RawStringValue ? rawStringPipeLineNumber : tokenLineNumber;

	/// <summary>
	/// Gets the byte position in its line that the last processed Lys token starts at, starting
	/// with 1.
	/// </summary>
	/// <remarks>
	/// For quoted strings, this is the position of the start quote, and for raw strings, the
	/// position of the <c>|</c>.
	/// </remarks>
	public readonly int TokenBytePositionInLine =>
		TokenType == LysTokenType.RawStringValue ? rawStringPipeBytePositionInLine :
		TokenType == LysTokenType.StringValue ? TokenStartIndex - tokenLineStartIndex :
		TokenStartIndex - tokenLineStartIndex + 1;

	/// <summary>
	/// Gets the number of the line the reader is currently at, starting with 1.
	/// </summary>
	public readonly int LineNumber => lineNumber + 1;

	/// <summary>
	/// Gets the number of bytes read within the current line, starting at 1.
	/// </summary>
	public readonly int BytePositionInLine => consumed - lineStartIndex + 1;

	/// <summary>
	/// Gets the number of object or list nesting levels that are currently open.
	/// </summary>
	public readonly int CurrentDepth => usedLevels;

	private readonly bool IsAtBeginningOfLine => consumed == lineStartIndex;

	/// <summary>
	/// Indicates whether the value of the first property of an object that started in a list item
	/// is still pending.
	/// </summary>
	/// <remarks>
	/// The object's indentation stays flexible until its next property is read, so the flexible
	/// level identifies the first property.
	/// </remarks>
	private readonly bool IsListItemPropertyValuePending =>
		stateFlags.HasFlag(StateFlags.ValuePendingAfterPropertyName) &&
		usedLevels >= 2 &&
		levels.IsList(usedLevels - 2) &&
		!levels.IsList(usedLevels - 1) &&
		levels.IsFlex(usedLevels - 1);

	private readonly int EndOfLastLine =>
		consumed >= source.Length ?
			consumed :
		consumed >= 1 && source[consumed - 1] == '\n' ?
			consumed - ((consumed > 1 && source[consumed - 2] == '\r') ? 2 : 1) :
		throw new InvalidOperationException("The current position is not immediately after a line break.");

	/// <summary>
	/// The end of the current raw string value, before its trailing empty lines and its last line
	/// break.
	/// </summary>
	/// <remarks>
	/// Lines that contain only spaces and tabs count as empty. The value ends at the current
	/// position, which is either the start of the line after the raw string or the end of the
	/// source.
	/// </remarks>
	private readonly int RawStringValueEnd
	{
		get
		{
			int end = consumed;
			while (end > TokenStartIndex)
			{
				int lastLineBreak = source[TokenStartIndex..end].LastIndexOf((byte)'\n');
				int lineStart = TokenStartIndex + lastLineBreak + 1;
				if (source[lineStart..end].IndexOfAnyExcept((byte)' ', (byte)'\t') != -1)
					break;
				if (lineStart == TokenStartIndex)
					return TokenStartIndex;
				end = lineStart - 1;
				if (end > TokenStartIndex && source[end - 1] == '\r')
					end--;
			}
			return end;
		}
	}

	/// <summary>
	/// Reads the next Lys token from the source.
	/// </summary>
	/// <returns>true if the token was read successfully; false if there is no more data to read.</returns>
	/// <exception cref="LysException">
	///   The source is not valid Lys at the next token. The exception reports the line and byte
	///   position of the error.
	/// </exception>
	public bool Read()
	{
		if (consumed == 0)
		{
			ThrowIfBareCarriageReturn();
			if (ReadUtf8ByteOrderMark())
			{
				lineStartIndex = consumed;
			}
		}

	start:
		if (levelsTerminated > 0)
		{
			levelsTerminated--;
			usedLevels--;
			return SetToken(LysTokenType.EndObjectOrList);
		}
		if (consumed >= source.Length)
		{
			// After a comment that follows the pipe
			if (stateFlags.HasFlag(StateFlags.InRawString))
				return EndRawString();
			if (IsListItemPropertyValuePending)
				ThrowError(MissingListItemPropertyValueMessage);
			if (stateFlags.HasFlag(StateFlags.ValuePendingAfterPropertyName))
			{
				stateFlags &= ~StateFlags.ValuePendingAfterPropertyName;
				return SetToken(LysTokenType.NullValue);
			}
			if (usedLevels > 0)
			{
				usedLevels--;
				return SetToken(LysTokenType.EndObjectOrList);
			}
			return false;
		}

	lineStart:
		if (consumed >= source.Length && stateFlags.HasFlag(StateFlags.InRawString))
			return EndRawString();
		if (IsAtBeginningOfLine && !stateFlags.HasFlag(StateFlags.SkipLineStart))
		{
			if (ReadNewLine())
				goto lineStart;
			int indentation = SkipSpaceTabLength();
			if (stateFlags.HasFlag(StateFlags.InRawString))
			{
				if (indentation <= previousLineIndentation)
					return EndRawString();
				SkipLine();
				goto lineStart;
			}
			if (ReadEnd())
				goto lineStart;
			if (ReadHash())
			{
				SetTokenStart(consumed);
				SkipLine();
				if (options.SkipComments)
					goto start;
				return SetToken(LysTokenType.Comment, EndOfLastLine, false);
			}
			if (lineIndentation == -1)
			{
				if (backupLineIndentation != -1)
					previousLineIndentation = backupLineIndentation;
				lineIndentation = indentation;
			}
			if (stateFlags.HasFlag(StateFlags.FirstRelevantLine))
			{
				if (ReadDashSpace())
				{
					stateFlags &= ~StateFlags.FirstRelevantLine;
					return StartList(lineIndentation);
				}
				if (CanReadPropertyName())
				{
					stateFlags &= ~StateFlags.FirstRelevantLine;
					stateFlags |= StateFlags.SkipLineStart;
					lastReadPropertyNameIndex = -1;
					return StartObject(lineIndentation);
				}
				ThrowError("Root level must be an object or a list.");
			}
			if (indentation < previousLineIndentation)
			{
				if (TryGetLevel(indentation, out int levelIndex))
				{
					if (IsListItemPropertyValuePending)
						ThrowError(MissingListItemPropertyValueMessage);
					if (stateFlags.HasFlag(StateFlags.ValuePendingAfterPropertyName))
					{
						stateFlags &= ~StateFlags.ValuePendingAfterPropertyName;
						lastReadPropertyNameIndex = -1;
						return SetToken(LysTokenType.NullValue);
					}
					if (levels.IsFlex(levelIndex))
					{
						ThrowIfIndentationTooDeep(indentation);
						levels.FixIndentation(levelIndex, indentation);
					}
					levelsTerminated = usedLevels - (levelIndex + 1);
					stateFlags |= StateFlags.SkipLineStart;
					if (levels.IsList(levelIndex) && !ReadDashSpace())
						ThrowError("Unexpected data instead of another list item.");
					levelsTerminated--;
					usedLevels--;
					return SetToken(LysTokenType.EndObjectOrList);
				}
				ThrowError("Inconsistent indentation.");
			}
			if (indentation > previousLineIndentation)
			{
				if (usedLevels >= 2 &&
					levels.IsList(usedLevels - 2) &&
					!levels.IsList(usedLevels - 1) && levels.IsFlex(usedLevels - 1))
				{
					if (ReadDashSpace())
					{
						if (!levels.IsList(usedLevels - 1) &&
							lastReadPropertyNameIndex != -1 &&
							!stateFlags.HasFlag(StateFlags.ValuePendingAfterPropertyName))
							ThrowError("Cannot define nested list when a value was already set.");
						stateFlags &= ~StateFlags.ValuePendingAfterPropertyName;
						return StartList(lineIndentation);
					}
					if (CanReadPropertyName())
					{
						if (stateFlags.HasFlag(StateFlags.ValuePendingAfterPropertyName))
						{
							// A nested object must be indented more than the property it belongs to
							if (indentation <= listItemPropertyIndentation)
								ThrowError(MissingListItemPropertyValueMessage);
							stateFlags &= ~StateFlags.ValuePendingAfterPropertyName;
							stateFlags |= StateFlags.SkipLineStart;
							lastReadPropertyNameIndex = -1;
							return StartObject(lineIndentation);
						}
						ThrowIfIndentationTooDeep(lineIndentation);
						levels.FixIndentation(usedLevels - 1, lineIndentation);
						if (ReadPropertyName(out int nameEnd))
						{
							stateFlags |= StateFlags.ValuePendingAfterPropertyName;
							return SetToken(LysTokenType.PropertyName, nameEnd, false);
						}
						throw new UnreachableException();
					}
				}
				else
				{
					if (!levels.IsList(usedLevels - 1) &&
						lastReadPropertyNameIndex != -1 &&
						!stateFlags.HasFlag(StateFlags.ValuePendingAfterPropertyName))
						ThrowError("Cannot define nested object/list when a value was already set.");
					if (ReadDashSpace())
					{
						stateFlags &= ~StateFlags.ValuePendingAfterPropertyName;
						if (levels.IsList(usedLevels - 1) &&
							lineIndentation == levels.GetIndentation(usedLevels - 1))
							goto readValue;
						if (TryGetLevel(indentation, out int levelIndex))
						{
							levelsTerminated = usedLevels - (levelIndex + 1);
							levelsTerminated--;
							usedLevels--;
							return SetToken(LysTokenType.EndObjectOrList);
						}
						return StartList(lineIndentation);
					}
					if (CanReadPropertyName())
					{
						stateFlags &= ~StateFlags.ValuePendingAfterPropertyName;
						stateFlags |= StateFlags.SkipLineStart;
						lastReadPropertyNameIndex = -1;
						return StartObject(lineIndentation);
					}
				}
				ThrowError("More indentation must be an object with properties or a list.");
			}
			if (indentation == previousLineIndentation)
			{
				if (IsListItemPropertyValuePending)
					ThrowError(MissingListItemPropertyValueMessage);
				if (stateFlags.HasFlag(StateFlags.ValuePendingAfterPropertyName))
				{
					stateFlags &= ~StateFlags.ValuePendingAfterPropertyName;
					lastReadPropertyNameIndex = -1;
					return SetToken(LysTokenType.NullValue);
				}
				if (!levels.IsList(usedLevels - 1) && ReadDashSpace())
				{
					usedLevels--;
					return SetToken(LysTokenType.EndObjectOrList);
				}
				if (levels.IsList(usedLevels - 1) && !ReadDashSpace())
					ThrowError("Missing next list item.");
			}
		}
		stateFlags &= ~StateFlags.SkipLineStart;

		if (stateFlags.HasFlag(StateFlags.AfterValueOnLine))
		{
			if (ReadHash())
			{
				SetTokenStart(consumed);
				SkipLine();
				if (options.SkipComments)
					goto start;
				return SetToken(LysTokenType.Comment, EndOfLastLine, false);
			}
			if (ReadNewLine())
				goto start;
			if (ReadEnd())
				goto start;
			ThrowError("Unexpected data after value.");
		}
	readValue:
		if (consumed == lastReadListDashIndex ||
			consumed == lastReadPropertyNameIndex)
		{
			if (ReadPipe())
			{
				rawStringPipeLineNumber = lineNumber + 1;
				rawStringPipeBytePositionInLine = consumed - lineStartIndex;
				stateFlags &= ~StateFlags.ValuePendingAfterPropertyName;
				stateFlags |= StateFlags.InRawString;
				previousLineIndentation = lineIndentation;   // would not be set otherwise
				if (ReadHash())
				{
					SetTokenStart(consumed);
					SkipLine();
					rawStringStartIndex = consumed;
					if (options.SkipComments)
						goto start;
					return SetToken(LysTokenType.Comment, EndOfLastLine, false);
				}
				if (ReadNewLine() || ReadEnd())
				{
					rawStringStartIndex = consumed;
					goto lineStart;
				}
				ThrowError("Unexpected data after raw string start.");
			}
			if (ReadQuote())
			{
				SetTokenStart(consumed);
				SkipQuotedString(out int eosIndex, out bool isEscaped);
				stateFlags &= ~StateFlags.ValuePendingAfterPropertyName;
				stateFlags |= StateFlags.AfterValueOnLine;
				return SetToken(LysTokenType.StringValue, eosIndex, isEscaped);
			}
			if (consumed == lastReadListDashIndex)
			{
				if (ReadDashSpace())
					return StartList(consumed - 2 - lineStartIndex);
			}
			int valueEnd;
			if (CanReadDashOrDigit())
			{
				if (ReadDateTime(out valueEnd, out bool hasTimeOffset))
				{
					return SetToken(hasTimeOffset ? LysTokenType.DateTimeOffsetValue : LysTokenType.DateTimeValue, valueEnd, false);
				}
				if (ReadDate(out valueEnd))
				{
					return SetToken(LysTokenType.DateValue, valueEnd, false);
				}
				if (ReadTime(out valueEnd))
				{
					return SetToken(LysTokenType.TimeValue, valueEnd, false);
				}
				if (ReadNumber(out valueEnd))
				{
					return SetToken(LysTokenType.NumberValue, valueEnd, false);
				}
				if (ReadInfinityOrNaN(out valueEnd))   // only starting with "-"
				{
					stateFlags &= ~StateFlags.ValuePendingAfterPropertyName;
					stateFlags |= StateFlags.AfterValueOnLine;
					return SetToken(LysTokenType.NumberValue, valueEnd, false);
				}
				ThrowError("Invalid numeric format.");
			}
			if (ReadInfinityOrNaN(out valueEnd))   // not starting with "-"
			{
				stateFlags &= ~StateFlags.ValuePendingAfterPropertyName;
				stateFlags |= StateFlags.AfterValueOnLine;
				return SetToken(LysTokenType.NumberValue, valueEnd, false);
			}
			if (ReadBoolean(out valueEnd))
			{
				stateFlags &= ~StateFlags.ValuePendingAfterPropertyName;
				stateFlags |= StateFlags.AfterValueOnLine;
				return SetToken(LysTokenType.BooleanValue, valueEnd, false);
			}
			if (ReadNull(out valueEnd))
			{
				stateFlags &= ~StateFlags.ValuePendingAfterPropertyName;
				stateFlags |= StateFlags.AfterValueOnLine;
				return SetToken(LysTokenType.NullValue, valueEnd, false);
			}
			int consumedBeforeNewLine = consumed;
			if (ReadNewLine())
			{
				if (consumedBeforeNewLine == lastReadListDashIndex)
					ThrowError("Missing value in list item.");
				goto lineStart;
			}
			if (consumed == lastReadPropertyNameIndex)
			{
				if (ReadHash())
				{
					SetTokenStart(consumed);
					SkipLine();
					if (options.SkipComments)
						goto start;
					return SetToken(LysTokenType.Comment, EndOfLastLine, false);
				}
				ThrowError("Unexpected data after property name.");
			}
			if (CanReadPropertyName())
			{
				lastReadListDashIndex = -1;
				lastReadPropertyNameIndex = -1;
				listItemPropertyIndentation = consumed + SkipSpaceTabLength() - lineStartIndex;
				return StartObject(lineIndentation + 1, flexIndentation: true);
			}
			ThrowError("Unexpected data in list item.");
		}
		if (!levels.IsList(usedLevels - 1))
		{
			if (ReadPropertyName(out int nameEnd))
			{
				stateFlags |= StateFlags.ValuePendingAfterPropertyName;
				return SetToken(LysTokenType.PropertyName, nameEnd, false);
			}
			if (ReadEnd())
				goto start;
			ThrowError("Objects must have properties.");
		}
		ThrowError("Reached invalid reader state.");
		return false;
	}

	private void NextLine()
	{
		lineStartIndex = consumed;
		lineNumber++;
		// Empty and comment lines have no indentation and must not replace that of the last relevant line
		if (lineIndentation != -1)
			backupLineIndentation = lineIndentation;
		lineIndentation = -1;
		stateFlags &= ~StateFlags.AfterValueOnLine;
	}

	private bool SetToken(LysTokenType tokenType)
	{
		SetTokenStart(consumed);
		this.tokenType = tokenType;
		ValueSpan = [];
		ValueIsEscaped = false;
		return true;
	}

	/// <summary>
	/// Returns the raw string that has ended at the current position.
	/// </summary>
	/// <remarks>
	/// The value starts at <see cref="rawStringStartIndex"/>, not where the reader found the first
	/// text line, so that empty lines at its start are kept, also after a comment, and an empty
	/// raw string at the end of the source is returned.
	/// </remarks>
	private bool EndRawString()
	{
		stateFlags &= ~StateFlags.InRawString;
		TokenStartIndex = rawStringStartIndex;
		return SetToken(LysTokenType.RawStringValue, RawStringValueEnd, false);
	}

	private bool SetToken(LysTokenType tokenType, int valueSpanEnd, bool valueIsEscaped)
	{
		this.tokenType = tokenType;
		ValueSpan = source[TokenStartIndex..valueSpanEnd];
		ValueIsEscaped = valueIsEscaped;
		return true;
	}

	/// <summary>
	/// Sets <see cref="TokenStartIndex"/> and records the line that the token starts in.
	/// </summary>
	/// <remarks>
	/// The reader often moves past the line break after a token before it returns the token, so
	/// the line must be recorded here, while the index is still in the current line.
	/// </remarks>
	private void SetTokenStart(int index)
	{
		TokenStartIndex = index;
		tokenLineNumber = lineNumber + 1;
		tokenLineStartIndex = lineStartIndex;
	}

	private bool StartObject(int indentation, bool flexIndentation = false)
	{
		if (usedLevels >= LevelsArray.MaxDepth)
			ThrowError("Nesting too deep.");
		ThrowIfIndentationTooDeep(indentation);
		levels.SetIndentation(usedLevels, indentation);
		levels.SetList(usedLevels, false);
		levels.SetFlex(usedLevels, flexIndentation);
		usedLevels++;
		SetToken(LysTokenType.StartObject);
		// The level starts at its first property or dash, wherever the reader is now
		SetTokenStart(lineStartIndex + indentation);
		return true;
	}

	private bool StartList(int indentation)
	{
		if (usedLevels >= LevelsArray.MaxDepth)
			ThrowError("Nesting too deep.");
		ThrowIfIndentationTooDeep(indentation);
		levels.SetIndentation(usedLevels, indentation);
		levels.SetList(usedLevels, true);
		levels.SetFlex(usedLevels, false);
		usedLevels++;
		SetToken(LysTokenType.StartList);
		// The level starts at its first property or dash, wherever the reader is now
		SetTokenStart(lineStartIndex + indentation);
		return true;
	}

	private readonly void ThrowIfIndentationTooDeep(int indentation)
	{
		if (indentation > LevelsArray.MaxIndentation)
			ThrowError("Indentation too deep.");
	}

	[DoesNotReturn]
	private readonly void ThrowError(string message)
	{
		ThrowError(message, consumed);
	}

	/// <summary>
	/// Throws a <see cref="LysException"/> at the position of <paramref name="index"/>, which must be
	/// in the current line.
	/// </summary>
	[DoesNotReturn]
	private readonly void ThrowError(string message, int index)
	{
		throw new LysException(message, lineNumber + 1, index - lineStartIndex + 1);
	}

	private readonly bool TryGetLevel(int indentation, out int levelIndex)
	{
		int prevIndentation = int.MaxValue;
		for (levelIndex = usedLevels - 1; levelIndex >= 0; levelIndex--)
		{
			int currentIndentation = levels.GetIndentation(levelIndex);
			if (currentIndentation == indentation ||
				levels.IsFlex(levelIndex) && indentation >= currentIndentation && indentation < prevIndentation)
			{
				return true;
			}
			prevIndentation = currentIndentation;
		}
		return false;
	}

	private bool ReadEnd()
	{
		int skipLength = SkipSpaceTabLength();
		if (skipLength == source.Length - consumed)
		{
			consumed += skipLength;
			return true;
		}
		return false;
	}

	private bool ReadUtf8ByteOrderMark()
	{
		if (consumed + 2 < source.Length &&
			source[consumed + 0] == 0xef &&
			source[consumed + 1] == 0xbb &&
			source[consumed + 2] == 0xbf)
		{
			consumed += 3;
			return true;
		}
		return false;
	}

	private bool ReadNewLine()
	{
		int skipLength = SkipSpaceTabLength();
		if (ReadChar(skipLength, '\n'))
		{
			consumed += skipLength + 1;
			NextLine();
			return true;
		}
		if (ReadChar(skipLength, '\r') && ReadChar(skipLength + 1, '\n'))
		{
			consumed += skipLength + 2;
			NextLine();
			return true;
		}
		return false;
	}

	private bool ReadHash()
	{
		int skipLength = SkipSpaceTabLength();
		if (ReadChar(skipLength, '#'))
		{
			consumed += skipLength + 1;
			return true;
		}
		return false;
	}

	private bool ReadDashSpace()
	{
		int skipLength = SkipSpaceTabLength();
		if (ReadChar(skipLength, '-') &&
			(ReadChar(skipLength + 1, ' ') || ReadChar(skipLength + 1, '\t')))
		{
			consumed += skipLength + 2;
			lastReadListDashIndex = consumed;
			return true;
		}
		return false;
	}

	private bool ReadQuote()
	{
		int skipLength = SkipSpaceTabLength();
		if (ReadChar(skipLength, '"'))
		{
			consumed += skipLength + 1;
			return true;
		}
		return false;
	}

	private bool ReadPipe()
	{
		int skipLength = SkipSpaceTabLength();
		if (ReadChar(skipLength, '|'))
		{
			consumed += skipLength + 1;
			return true;
		}
		return false;
	}

	private bool ReadBoolean(out int valueEnd)
	{
		int skipLength = SkipSpaceTabLength();
		if (ReadWord(skipLength, "no", out valueEnd))
			return true;
		if (ReadWord(skipLength, "yes", out valueEnd))
			return true;
		return false;
	}

	private bool ReadInfinityOrNaN(out int valueEnd)
	{
		int skipLength = SkipSpaceTabLength();
		if (ReadWord(skipLength, ".inf", out valueEnd))
			return true;
		if (ReadWord(skipLength, "-.inf", out valueEnd))
			return true;
		if (ReadWord(skipLength, ".nan", out valueEnd))
			return true;
		return false;
	}

	private bool ReadNull(out int valueEnd)
	{
		int skipLength = SkipSpaceTabLength();
		if (ReadWord(skipLength, "null", out valueEnd))
			return true;
		return false;
	}

	private bool ReadWord(int skipLength, string word, out int valueEnd)
	{
		valueEnd = 0;
		var localSource = source[(consumed + skipLength)..];
		if (word.Length > localSource.Length)
			return false;
		for (int i = 0; i < word.Length; i++)
		{
			if (localSource[i] != word[i])
				return false;
		}
		if (word.Length < localSource.Length && !IsAcceptedNext(localSource[word.Length]))
			return false;

		SetTokenStart(consumed + skipLength);
		valueEnd = consumed + skipLength + word.Length;
		consumed += word.Length;
		return true;

		static bool IsAcceptedNext(byte b) =>
			b == ' ' ||
			b == '\t' ||
			b == '\r' ||
			b == '\n' ||
			b == '#';
	}

	private readonly bool CanReadDashOrDigit()
	{
		int skipLength = SkipSpaceTabLength();
		if (consumed + skipLength >= source.Length)
			return false;
		if (source[consumed + skipLength] == '-')
			return true;
		if (source[consumed + skipLength] >= '0' && source[consumed + skipLength] <= '9')
			return true;
		return false;
	}

	private bool CanReadPropertyName()
	{
		return ReadPropertyName(out _, testOnly: true);
	}

	private bool ReadPropertyName(out int nameEnd, bool testOnly = false)
	{
		int skipLength = SkipSpaceTabLength();
		int index = source[(consumed + skipLength)..]
			.IndexOfAny([(byte)':', (byte)'"', (byte)'|', (byte)'#', (byte)'\r', (byte)'\n']);
		nameEnd = consumed + skipLength + index;
		if (index == -1 || source[consumed + skipLength + index] != ':')
			return false;
		while (nameEnd > consumed + skipLength && (source[nameEnd - 1] == ' ' || source[nameEnd - 1] == '\t'))
		{
			nameEnd--;
		}

		// Read next character after ':'
		if (skipLength + index + 1 >= source.Length)
		{
			if (!testOnly)
			{
				SetTokenStart(consumed + skipLength);
				consumed = source.Length;
				lastReadPropertyNameIndex = consumed;
			}
			return true;
		}
		if (ReadChar(skipLength + index + 1, '#'))
		{
			if (!testOnly)
			{
				SetTokenStart(consumed + skipLength);
				consumed += skipLength + index + 1;
				lastReadPropertyNameIndex = consumed;
			}
			return true;
		}
		if (ReadChar(skipLength + index + 1, ' ') ||
			ReadChar(skipLength + index + 1, '\t'))
		{
			if (!testOnly)
			{
				SetTokenStart(consumed + skipLength);
				consumed += skipLength + index + 2;
				lastReadPropertyNameIndex = consumed;
			}
			return true;
		}
		if (ReadChar(skipLength + index + 1, '\n'))
		{
			if (!testOnly)
			{
				SetTokenStart(consumed + skipLength);
				consumed += skipLength + index + 2;
				lastReadPropertyNameIndex = consumed;
				NextLine();
			}
			return true;
		}
		if (ReadChar(skipLength + index + 1, '\r') && ReadChar(skipLength + index + 2, '\n'))
		{
			if (!testOnly)
			{
				SetTokenStart(consumed + skipLength);
				consumed += skipLength + index + 3;
				lastReadPropertyNameIndex = consumed;
				NextLine();
			}
			return true;
		}
		if (consumed + skipLength + index + 1 >= source.Length)
		{
			if (!testOnly)
			{
				SetTokenStart(consumed + skipLength);
				consumed = source.Length;
				lastReadPropertyNameIndex = consumed;
			}
			return true;
		}
		return false;
	}

	private bool ReadNumber(out int valueEnd)
	{
		int skipLength = SkipSpaceTabLength();
		int state = 0;
		valueEnd = 0;

		for (int offset = 0; consumed + skipLength + offset < source.Length; offset++)
		{
			switch ((char)source[consumed + skipLength + offset])
			{
				case '-' when state == 0:
					state = 1;
					break;
				case >= '0' and <= '9' when state <= 2:
					state = 2;
					break;
				case '.' when state == 2:
					state = 3;
					break;
				case >= '0' and <= '9' when state == 3 || state == 4:
					state = 4;
					break;
				case ' ' or '\t' when state == 2 || state == 4:
					SetTokenStart(consumed + skipLength);
					valueEnd = consumed + skipLength + offset;
					consumed += skipLength + offset + 1;
					stateFlags &= ~StateFlags.ValuePendingAfterPropertyName;
					stateFlags |= StateFlags.AfterValueOnLine;
					return true;
				case '\n' when state == 2 || state == 4:
					SetTokenStart(consumed + skipLength);
					valueEnd = consumed + skipLength + offset;
					consumed += skipLength + offset + 1;
					stateFlags &= ~StateFlags.ValuePendingAfterPropertyName;
					stateFlags |= StateFlags.AfterValueOnLine;
					NextLine();
					return true;
				case '\r' when state == 2 || state == 4:
					valueEnd = consumed + skipLength + offset;
					state = 5;
					break;
				case '\n' when state == 5:
					SetTokenStart(consumed + skipLength);
					consumed += skipLength + offset + 1;
					stateFlags &= ~StateFlags.ValuePendingAfterPropertyName;
					stateFlags |= StateFlags.AfterValueOnLine;
					NextLine();
					return true;
				case '#' when state == 2 || state == 4:
					SetTokenStart(consumed + skipLength);
					valueEnd = consumed + skipLength + offset;
					consumed += skipLength + offset;
					stateFlags &= ~StateFlags.ValuePendingAfterPropertyName;
					stateFlags |= StateFlags.AfterValueOnLine;
					return true;
				default:
					return false;
			}
		}

		// Accept end of file
		if (state == 2 || state == 4)
		{
			SetTokenStart(consumed + skipLength);
			valueEnd = source.Length;
			consumed = source.Length;
			stateFlags &= ~StateFlags.ValuePendingAfterPropertyName;
			stateFlags |= StateFlags.AfterValueOnLine;
			return true;
		}
		return false;
	}

	private bool ReadDateTime(out int valueEnd, out bool hasTimeOffset)
	{
		int skipLength = SkipSpaceTabLength();
		valueEnd = 0;
		hasTimeOffset = false;

		int offset = 0;
		if (!ReadDateFormat(skipLength, ref offset))
			return false;
		if (!ReadChar(skipLength + offset, 'T'))
			return false;
		offset++;
		if (!ReadTimeFormat(skipLength, ref offset))
			return false;
		if (!ReadTimeOffsetFormat(skipLength, ref offset, out hasTimeOffset))
			return false;

		if (!ReadAfterDateTime(skipLength + offset, out int consumeAfter, out bool readNewLine))
			return false;

		SetTokenStart(consumed + skipLength);
		valueEnd = consumed + skipLength + offset;
		consumed += skipLength + offset + consumeAfter;
		stateFlags &= ~StateFlags.ValuePendingAfterPropertyName;
		stateFlags |= StateFlags.AfterValueOnLine;
		if (readNewLine)
			NextLine();
		return true;
	}

	private bool ReadDate(out int valueEnd)
	{
		int skipLength = SkipSpaceTabLength();
		valueEnd = 0;

		int offset = 0;
		if (!ReadDateFormat(skipLength, ref offset))
			return false;

		if (!ReadAfterDateTime(skipLength + offset, out int consumeAfter, out bool readNewLine))
			return false;

		SetTokenStart(consumed + skipLength);
		valueEnd = consumed + skipLength + offset;
		consumed += skipLength + offset + consumeAfter;
		stateFlags &= ~StateFlags.ValuePendingAfterPropertyName;
		stateFlags |= StateFlags.AfterValueOnLine;
		if (readNewLine)
			NextLine();
		return true;
	}

	private bool ReadTime(out int valueEnd)
	{
		int skipLength = SkipSpaceTabLength();
		valueEnd = 0;

		int offset = 0;
		if (!ReadTimeFormat(skipLength, ref offset))
			return false;

		if (!ReadAfterDateTime(skipLength + offset, out int consumeAfter, out bool readNewLine))
			return false;

		SetTokenStart(consumed + skipLength);
		valueEnd = consumed + skipLength + offset;
		consumed += skipLength + offset + consumeAfter;
		stateFlags &= ~StateFlags.ValuePendingAfterPropertyName;
		stateFlags |= StateFlags.AfterValueOnLine;
		if (readNewLine)
			NextLine();
		return true;
	}

	private readonly bool ReadDateFormat(int skipLength, ref int offset)
	{
		// Read year, month and day in ISO 8601 format (yyyy-mm-dd)
		if (!ReadDigits(skipLength + offset, 4))
			return false;
		offset += 4;
		if (!ReadChar(skipLength + offset, '-'))
			return false;
		offset++;
		if (!ReadDigits(skipLength + offset, 2))
			return false;
		offset += 2;
		if (!ReadChar(skipLength + offset, '-'))
			return false;
		offset++;
		if (!ReadDigits(skipLength + offset, 2))
			return false;
		offset += 2;
		return true;
	}

	private readonly bool ReadTimeFormat(int skipLength, ref int offset)
	{
		// Read year, month and day in ISO 8601 format (yyyy-mm-dd)
		// Read hour and minute in ISO 8601 format (hh:mm)
		if (!ReadDigits(skipLength + offset, 2))
			return false;
		offset += 2;
		if (!ReadChar(skipLength + offset, ':'))
			return false;
		offset++;
		if (!ReadDigits(skipLength + offset, 2))
			return false;
		offset += 2;
		// Optionally read seconds
		if (ReadChar(skipLength + offset, ':'))
		{
			offset++;
			if (!ReadDigits(skipLength + offset, 2))
				return false;
			offset += 2;
			// Optionally read fractional seconds
			if (ReadChar(skipLength + offset, '.'))
			{
				offset++;
				// At least 1 digit after the dot
				if (!ReadDigits(skipLength + offset, 1))
					return false;
				offset++;
				// Optionally up to 7 digits in total (6 more)
				for (int i = 0; i < 6; i++)
				{
					if (!ReadDigits(skipLength + offset, 1))
						break;
					offset++;
				}
			}
		}
		return true;
	}

	private readonly bool ReadTimeOffsetFormat(int skipLength, ref int offset, out bool hasTimeOffset)
	{
		// Read time zone suffix: +/-HH:MM or Z
		if (ReadChar(skipLength + offset, '+') || ReadChar(skipLength + offset, '-'))
		{
			hasTimeOffset = true;
			offset++;
			if (!ReadDigits(skipLength + offset, 2))
				return false;
			offset += 2;
			if (!ReadChar(skipLength + offset, ':'))
				return false;
			offset++;
			if (!ReadDigits(skipLength + offset, 2))
				return false;
			offset += 2;
			return true;
		}
		else if (ReadChar(skipLength + offset, 'Z'))
		{
			hasTimeOffset = true;
			offset++;
			return true;
		}
		// Ignore anything else
		hasTimeOffset = false;
		return true;
	}

	private readonly bool ReadAfterDateTime(int offset, out int consumeAfter, out bool readNewLine)
	{
		// Expect (and maybe consume) characters after the value
		consumeAfter = 0;
		readNewLine = false;
		if (consumed + offset >= source.Length ||
			ReadChar(offset, '#'))
		{
		}
		else if (ReadChar(offset, ' ') || ReadChar(offset, '\t'))
		{
			consumeAfter = 1;
		}
		else if (ReadChar(offset, '\n'))
		{
			consumeAfter = 1;
			readNewLine = true;
		}
		else if (ReadChar(offset, '\r') && ReadChar(offset + 1, '\n'))
		{
			consumeAfter = 2;
			readNewLine = true;
		}
		else
		{
			return false;
		}
		return true;
	}

	private readonly bool ReadDigits(int offset, int count)
	{
		if (consumed + offset + count > source.Length)
			return false;
		for (int i = 0; i < count; i++)
		{
			byte b = source[consumed + offset + i];
			if (b < '0' || b > '9')
				return false;
		}
		return true;
	}

	private readonly int SkipSpaceTabLength()
	{
		int maxLength = source.Length - consumed;
		for (int index = 0; index < maxLength; index++)
		{
			if (source[consumed + index] == ' ') continue;
			if (source[consumed + index] == '\t') continue;
			return index;
		}
		return maxLength;
	}

	private void SkipLine()
	{
		int maxLength = source.Length - consumed;
		for (int index = 0; index < maxLength; index++)
		{
			if (source[consumed + index] != '\n') continue;
			consumed += index + 1;
			NextLine();
			return;
		}
		// Reached end of file in this line
		consumed = source.Length;
		return;
	}

	private void SkipQuotedString(out int eosIndex, out bool isEscaped)
	{
		int toConsume = 0;
		var localBuffer = source[consumed..];
		isEscaped = false;
		while (true)
		{
			eosIndex = localBuffer.IndexOfAny((byte)'"', (byte)'\\', (byte)'\n');
			if (eosIndex != -1)
			{
				if (localBuffer[eosIndex] == '\\')
				{
					// Skip escape sequence
					isEscaped = true;
					eosIndex += 2;
					if (eosIndex >= localBuffer.Length)
						ThrowError("Incomplete backslash escape sequence found.");
					if (!IsEscapedChar(localBuffer[eosIndex - 1]))
						ThrowError("Invalid backslash escape sequence found.", consumed + toConsume + eosIndex - 2);
					toConsume += eosIndex;
					localBuffer = localBuffer[eosIndex..];
				}
				else if (localBuffer[eosIndex] == '\n')
				{
					ThrowError("Unterminated quoted string.");
				}
				else
				{
					toConsume += eosIndex + 1;
					eosIndex = consumed + toConsume - 1;
					consumed += toConsume;
					return;
				}
			}
			else
			{
				ThrowError("Unterminated quoted string.");
			}
		}

		// Must match the escape sequences in Unescape
		static bool IsEscapedChar(byte b) =>
			b == '\\' ||
			b == '"' ||
			b == 'n' ||
			b == 'r' ||
			b == 't';
	}

	private readonly bool ReadChar(int offset, char ch)
	{
		return consumed + offset < source.Length && source[consumed + offset] == ch;
	}

	/// <summary>
	/// Skips the rest of the current object or list.
	/// </summary>
	/// <remarks>
	/// At a <see cref="LysTokenType.StartObject"/> or <see cref="LysTokenType.StartList"/> token,
	/// this skips the object or list that it starts; at any other token, the one that the token is
	/// in. The reader is then at the <see cref="LysTokenType.EndObjectOrList"/> token of that
	/// level.
	/// </remarks>
	/// <returns>true if the end of the level was found; false if there is no more data to read.</returns>
	/// <exception cref="LysException">The skipped data is not valid Lys.</exception>
	public bool SkipCurrentLevel()
	{
		int initialLevels = usedLevels;
		while (Read())
		{
			if (usedLevels < initialLevels)
				return true;
		}
		return false;
	}

	/// <summary>
	/// Returns the string value of the current Lys token. If the token type is
	/// <see cref="LysTokenType.NullValue"/>, null is returned.
	/// </summary>
	/// <remarks>
	/// Escape sequences in quoted strings are replaced, and the common indentation of a raw
	/// string is removed. For a number, boolean, date or time token, this returns the text as it
	/// is in the source.
	/// </remarks>
	/// <exception cref="InvalidOperationException">
	///   The token is the start or end of an object or list, or no token has been read.
	/// </exception>
	public readonly string? GetString()
	{
		if (TokenType == LysTokenType.NullValue)
			return null;

		if (TokenType != LysTokenType.StringValue &&
			TokenType != LysTokenType.RawStringValue &&
			TokenType != LysTokenType.PropertyName &&
			TokenType != LysTokenType.Comment &&
			// Other string-compatible token types (to retrieve original content representation)
			TokenType != LysTokenType.BooleanValue &&
			TokenType != LysTokenType.DateTimeOffsetValue &&
			TokenType != LysTokenType.DateTimeValue &&
			TokenType != LysTokenType.DateValue &&
			TokenType != LysTokenType.NumberValue &&
			TokenType != LysTokenType.TimeValue)
			throw new InvalidOperationException($"Expected a string-compatible token, found a {TokenType} token.");

		if (TokenType == LysTokenType.RawStringValue)
		{
			return GetRawString(ValueSpan);
		}
		if (ValueIsEscaped)
		{
			return GetUnescapedString(ValueSpan);
		}
		return Encoding.UTF8.GetString(ValueSpan);
	}

	private static string GetUnescapedString(ReadOnlySpan<byte> utf8Source)
	{
		// The escaped name is always >= than the unescaped, so it is safe to use escaped name for
		// the buffer length.
		int length = utf8Source.Length;
		byte[]? pooledName = null;

		Span<byte> utf8Unescaped = length <= StackallocByteThreshold ?
			stackalloc byte[length] :
			(pooledName = ArrayPool<byte>.Shared.Rent(length));

		Unescape(utf8Source, utf8Unescaped, out int written);

		utf8Unescaped = utf8Unescaped[..written];

		string utf8String = Encoding.UTF8.GetString(utf8Unescaped);

		if (pooledName != null)
		{
			utf8Unescaped.Clear();
			ArrayPool<byte>.Shared.Return(pooledName);
		}
		return utf8String;
	}

	private static void Unescape(ReadOnlySpan<byte> source, Span<byte> destination, out int written)
	{
		int read = 0;
		written = 0;
		while (read < source.Length)
		{
			int backslashIndex = source[read..].IndexOf((byte)'\\');
			if (backslashIndex != -1)
			{
				backslashIndex += read;

				// Copy bytes before the escape sequence
				source[read..backslashIndex].CopyTo(destination[written..]);
				written += backslashIndex - read;
				read = backslashIndex + 1;

				// Resolve escape sequence
				if (backslashIndex >= source.Length - 1)
					throw new FormatException("Incomplete backslash escape sequence found.");   // Already raised while parsing
				destination[written++] = source[backslashIndex + 1] switch
				{
					(byte)'\\' => (byte)'\\',
					(byte)'"' => (byte)'"',
					(byte)'n' => (byte)'\n',
					(byte)'r' => (byte)'\r',
					(byte)'t' => (byte)'\t',
					_ => throw new UnreachableException("Invalid backslash escape sequence."),   // Already raised while parsing
				};
				read++;
			}
			else
			{
				// Copy bytes after the last escape sequence
				source[read..].CopyTo(destination[written..]);
				written += source.Length - read;
				read = source.Length;
			}
		}
	}

	private static string GetRawString(ReadOnlySpan<byte> utf8Source)
	{
		int leastIndentation = GetLeastIndentation(utf8Source, out int lineCount);

		int length = utf8Source.Length - (lineCount - 1) * leastIndentation;
		byte[]? pooledName = null;

		Span<byte> utf8Assembled = length <= StackallocByteThreshold ?
			stackalloc byte[length] :
			(pooledName = ArrayPool<byte>.Shared.Rent(length));

		AssembleRaw(utf8Source, utf8Assembled, leastIndentation, out int written);

		utf8Assembled = utf8Assembled[..written];

		string utf8String = Encoding.UTF8.GetString(utf8Assembled);

		if (pooledName != null)
		{
			utf8Assembled.Clear();
			ArrayPool<byte>.Shared.Return(pooledName);
		}
		return utf8String;
	}

	private static int GetLeastIndentation(ReadOnlySpan<byte> utf8Source, out int lineCount)
	{
		lineCount = 0;
		int leastIndentation = int.MaxValue;
		int currentIndentation = 0;
		bool inIndentation = true;
		bool atEol = false;
		bool emptyLine = true;
		for (int i = 0; i < utf8Source.Length; i++)
		{
			switch (utf8Source[i])
			{
				case (byte)'\r' when i + 1 < utf8Source.Length && utf8Source[i + 1] == '\n':
					break;
				case (byte)'\n':
					if (currentIndentation < leastIndentation && !emptyLine)
						leastIndentation = currentIndentation;
					currentIndentation = 0;
					inIndentation = true;
					atEol = true;
					emptyLine = true;
					lineCount++;
					break;
				case (byte)' ' or (byte)'\t' when inIndentation:
					currentIndentation++;
					atEol = false;
					emptyLine = false;
					break;
				default:
					inIndentation = false;
					atEol = false;
					emptyLine = false;
					break;
			}
		}
		if (!atEol)
		{
			if (currentIndentation < leastIndentation && !emptyLine)
				leastIndentation = currentIndentation;
			lineCount++;
		}
		return leastIndentation;
	}

	private static void AssembleRaw(ReadOnlySpan<byte> source, Span<byte> destination, int leastIndentation, out int written)
	{
		int read = 0;
		written = 0;
		while (read < source.Length)
		{
			int newLineIndex = source[read..].IndexOf((byte)'\n');
			if (newLineIndex != -1)
			{
				newLineIndex += read;

				// Copy bytes before the newline (trim indentation)
				int lineStart = read + leastIndentation;
				if (lineStart >= newLineIndex)
				{
					lineStart = newLineIndex;
					if (newLineIndex > read && source[newLineIndex - 1] == '\r')
						lineStart--;
				}
				source[lineStart..(newLineIndex + 1)].CopyTo(destination[written..]);
				written += (newLineIndex + 1) - lineStart;
				read = newLineIndex + 1;
			}
			else
			{
				// Copy bytes after the last newline (trim indentation)
				int lineStart = read + leastIndentation;
				if (lineStart < source.Length)
				{
					source[lineStart..].CopyTo(destination[written..]);
					written += source.Length - lineStart;
				}
				read = source.Length;
			}
		}
	}

	/// <summary>
	/// Returns the number value of the current Lys token as <see cref="sbyte"/>.
	/// </summary>
	public readonly sbyte GetInt8()
	{
		if (TokenType != LysTokenType.NumberValue)
			throw new InvalidOperationException($"Expected a number token, found a {TokenType} token.");

		return ParseValue(static text => sbyte.Parse(text, CultureInfo.InvariantCulture));
	}

	/// <summary>
	/// Returns the number value of the current Lys token as <see cref="byte"/>.
	/// </summary>
	public readonly byte GetUInt8()
	{
		if (TokenType != LysTokenType.NumberValue)
			throw new InvalidOperationException($"Expected a number token, found a {TokenType} token.");

		return ParseValue(static text => byte.Parse(text, CultureInfo.InvariantCulture));
	}

	/// <summary>
	/// Returns the number value of the current Lys token as <see cref="short"/>.
	/// </summary>
	public readonly short GetInt16()
	{
		if (TokenType != LysTokenType.NumberValue)
			throw new InvalidOperationException($"Expected a number token, found a {TokenType} token.");

		return ParseValue(static text => short.Parse(text, CultureInfo.InvariantCulture));
	}

	/// <summary>
	/// Returns the number value of the current Lys token as <see cref="ushort"/>.
	/// </summary>
	public readonly ushort GetUInt16()
	{
		if (TokenType != LysTokenType.NumberValue)
			throw new InvalidOperationException($"Expected a number token, found a {TokenType} token.");

		return ParseValue(static text => ushort.Parse(text, CultureInfo.InvariantCulture));
	}

	/// <summary>
	/// Returns the number value of the current Lys token as <see cref="int"/>.
	/// </summary>
	public readonly int GetInt32()
	{
		if (TokenType != LysTokenType.NumberValue)
			throw new InvalidOperationException($"Expected a number token, found a {TokenType} token.");

		return ParseValue(static text => int.Parse(text, CultureInfo.InvariantCulture));
	}

	/// <summary>
	/// Returns the number value of the current Lys token as <see cref="uint"/>.
	/// </summary>
	public readonly uint GetUInt32()
	{
		if (TokenType != LysTokenType.NumberValue)
			throw new InvalidOperationException($"Expected a number token, found a {TokenType} token.");

		return ParseValue(static text => uint.Parse(text, CultureInfo.InvariantCulture));
	}

	/// <summary>
	/// Returns the number value of the current Lys token as <see cref="long"/>.
	/// </summary>
	public readonly long GetInt64()
	{
		if (TokenType != LysTokenType.NumberValue)
			throw new InvalidOperationException($"Expected a number token, found a {TokenType} token.");

		return ParseValue(static text => long.Parse(text, CultureInfo.InvariantCulture));
	}

	/// <summary>
	/// Returns the number value of the current Lys token as <see cref="ulong"/>.
	/// </summary>
	public readonly ulong GetUInt64()
	{
		if (TokenType != LysTokenType.NumberValue)
			throw new InvalidOperationException($"Expected a number token, found a {TokenType} token.");

		return ParseValue(static text => ulong.Parse(text, CultureInfo.InvariantCulture));
	}

	/// <summary>
	/// Returns the number value of the current Lys token as <see cref="float"/>.
	/// </summary>
	public readonly float GetSingle()
	{
		if (TokenType != LysTokenType.NumberValue)
			throw new InvalidOperationException($"Expected a number token, found a {TokenType} token.");

		return ParseValue(static text => text switch
		{
			".inf" => float.PositiveInfinity,
			"-.inf" => float.NegativeInfinity,
			".nan" => float.NaN,
			_ => float.Parse(text, CultureInfo.InvariantCulture)
		});
	}

	/// <summary>
	/// Returns the number value of the current Lys token as <see cref="double"/>.
	/// </summary>
	public readonly double GetDouble()
	{
		if (TokenType != LysTokenType.NumberValue)
			throw new InvalidOperationException($"Expected a number token, found a {TokenType} token.");

		return ParseValue(static text => text switch
		{
			".inf" => double.PositiveInfinity,
			"-.inf" => double.NegativeInfinity,
			".nan" => double.NaN,
			_ => double.Parse(text, CultureInfo.InvariantCulture)
		});
	}

	/// <summary>
	/// Returns the number value of the current Lys token as <see cref="decimal"/>.
	/// </summary>
	public readonly decimal GetDecimal()
	{
		if (TokenType != LysTokenType.NumberValue)
			throw new InvalidOperationException($"Expected a number token, found a {TokenType} token.");

		return ParseValue(static text => decimal.Parse(text, CultureInfo.InvariantCulture));
	}

	/// <summary>
	/// Returns the boolean value of the current Lys token.
	/// </summary>
	public readonly bool GetBoolean()
	{
		if (TokenType != LysTokenType.BooleanValue)
			throw new InvalidOperationException($"Expected a boolean token, found a {TokenType} token.");

		if (ValueSpan.Length == 2 &&
			ValueSpan[0] == 'n' &&
			ValueSpan[1] == 'o')
		{
			return false;
		}
		if (ValueSpan.Length == 3 &&
			ValueSpan[0] == 'y' &&
			ValueSpan[1] == 'e' &&
			ValueSpan[2] == 's')
		{
			return true;
		}
		throw new FormatException("Invalid boolean value: " + Encoding.UTF8.GetString(ValueSpan));   // Already raised while parsing
	}

	/// <summary>
	/// Returns the date and time value of the current Lys token.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A value with the zone <c>Z</c> is returned as <see cref="DateTimeKind.Utc"/>, a value with a
	/// numeric offset as <see cref="DateTimeKind.Local"/>, converted to the local time zone, and a
	/// value without zone as <see cref="DateTimeKind.Unspecified"/>. This matches
	/// <see cref="Utf8LysWriter.WriteDateTimeValue"/>, so that each kind reads back as written, and
	/// <see cref="System.Text.Json.Utf8JsonReader.GetDateTime"/>.
	/// </para>
	/// <para>
	/// A local value keeps its instant, but its clock time depends on the local time zone of the
	/// reading machine. Use <see cref="GetDateTimeOffset"/> to keep the offset as written.
	/// </para>
	/// </remarks>
	public readonly DateTime GetDateTime()
	{
		if (TokenType != LysTokenType.DateTimeOffsetValue &&
			TokenType != LysTokenType.DateTimeValue &&
			TokenType != LysTokenType.DateValue)
			throw new InvalidOperationException($"Expected a date-time or date token, found a {TokenType} token.");

		if (TokenType == LysTokenType.DateTimeOffsetValue)
		{
			if (ValueSpan[^1] == 'Z')
			{
				return ParseValue(static text =>
					DateTimeOffset.Parse(text, CultureInfo.InvariantCulture).UtcDateTime);
			}
			return ParseValue(static text =>
				DateTimeOffset.Parse(text, CultureInfo.InvariantCulture).LocalDateTime);
		}
		return ParseValue(static text => DateTime.Parse(text, CultureInfo.InvariantCulture));
	}

	/// <summary>
	/// Returns the date and time value of the current Lys token.
	/// </summary>
	/// <remarks>
	/// A value without a zone, including a date alone, is read in the local time zone.
	/// </remarks>
	public readonly DateTimeOffset GetDateTimeOffset()
	{
		if (TokenType != LysTokenType.DateTimeOffsetValue &&
			TokenType != LysTokenType.DateTimeValue &&
			TokenType != LysTokenType.DateValue)
			throw new InvalidOperationException($"Expected a date-time or date token, found a {TokenType} token.");

		return ParseValue(static text => DateTimeOffset.Parse(text, CultureInfo.InvariantCulture));
	}

	/// <summary>
	/// Returns the date value of the current Lys token.
	/// </summary>
	/// <remarks>
	/// Of a date and time value, this returns the date as written, without converting it to
	/// another zone.
	/// </remarks>
	public readonly DateOnly GetDate()
	{
		if (TokenType != LysTokenType.DateTimeOffsetValue &&
			TokenType != LysTokenType.DateTimeValue &&
			TokenType != LysTokenType.DateValue)
			throw new InvalidOperationException($"Expected a date-time or date token, found a {TokenType} token.");

		// DateOnly.Parse does not understand offsets
		if (TokenType == LysTokenType.DateTimeOffsetValue)
			return ParseValue(static text =>
				DateOnly.FromDateTime(DateTimeOffset.Parse(text, CultureInfo.InvariantCulture).Date));

		return ParseValue(static text => DateOnly.Parse(text, CultureInfo.InvariantCulture));
	}

	/// <summary>
	/// Returns the time value of the current Lys token.
	/// </summary>
	/// <remarks>
	/// Of a date and time value, this returns the time as written, without converting it to
	/// another zone.
	/// </remarks>
	public readonly TimeOnly GetTime()
	{
		if (TokenType != LysTokenType.DateTimeOffsetValue &&
			TokenType != LysTokenType.DateTimeValue &&
			TokenType != LysTokenType.TimeValue)
			throw new InvalidOperationException($"Expected a date-time or time token, found a {TokenType} token.");

		// TimeOnly.Parse does not understand offsets
		if (TokenType == LysTokenType.DateTimeOffsetValue)
			return ParseValue(static text =>
				TimeOnly.FromTimeSpan(DateTimeOffset.Parse(text, CultureInfo.InvariantCulture).TimeOfDay));

		return ParseValue(static text => TimeOnly.Parse(text, CultureInfo.InvariantCulture));
	}

	/// <summary>
	/// Returns the string value of the current Lys token as enum value, ignoring the case.
	/// </summary>
	/// <remarks>
	/// A flags enum value is a comma-separated list of names. Since the case is ignored, this
	/// reads the camelCase names that the generated serialization code writes. A number in the
	/// string is accepted as the numeric value of the enum.
	/// </remarks>
	public readonly TEnum GetEnum<TEnum>()
		where TEnum : struct, Enum
	{
		if (TokenType != LysTokenType.StringValue &&
			TokenType != LysTokenType.RawStringValue)
			throw new InvalidOperationException($"Expected a string token, found a {TokenType} token.");

		string text = GetString()!;
		if (Enum.TryParse(text, ignoreCase: true, out TEnum value))
			return value;
		throw CreateValueException($"Invalid {typeof(TEnum).Name} value \"{text}\".", null);
	}

	/// <summary>
	/// Converts the text of the current token and reports a failed conversion with the position of
	/// the token.
	/// </summary>
	private readonly T ParseValue<T>(Func<string, T> parse)
	{
		string text = Encoding.UTF8.GetString(ValueSpan);
		try
		{
			return parse(text);
		}
		catch (FormatException ex)
		{
			throw CreateValueException($"Invalid {typeof(T).Name} value {text}.", ex);
		}
		catch (OverflowException ex)
		{
			throw CreateValueException($"Value {text} is out of range for {typeof(T).Name}.", ex);
		}
	}

	/// <summary>
	/// Creates a <see cref="LysException"/> at the start of the current token.
	/// </summary>
	private readonly LysException CreateValueException(string message, Exception? inner)
	{
		return inner != null ?
			new LysException(message, TokenLineNumber, TokenBytePositionInLine, inner) :
			new LysException(message, TokenLineNumber, TokenBytePositionInLine);
	}

	/// <summary>
	/// Throws a <see cref="LysException"/> for the first carriage return that isn't followed by a
	/// line feed.
	/// </summary>
	/// <remarks>
	/// Lys allows only LF and CRLF line breaks. A bare CR would otherwise be read as part of a
	/// value and reported as a misleading value error.
	/// </remarks>
	private readonly void ThrowIfBareCarriageReturn()
	{
		int index = source.IndexOf((byte)'\r');
		while (index != -1)
		{
			if (index + 1 >= source.Length || source[index + 1] != '\n')
			{
				var (lineNumber, bytePositionInLine) = SourcePosition.FromIndex(source, index);
				throw new LysException("Invalid line break.", lineNumber, bytePositionInLine);
			}
			int nextIndex = source[(index + 1)..].IndexOf((byte)'\r');
			index = nextIndex != -1 ? index + 1 + nextIndex : -1;
		}
	}
}
