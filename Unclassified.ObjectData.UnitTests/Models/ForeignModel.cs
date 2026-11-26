using System.Text.Json;
using Unclassified.ObjectData.Lys;

namespace Unclassified.ObjectData.UnitTests.Models;

public class ForeignModel
{
	public string? Value { get; set; }
}

public static class ForeignModelExtensions
{
	public static void SerializeObject(this ForeignModel model, Utf8LysWriter writer)
	{
		writer.WriteStringProperty("value", model.Value);
	}

	public static void DeserializeObject(this ForeignModel model, ref Utf8LysReader reader)
	{
		string propertyName = "";
		while (reader.Read())
		{
			if (reader.TokenType == LysTokenType.PropertyName)
			{
				propertyName = reader.GetString()!;
			}
			else if (propertyName == "value")
			{
				if (reader.TokenType != LysTokenType.NullValue)
				{
					if (reader.TokenType != LysTokenType.StringValue)
						throw new LysSerializationException($"Unexpected Lys token {reader.TokenType} for Value property, expecting StringValue.", reader.TokenLineNumber, reader.TokenBytePositionInLine);
					model.Value = reader.GetString();
				}
				propertyName = "";
			}
			else if (reader.TokenType == LysTokenType.EndObjectOrList)
			{
				return;
			}
			else
			{
				// Ignore unknown properties
				if (reader.TokenType == LysTokenType.StartObject ||
					reader.TokenType == LysTokenType.StartList)
				{
					// Skip level
					reader.SkipCurrentLevel();
				}
				propertyName = "";
			}
		}
	}

	public static void SerializeObject(this ForeignModel model, Utf8JsonWriter writer)
	{
		writer.WriteString("value", model.Value);
	}

	public static void DeserializeObject(this ForeignModel model, ref Utf8JsonReader reader)
	{
		string propertyName = "";
		while (reader.Read())
		{
			if (reader.TokenType == JsonTokenType.PropertyName)
			{
				propertyName = reader.GetString()!;
			}
			else if (propertyName == "value")
			{
				if (reader.TokenType != JsonTokenType.Null)
				{
					if (reader.TokenType != JsonTokenType.String)
						throw new JsonSerializationException($"Unexpected JSON token {reader.TokenType} for Value property, expecting String.", reader.TokenStartIndex);
					model.Value = reader.GetString();
				}
				propertyName = "";
			}
			else if (reader.TokenType == JsonTokenType.EndObject)
			{
				return;
			}
			else
			{
				// Ignore unknown properties
				if (reader.TokenType == JsonTokenType.StartObject ||
					reader.TokenType == JsonTokenType.StartArray)
				{
					// Skip level
					reader.Skip();
				}
				propertyName = "";
			}
		}
	}
}
