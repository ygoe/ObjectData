using System.Text.Json;

namespace Unclassified.ObjectData;

public abstract partial class ObjectGraph
{
	/// <summary>
	/// Returns the type discriminator of the object that starts at the current token of
	/// <paramref name="reader"/>, without moving that reader.
	/// </summary>
	/// <remarks>
	/// The generated code calls this to create the right derived class before it reads an object.
	/// The reader is passed by value, so the method scans ahead on a copy.
	/// </remarks>
	/// <returns>The value of the <see cref="TypeNameProperty"/> property; or null if it is missing or null.</returns>
	/// <exception cref="JsonSerializationException">The type discriminator is not a string.</exception>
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

	/// <summary>
	/// Reads all collections from a JSON document into the empty graph.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The document is an object with a property per collection, named like the collection, that
	/// holds the array of items. Collections that are missing in the document stay empty, and
	/// properties of an item that its class doesn't have are ignored. Comments are skipped. After
	/// all collections have been read, the references of
	/// <see cref="Attributes.SerializeIdAttribute"/> properties are resolved.
	/// </para>
	/// <para>
	/// Reading doesn't mark any collection as modified, except a partitioned one, see
	/// <see cref="ObjectCollection{TObject, TKey}.PartitionSelector"/>. If reading fails, the
	/// items read so far stay in the graph.
	/// </para>
	/// </remarks>
	/// <param name="source">The UTF-8 encoded JSON document.</param>
	/// <exception cref="InvalidOperationException">The graph already contains items.</exception>
	/// <exception cref="JsonSerializationException">
	///   The document doesn't match the graph, e.g. it has an unknown collection name, a duplicate
	///   key, or a value of the wrong type. The exception reports the line and byte position of the
	///   offending token, starting at 1.
	/// </exception>
	/// <exception cref="JsonException">
	///   The document is not valid JSON. This exception comes from <see cref="Utf8JsonReader"/>,
	///   whose line and byte position start at 0.
	/// </exception>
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

	/// <summary>
	/// Reads all collections from the JSON files in a directory into the empty graph.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Each collection is read from the file <c>&lt;collection&gt;.json</c> and, if it has a
	/// <see cref="ObjectCollection{TObject, TKey}.PartitionSelector"/>, from all files
	/// <c>&lt;collection&gt;.&lt;partition&gt;.json</c>, as <see cref="WriteToJsonFiles"/> writes
	/// them. Each file holds a document like <see cref="ReadJson"/> reads, with only that
	/// collection. A missing file leaves its collection empty. The references between the
	/// collections are resolved after all files have been read.
	/// </para>
	/// <para>
	/// If reading fails, the items read so far stay in the graph.
	/// </para>
	/// </remarks>
	/// <exception cref="InvalidOperationException">The graph already contains items.</exception>
	/// <exception cref="JsonException">
	///   A file is invalid, like for <see cref="ReadJson"/>, or contains another collection.
	/// </exception>
	/// <exception cref="IOException">A file cannot be read.</exception>
	/// <exception cref="DirectoryNotFoundException">
	///   The directory doesn't exist and the graph has a partitioned collection.
	/// </exception>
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

	/// <summary>
	/// Writes all collections as a single JSON document to a stream.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The document can be read back with <see cref="ReadJson"/>. It is written without
	/// indentation. The stream is flushed but not closed.
	/// </para>
	/// <para>
	/// Writing resets the modified state of all collections, so a following
	/// <see cref="WriteToJsonFiles"/> only writes what has changed after this call.
	/// </para>
	/// </remarks>
	/// <exception cref="InvalidOperationException">
	///   An item type doesn't implement <see cref="IJsonSerializableObject"/>, i.e. it doesn't have
	///   <see cref="Attributes.GenerateJsonSerializationAttribute"/>.
	/// </exception>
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

	/// <summary>
	/// Writes the items of a single collection as a JSON array to a stream.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Only the array is written, without the enclosing object and collection name of a document,
	/// so <see cref="ReadJson"/> cannot read it back. This is meant to pass a collection to other
	/// code, such as a web client. If the graph has no collection with the name, nothing is
	/// written.
	/// </para>
	/// <para>
	/// Writing resets the modified state of that collection, so a following
	/// <see cref="WriteToJsonFiles"/> doesn't write its file.
	/// </para>
	/// </remarks>
	/// <param name="outputStream">The stream to write to. It is flushed but not closed.</param>
	/// <param name="collectionName">The camelCase name of the collection, as it is serialized.</param>
	/// <exception cref="InvalidOperationException">
	///   The item type doesn't implement <see cref="IJsonSerializableObject"/>, i.e. it doesn't have
	///   <see cref="Attributes.GenerateJsonSerializationAttribute"/>.
	/// </exception>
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

	/// <summary>
	/// Writes the modified collections to JSON files in a directory, one file per collection or
	/// partition.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A collection is written to the file <c>&lt;collection&gt;.json</c>. A collection with a
	/// <see cref="ObjectCollection{TObject, TKey}.PartitionSelector"/> is written to one file per
	/// partition, <c>&lt;collection&gt;.&lt;partition&gt;.json</c>, and the files of its partitions
	/// that have become empty and its unpartitioned file are deleted.
	/// </para>
	/// <para>
	/// Only the files of modified collections and partitions are written, so the directory must hold
	/// the files that the graph was read from or last written to; an unmodified collection is
	/// not written at all. To write the whole graph to another directory, call
	/// <see cref="ObjectCollection{TObject, TKey}.SetModified()"/> on each collection first. The
	/// modified state of all collections is reset afterwards.
	/// </para>
	/// <para>
	/// Each file is written to a temporary file <c>&lt;file&gt;.tmp</c> first that then replaces it,
	/// so a failure leaves the existing file unchanged. Files that were written before the failure
	/// are not restored. The directory must exist. The files are written without indentation.
	/// </para>
	/// </remarks>
	/// <exception cref="InvalidOperationException">
	///   An item type doesn't implement <see cref="IJsonSerializableObject"/>, i.e. it doesn't have
	///   <see cref="Attributes.GenerateJsonSerializationAttribute"/>.
	/// </exception>
	/// <exception cref="IOException">A file cannot be written or deleted.</exception>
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
