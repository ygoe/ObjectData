using System.Text.Json;

namespace Unclassified.ObjectData;

public abstract partial class ObjectGraph
{
	// reader is intentionally copied here (not `ref`) to have a branched-off reader
	// (only works within limitations! see internal BitStack)
	public static string? ReadTypeName(Utf8JsonReader reader) => ReadTypeName(ref reader);

	/// <summary>
	/// Reads the type name of the object that starts at the current token, and leaves
	/// <paramref name="reader"/> at the type name value, or at the end of the object if it has
	/// none.
	/// </summary>
	/// <remarks>
	/// Callers pass a copy of their reader, which can then report the position of the type name.
	/// </remarks>
	internal static string? ReadTypeName(ref Utf8JsonReader reader)
	{
		if (!TryReadPropertyValue(ref reader, TypeNameProperty) ||
			reader.TokenType == JsonTokenType.Null)
		{
			return null;
		}
		if (reader.TokenType != JsonTokenType.String)
			throw new JsonSerializationException($"Unexpected JSON token {reader.TokenType} for derived object type, expecting String.", reader.TokenStartIndex);
		return reader.GetString();
	}

	/// <summary>
	/// Moves <paramref name="reader"/> from the start of an object to the value of the property
	/// <paramref name="propertyName"/> of that object.
	/// </summary>
	/// <returns>true if the property was found; false at the end of the object.</returns>
	internal static bool TryReadPropertyValue(ref Utf8JsonReader reader, string propertyName)
	{
		while (reader.Read())
		{
			if (reader.TokenType == JsonTokenType.PropertyName &&
				reader.GetString() == propertyName)
			{
				return reader.Read();
			}
			if (reader.TokenType == JsonTokenType.StartObject ||
				reader.TokenType == JsonTokenType.StartArray)
			{
				reader.Skip();
			}
			else if (reader.TokenType == JsonTokenType.EndObject)
			{
				return false;
			}
		}
		return false;
	}

	public void ReadJson(ReadOnlySpan<byte> source)
	{
		// ReadFromJsonFiles reads each file through this method and checks the graph once itself
		if (readCollectionName == null)
			ThrowIfNotEmpty();

		try
		{
			ReadJsonDocument(source);
		}
		catch (JsonSerializationException ex) when (ex.SourceIndex != null)
		{
			throw ex.WithPosition(source);
		}
	}

	private void ReadJsonDocument(ReadOnlySpan<byte> source)
	{
		var reader = new Utf8JsonReader(source, new() { CommentHandling = JsonCommentHandling.Skip });
		if (!reader.Read())
			return;
		if (reader.TokenType != JsonTokenType.StartObject)
			throw new JsonSerializationException($"Unexpected JSON token {reader.TokenType} for object, expecting StartObject.", reader.TokenStartIndex);

		while (reader.Read())
		{
			switch (reader.TokenType)
			{
				case JsonTokenType.PropertyName:
					ReadCollection(ref reader, reader.GetString()!);
					break;
				case JsonTokenType.EndObject:
					break;
				default:
					// Not reachable if the LysReader is working correctly
					throw new JsonSerializationException($"Unexpected JSON token {reader.TokenType} for ObjectGraph, expecting PropertyName.", reader.TokenStartIndex);
			}
		}

		if (readCollectionName == null)
			ResolveReferences();
	}

	public void ReadFromJsonFiles(string directoryPath)
	{
		ThrowIfNotEmpty();
		foreach (var collection in objectCollections.Values)
		{
			if (collection.HasPartitioning)
			{
				foreach (string partFileName in Directory.GetFiles(directoryPath, $"{collection.Name}.*.json"))
				{
					string partition = Path.GetFileName(partFileName)[(collection.Name.Length + 1)..^5];
					byte[] source = File.ReadAllBytes(partFileName);
					readFileName = partFileName;
					readCollectionName = collection.Name;
					readPartition = partition;
					try
					{
						ReadJson(source);
					}
					finally
					{
						readFileName = null;
						readCollectionName = null;
						readPartition = null;
					}
				}
			}

			string fileName = Path.Combine(directoryPath, $"{collection.Name}.json");
			if (File.Exists(fileName))
			{
				byte[] source = File.ReadAllBytes(fileName);
				readFileName = fileName;
				readCollectionName = collection.Name;
				try
				{
					ReadJson(source);
				}
				finally
				{
					readFileName = null;
					readCollectionName = null;
				}
			}
		}

		ResolveReferences();
	}

