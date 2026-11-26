using System.Diagnostics;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Unclassified.ObjectData.Generators;

[Generator]
public class SerializationGenerator : IIncrementalGenerator
{
	public void Initialize(IncrementalGeneratorInitializationContext context)
	{
		//Debug.WriteLine("SerializationGenerator.Initialize");

		AddSerializeHelpers(context);
	}

	private static void AddSerializeHelpers(IncrementalGeneratorInitializationContext context)
	{
		context.RegisterPostInitializationOutput(static postInitializationContext =>
			postInitializationContext.AddSource("SerializeHelpers.g.cs", SourceText.From("""
				#nullable enable
				using System;
				using System.Buffers;
				using System.Globalization;
				using System.Linq;
				using System.Text;
				using System.Text.Json;
				namespace Unclassified.ObjectData.Generated
				{
					internal static class SerializeHelpers
					{
						// Applies the same rule as StaticHelpers.PascalToCamelCase in the generator.
						public static string? PascalToCamelCase(string? name, bool flags = false)
						{
							if (name == null)
								return null;
							if (flags)
							{
								return name.Split(',', StringSplitOptions.TrimEntries)
									.Select(v => PascalToCamelCase(v))
									.Aggregate((a, b) => a + ',' + b);
							}

							int capitalCount = 0;
							while (capitalCount < name.Length && char.IsUpper(name[capitalCount]))
							{
								capitalCount++;
							}
							if (capitalCount > 1 && capitalCount < name.Length && char.IsLower(name[capitalCount]))
								capitalCount--;
							return name[..capitalCount].ToLowerInvariant() + name[capitalCount..];
						}

						public static void WriteNumber(this Utf8JsonWriter writer, string propertyName, int? value)
						{
							if (value != null)
								writer.WriteNumber(propertyName, (int)value);
							else
								writer.WriteNull(propertyName);
						}

						public static void WriteNumber(this Utf8JsonWriter writer, string propertyName, uint? value)
						{
							if (value != null)
								writer.WriteNumber(propertyName, (uint)value);
							else
								writer.WriteNull(propertyName);
						}

						public static void WriteNumber(this Utf8JsonWriter writer, string propertyName, long? value)
						{
							if (value != null)
								writer.WriteNumber(propertyName, (long)value);
							else
								writer.WriteNull(propertyName);
						}

						public static void WriteNumber(this Utf8JsonWriter writer, string propertyName, ulong? value)
						{
							if (value != null)
								writer.WriteNumber(propertyName, (ulong)value);
							else
								writer.WriteNull(propertyName);
						}

						public static void WriteNumber(this Utf8JsonWriter writer, string propertyName, float? value)
						{
							if (value != null)
								writer.WriteNumber(propertyName, (float)value);
							else
								writer.WriteNull(propertyName);
						}

						public static void WriteNumber(this Utf8JsonWriter writer, string propertyName, double? value)
						{
							if (value != null)
								writer.WriteNumber(propertyName, (double)value);
							else
								writer.WriteNull(propertyName);
						}

						public static void WriteNumber(this Utf8JsonWriter writer, string propertyName, decimal? value)
						{
							if (value != null)
								writer.WriteNumber(propertyName, (decimal)value);
							else
								writer.WriteNull(propertyName);
						}

						public static void WriteString(this Utf8JsonWriter writer, string propertyName, DateTime? value)
						{
							if (value != null)
								writer.WriteString(propertyName, (DateTime)value);
							else
								writer.WriteNull(propertyName);
						}

						public static void WriteString(this Utf8JsonWriter writer, string propertyName, DateTimeOffset? value)
						{
							if (value != null)
								writer.WriteString(propertyName, (DateTimeOffset)value);
							else
								writer.WriteNull(propertyName);
						}

						public static void WriteString(this Utf8JsonWriter writer, string propertyName, DateOnly value)
						{
							writer.WriteString(
								propertyName,
								value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
						}

						public static void WriteString(this Utf8JsonWriter writer, string propertyName, DateOnly? value)
						{
							if (value != null)
								writer.WriteString(propertyName, (DateOnly)value);
							else
								writer.WriteNull(propertyName);
						}

						public static void WriteString(this Utf8JsonWriter writer, string propertyName, TimeOnly value)
						{
							writer.WriteString(
								propertyName,
								value.ToString("HH:mm:ss.fffffff", CultureInfo.InvariantCulture));
						}

						public static void WriteString(this Utf8JsonWriter writer, string propertyName, TimeOnly? value)
						{
							if (value != null)
								writer.WriteString(propertyName, (TimeOnly)value);
							else
								writer.WriteNull(propertyName);
						}

						public static void WriteBoolean(this Utf8JsonWriter writer, string propertyName, bool? value)
						{
							if (value != null)
								writer.WriteBoolean(propertyName, (bool)value);
							else
								writer.WriteNull(propertyName);
						}

						public static DateOnly GetDateOnly(this ref Utf8JsonReader reader) =>
							GetValue(ref reader, static (ref Utf8JsonReader r) =>
								DateOnly.Parse(r.GetString()!, CultureInfo.InvariantCulture));

						public static TimeOnly GetTimeOnly(this ref Utf8JsonReader reader) =>
							GetValue(ref reader, static (ref Utf8JsonReader r) =>
								TimeOnly.Parse(r.GetString()!, CultureInfo.InvariantCulture));

						// The GetXxxValue methods mirror the Utf8LysReader getters: a value that cannot be
						// converted throws JsonSerializationException with the messages of Utf8LysReader.ParseValue.
						public static sbyte GetSByteValue(this ref Utf8JsonReader reader) =>
							GetValue(ref reader, static (ref Utf8JsonReader r) => r.GetSByte());

						public static byte GetByteValue(this ref Utf8JsonReader reader) =>
							GetValue(ref reader, static (ref Utf8JsonReader r) => r.GetByte());

						public static short GetInt16Value(this ref Utf8JsonReader reader) =>
							GetValue(ref reader, static (ref Utf8JsonReader r) => r.GetInt16());

						public static ushort GetUInt16Value(this ref Utf8JsonReader reader) =>
							GetValue(ref reader, static (ref Utf8JsonReader r) => r.GetUInt16());

						public static int GetInt32Value(this ref Utf8JsonReader reader) =>
							GetValue(ref reader, static (ref Utf8JsonReader r) => r.GetInt32());

						public static uint GetUInt32Value(this ref Utf8JsonReader reader) =>
							GetValue(ref reader, static (ref Utf8JsonReader r) => r.GetUInt32());

						public static long GetInt64Value(this ref Utf8JsonReader reader) =>
							GetValue(ref reader, static (ref Utf8JsonReader r) => r.GetInt64());

						public static ulong GetUInt64Value(this ref Utf8JsonReader reader) =>
							GetValue(ref reader, static (ref Utf8JsonReader r) => r.GetUInt64());

						public static float GetSingleValue(this ref Utf8JsonReader reader) =>
							GetValue(ref reader, static (ref Utf8JsonReader r) => r.GetSingle());

						public static double GetDoubleValue(this ref Utf8JsonReader reader) =>
							GetValue(ref reader, static (ref Utf8JsonReader r) => r.GetDouble());

						public static decimal GetDecimalValue(this ref Utf8JsonReader reader) =>
							GetValue(ref reader, static (ref Utf8JsonReader r) => r.GetDecimal());

						public static DateTime GetDateTimeValue(this ref Utf8JsonReader reader) =>
							GetValue(ref reader, static (ref Utf8JsonReader r) => r.GetDateTime());

						public static DateTimeOffset GetDateTimeOffsetValue(this ref Utf8JsonReader reader) =>
							GetValue(ref reader, static (ref Utf8JsonReader r) => r.GetDateTimeOffset());

						// Mirrors Utf8LysReader.GetEnum
						public static T GetEnum<T>(this ref Utf8JsonReader reader)
							where T : struct, Enum
						{
							string text = reader.GetString()!;
							if (Enum.TryParse(text, ignoreCase: true, out T value))
								return value;
							throw new JsonSerializationException(
								$"Invalid {typeof(T).Name} value \"{text}\".",
								0,
								reader.BytesConsumed);
						}

						private delegate T JsonValueGetter<T>(ref Utf8JsonReader reader);

						private static T GetValue<T>(ref Utf8JsonReader reader, JsonValueGetter<T> getter)
						{
							try
							{
								return getter(ref reader);
							}
							catch (FormatException ex)
							{
								// Utf8JsonReader reports an integer out of range as FormatException as well
								string text = Encoding.UTF8.GetString(
									reader.HasValueSequence ?
										reader.ValueSequence.ToArray() :
										reader.ValueSpan.ToArray());
								bool isOutOfRange = reader.TokenType == JsonTokenType.Number && IsIntegerText(text);
								string message = isOutOfRange ?
									$"Value {text} is out of range for {typeof(T).Name}." :
									$"Invalid {typeof(T).Name} value {text}.";
								throw new JsonSerializationException(message, 0, reader.BytesConsumed, ex);
							}
						}

						private static bool IsIntegerText(string text)
						{
							string digits = text.StartsWith("-") ? text.Substring(1) : text;
							return digits.Length > 0 && digits.All(c => c >= '0' && c <= '9');
						}
					}
				}
				""", Encoding.UTF8)));
	}
}
