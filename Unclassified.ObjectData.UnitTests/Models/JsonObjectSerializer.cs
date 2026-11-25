using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Unclassified.ObjectData.Lys;

// This serializer extensions class must be in the same namespace as the model class that has a
// property of a type that this class can serialize.
namespace Unclassified.ObjectData.UnitTests.Models;

internal static class JsonObjectSerializer
{
	public static void SerializeObject(this JsonObject json, Utf8LysWriter writer)
	{
		foreach (var kvp in json)
		{
			writer.WritePropertyName(kvp.Key);
			WriteJsonValue(writer, kvp.Value);
		}
	}

	private static void WriteJsonValue(Utf8LysWriter writer, JsonNode? value)
	{
		if (value == null)
		{
			writer.WriteNullValue();
			return;
		}

		switch (value.GetValueKind())
		{
			case JsonValueKind.Array:
				writer.StartList();
				foreach (var item in value.AsArray())
				{
					WriteJsonValue(writer, item);
				}
				writer.EndObjectOrList();
				break;
			case JsonValueKind.False:
				writer.WriteBooleanValue(false);
				break;
			case JsonValueKind.Null:
				writer.WriteNullValue();
				break;
			case JsonValueKind.Number:
				writer.WriteNumberValue((double)value);
				break;
			case JsonValueKind.Object:
				writer.StartObject();
				value.AsObject().SerializeObject(writer);
				writer.EndObjectOrList();
				break;
			case JsonValueKind.String:
				writer.WriteStringValue((string)value!);
				break;
			case JsonValueKind.True:
				writer.WriteBooleanValue(true);
				break;
			case JsonValueKind.Undefined:
				// Cannot distinguish undefined from null
				writer.WriteNullValue();
				break;
			default:
				throw new NotSupportedException($"Unhandled JsonValueKind {value.GetValueKind()} cannot be serialized.");
		}
	}

	public static void DeserializeObject(this JsonObject json, ref Utf8LysReader reader)
	{
		string propertyName = "";
		while (reader.Read())
		{
			Debug.WriteLine(reader.TokenType);
			if (reader.TokenType == LysTokenType.PropertyName)
			{
				propertyName = reader.GetString()!;
			}
			else if (reader.TokenType == LysTokenType.EndObjectOrList)
			{
				return;
			}
			else if (reader.TokenType == LysTokenType.StartObject)
			{
				var subobject = new JsonObject();
				subobject.DeserializeObject(ref reader);
				json[propertyName] = subobject;
				propertyName = "";
			}
			else if (reader.TokenType == LysTokenType.StartList)
			{
				var nodeList = new List<JsonNode?>();
				while (reader.Read())
				{
					Debug.WriteLine(reader.TokenType);
					if (reader.TokenType == LysTokenType.EndObjectOrList)
					{
						break;
					}
					else if (reader.TokenType == LysTokenType.StartObject)
					{
						var subobject = new JsonObject();
						subobject.DeserializeObject(ref reader);
						nodeList.Add(subobject);
					}
					else
					{
						nodeList.Add(ReadJsonValue(ref reader));
					}
				}
				json[propertyName] = new JsonArray([.. nodeList]);
				propertyName = "";
			}
			else
			{
				json[propertyName] = ReadJsonValue(ref reader);
				propertyName = "";
			}
		}
	}

	private static JsonNode? ReadJsonValue(ref Utf8LysReader reader)
	{
		if (reader.TokenType == LysTokenType.BooleanValue)
		{
			return reader.GetBoolean();
		}
		else if (reader.TokenType == LysTokenType.DateTimeOffsetValue)
		{
			return reader.GetDateTimeOffset();
		}
		else if (reader.TokenType == LysTokenType.DateTimeValue)
		{
			return reader.GetDateTime();
		}
		else if (reader.TokenType == LysTokenType.NullValue)
		{
			return null;
		}
		else if (reader.TokenType == LysTokenType.NumberValue)
		{
			return reader.GetDouble();
		}
		else if (reader.TokenType == LysTokenType.RawStringValue ||
			reader.TokenType == LysTokenType.StringValue ||
			reader.TokenType == LysTokenType.DateValue ||
			reader.TokenType == LysTokenType.TimeValue)
		{
			return reader.GetString();
		}
		throw new NotSupportedException($"Unhandled LysToken {reader.TokenType} cannot be deserialized to JsonNode.");
	}

	public static void SerializeObject(this JsonObject json, Utf8JsonWriter writer)
	{
		foreach (var prop in json)
		{
			writer.WritePropertyName(prop.Key);
			if (prop.Value != null)
				prop.Value.WriteTo(writer);
			else
				writer.WriteNullValue();
		}
	}

	public static void DeserializeObject(this JsonObject json, ref Utf8JsonReader reader)
	{
		string propertyName = "";
		while (reader.Read())
		{
			if (reader.TokenType == JsonTokenType.PropertyName)
			{
				propertyName = reader.GetString()!;
			}
			else if (reader.TokenType == JsonTokenType.EndObject)
			{
				return;
			}
			else if (reader.TokenType == JsonTokenType.StartObject)
			{
				var subobject = new JsonObject();
				subobject.DeserializeObject(ref reader);
				json[propertyName] = subobject;
				propertyName = "";
			}
			else if (reader.TokenType == JsonTokenType.StartArray)
			{
				var nodeList = new List<JsonNode?>();
				while (reader.Read())
				{
					if (reader.TokenType == JsonTokenType.EndArray)
					{
						break;
					}
					else if (reader.TokenType == JsonTokenType.StartObject)
					{
						var subobject = new JsonObject();
						subobject.DeserializeObject(ref reader);
						nodeList.Add(subobject);
					}
					else
					{
						nodeList.Add(ReadJsonValue(ref reader));
					}
				}
				json[propertyName] = new JsonArray([.. nodeList]);
				propertyName = "";
			}
			else
			{
				json[propertyName] = ReadJsonValue(ref reader);
				propertyName = "";
			}
		}
	}

	private static JsonNode? ReadJsonValue(ref Utf8JsonReader reader)
	{
		if (reader.TokenType == JsonTokenType.True)
		{
			return true;
		}
		else if (reader.TokenType == JsonTokenType.False)
		{
			return false;
		}
		else if (reader.TokenType == JsonTokenType.Null)
		{
			return null;
		}
		else if (reader.TokenType == JsonTokenType.Number)
		{
			return reader.GetDouble();
		}
		else if (reader.TokenType == JsonTokenType.String)
		{
			return reader.GetString();
		}
		throw new NotSupportedException($"Unhandled JsonToken {reader.TokenType} cannot be deserialized to JsonNode.");
	}
}