	private void ReadCollection(ref Utf8JsonReader reader, string name)
	{
		if (readCollectionName != null && name != readCollectionName)
			throw new JsonSerializationException($"Invalid collection name \"{name}\" in file {readFileName}.", reader.TokenStartIndex);

		var collection = objectCollections.Values.FirstOrDefault(c => c.Name == name)
			?? throw new JsonSerializationException($"Unknown collection name \"{name}\".", reader.TokenStartIndex);

		if (!reader.Read())
			// Not reachable if the JsonReader is working correctly
			throw new JsonSerializationException("Unexpected end of file.", reader.TokenStartIndex);
		if (reader.TokenType == JsonTokenType.Null)
			return;
		if (reader.TokenType != JsonTokenType.StartArray)
			throw new JsonSerializationException($"Unexpected JSON token {reader.TokenType} for ObjectCollection, expecting StartArray.", reader.TokenStartIndex);

		while (reader.Read())
		{
			switch (reader.TokenType)
			{
				case JsonTokenType.StartObject:
					collection.ReadObject(ref reader, readPartition);
					break;
				case JsonTokenType.EndArray:
					return;
				default:
					throw new JsonSerializationException($"Unexpected JSON token {reader.TokenType} for ObjectCollection item, expecting StartObject.", reader.TokenStartIndex);
			}
		}
		// Not reachable if the JsonReader is working correctly
		throw new JsonSerializationException("Unexpected end of file.", reader.TokenStartIndex);
	}

	public void WriteJson(Stream outputStream)
	{
		var writer = new Utf8JsonWriter(outputStream, new());
		writer.WriteStartObject();
		foreach (var collection in objectCollections.Values)
		{
			writer.WritePropertyName(collection.Name);
			collection.WriteObjects(writer, null);
			collection.IsModified = false;
			collection.ModifiedPartitions.Clear();
		}
		writer.WriteEndObject();
		writer.Flush();
	}

	public void WriteJson(Stream outputStream, string collectionName)
	{
		var writer = new Utf8JsonWriter(outputStream, new());
		foreach (var collection in objectCollections.Values)
		{
			if (collection.Name == collectionName)
			{
				collection.WriteObjects(writer, null);
				collection.IsModified = false;
				collection.ModifiedPartitions.Clear();
			}
		}
		writer.Flush();
	}

	public void WriteToJsonFiles(string directoryPath)
	{
		foreach (var collection in objectCollections.Values)
		{
			if (collection.HasPartitioning)
			{
				var partitions = collection.Partitions;
				foreach (string key in partitions)
				{
					if (collection.IsModified || collection.ModifiedPartitions.Contains(key))
					{
						string fileName = Path.Combine(directoryPath, $"{collection.Name}.{key}.json");
						WriteJsonFile(collection, key, fileName);
					}
				}
				collection.IsModified = false;
				collection.ModifiedPartitions.Clear();

				// Delete all files for empty partitions
				DeleteFilesForEmptyPartitions(directoryPath, "json", collection, partitions);

				// Delete the file for unpartitioned collection, if it exists
				string unpartitionedFileName = Path.Combine(directoryPath, $"{collection.Name}.json");
				if (File.Exists(unpartitionedFileName))
				{
					File.Delete(unpartitionedFileName);
				}
			}
			else if (collection.IsModified)
			{
				string fileName = Path.Combine(directoryPath, $"{collection.Name}.json");
				WriteJsonFile(collection, null, fileName);
				collection.IsModified = false;
			}
		}
	}

	private static void WriteJsonFile(IObjectCollection collection, string? partition, string fileName)
	{
		WriteFileAtomically(fileName, fileStream =>
		{
			using var writer = new Utf8JsonWriter(fileStream, new());
			writer.WriteStartObject();
			writer.WritePropertyName(collection.Name);
			collection.WriteObjects(writer, partition);
			writer.WriteEndObject();
			writer.Flush();
		});
	}
}
