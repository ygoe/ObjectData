using Unclassified.ObjectData.Lys;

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
	/// <exception cref="LysException">The type discriminator is not a string.</exception>
	// reader is intentionally copied here (not `ref`) to have a branched-off reader
	public static string? ReadTypeName(Utf8LysReader reader) => ReadTypeName(ref reader);

	/// <summary>
	/// Reads the type name of the object that starts at the current token, and leaves
	/// <paramref name="reader"/> at the type name value, or at the end of the object if it has
	/// none.
	/// </summary>
	/// <remarks>
	/// Callers pass a copy of their reader, which can then report the position of the type name.
	/// </remarks>
	internal static string? ReadTypeName(ref Utf8LysReader reader)
	{
		if (!TryReadPropertyValue(ref reader, TypeNameProperty) ||
			reader.TokenType == LysTokenType.NullValue)
		{
			return null;
		}
		if (reader.TokenType != LysTokenType.StringValue)
			throw new LysException($"Unexpected Lys token {reader.TokenType} for derived object type, expecting StringValue.", reader.TokenLineNumber, reader.TokenBytePositionInLine);
		return reader.GetString();
	}

	/// <summary>
	/// Moves <paramref name="reader"/> from the start of an object to the value of the property
	/// <paramref name="propertyName"/> of that object.
	/// </summary>
	/// <returns>true if the property was found; false at the end of the object.</returns>
	internal static bool TryReadPropertyValue(ref Utf8LysReader reader, string propertyName)
	{
		while (reader.Read())
		{
			if (reader.TokenType == LysTokenType.PropertyName &&
				reader.GetString() == propertyName)
			{
				return reader.Read();
			}
			if (reader.TokenType == LysTokenType.StartObject ||
				reader.TokenType == LysTokenType.StartList)
			{
				reader.SkipCurrentLevel();
			}
			else if (reader.TokenType == LysTokenType.EndObjectOrList)
			{
				return false;
			}
		}
		return false;
	}

	/// <summary>
	/// Reads all collections from a Lys document into the empty graph.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The document is an object with a property per collection, named like the collection, that
	/// holds the list of items. Collections that are missing in the document stay empty, and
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
	/// <param name="source">The UTF-8 encoded Lys document, with or without a byte order mark.</param>
	/// <exception cref="InvalidOperationException">The graph already contains items.</exception>
	/// <exception cref="LysException">
	///   The document is not valid Lys, or doesn't match the graph, e.g. it has an unknown
	///   collection name, a duplicate key, or a value of the wrong type. The exception reports the
	///   line and byte position of the offending token.
	/// </exception>
	public void ReadLys(ReadOnlySpan<byte> source)
	{
		// ReadFromLysFiles reads each file through this method and checks the graph once itself
		if (readCollectionName == null)
			ThrowIfNotEmpty();

		var reader = new Utf8LysReader(source, new() { SkipComments = true });
		if (!reader.Read())
			return;
		if (reader.TokenType != LysTokenType.StartObject)
			throw new LysException($"Unexpected Lys token {reader.TokenType} for object, expecting StartObject.", reader.TokenLineNumber, reader.TokenBytePositionInLine);

		while (reader.Read())
		{
			switch (reader.TokenType)
			{
				case LysTokenType.PropertyName:
					ReadCollection(ref reader, reader.GetString()!);
					break;
				case LysTokenType.EndObjectOrList:
					break;
				default:
					// Not reachable if the LysReader is working correctly
					throw new LysException($"Unexpected Lys token {reader.TokenType} for ObjectGraph, expecting PropertyName.", reader.TokenLineNumber, reader.TokenBytePositionInLine);
			}
		}

		if (readCollectionName == null)
			ResolveReferences();
	}

	/// <summary>
	/// Reads all collections from the Lys files in a directory into the empty graph.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Each collection is read from the file <c>&lt;collection&gt;.lys</c> and, if it has a
	/// <see cref="ObjectCollection{TObject, TKey}.PartitionSelector"/>, from all files
	/// <c>&lt;collection&gt;.&lt;partition&gt;.lys</c>, as <see cref="WriteToLysFiles"/> writes them.
	/// Each file holds a document like <see cref="ReadLys"/> reads, with only that collection. A
	/// missing file leaves its collection empty. The references between the collections are
	/// resolved after all files have been read.
	/// </para>
	/// <para>
	/// If reading fails, the items read so far stay in the graph.
	/// </para>
	/// </remarks>
	/// <exception cref="InvalidOperationException">The graph already contains items.</exception>
	/// <exception cref="LysException">
	///   A file is invalid, like for <see cref="ReadLys"/>, or contains another collection.
	/// </exception>
	/// <exception cref="IOException">A file cannot be read.</exception>
	/// <exception cref="DirectoryNotFoundException">
	///   The directory doesn't exist and the graph has a partitioned collection.
	/// </exception>
	public void ReadFromLysFiles(string directoryPath)
	{
		ThrowIfNotEmpty();
		foreach (var collection in objectCollections.Values)
		{
			if (collection.HasPartitioning)
			{
				foreach (string partFileName in Directory.GetFiles(directoryPath, $"{collection.Name}.*.lys"))
				{
					string partition = Path.GetFileName(partFileName)[(collection.Name.Length + 1)..^4];
					byte[] source = File.ReadAllBytes(partFileName);
					readFileName = partFileName;
					readCollectionName = collection.Name;
					readPartition = partition;
					try
					{
						ReadLys(source);
					}
					finally
					{
						readFileName = null;
						readCollectionName = null;
						readPartition = null;
					}
				}
			}

			string fileName = Path.Combine(directoryPath, $"{collection.Name}.lys");
			if (File.Exists(fileName))
			{
				byte[] source = File.ReadAllBytes(fileName);
				readFileName = fileName;
				readCollectionName = collection.Name;
				try
				{
					ReadLys(source);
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

	private void ReadCollection(ref Utf8LysReader reader, string name)
	{
		if (readCollectionName != null && name != readCollectionName)
			throw new LysException($"Invalid collection name \"{name}\" in file {readFileName}.", reader.TokenLineNumber, reader.TokenBytePositionInLine);

		var collection = objectCollections.Values.FirstOrDefault(c => c.Name == name)
			?? throw new LysException($"Unknown collection name \"{name}\".", reader.TokenLineNumber, reader.TokenBytePositionInLine);

		if (!reader.Read())
			// Not reachable if the LysReader is working correctly
			throw new LysException("Unexpected end of file.", reader.TokenLineNumber, reader.TokenBytePositionInLine);
		if (reader.TokenType == LysTokenType.NullValue)
			return;
		if (reader.TokenType != LysTokenType.StartList)
			throw new LysException($"Unexpected Lys token {reader.TokenType} for ObjectCollection, expecting StartList.", reader.TokenLineNumber, reader.TokenBytePositionInLine);

		while (reader.Read())
		{
			switch (reader.TokenType)
			{
				case LysTokenType.StartObject:
					collection.ReadObject(ref reader, readPartition);
					break;
				case LysTokenType.EndObjectOrList:
					return;
				default:
					throw new LysException($"Unexpected Lys token {reader.TokenType} for ObjectCollection item, expecting StartObject.", reader.TokenLineNumber, reader.TokenBytePositionInLine);
			}
		}
		// Not reachable if the LysReader is working correctly
		throw new LysException("Unexpected end of file.", reader.TokenLineNumber, reader.TokenBytePositionInLine);
	}

	/// <summary>
	/// Writes all collections as a single Lys document to a stream.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The document can be read back with <see cref="ReadLys"/>. Multi-line strings are written as
	/// quoted strings with escaped line breaks, and lines end with
	/// <see cref="Environment.NewLine"/>. The stream is flushed but not closed.
	/// </para>
	/// <para>
	/// Writing resets the modified state of all collections, so a following
	/// <see cref="WriteToLysFiles"/> only writes what has changed after this call.
	/// </para>
	/// </remarks>
	/// <exception cref="InvalidOperationException">
	///   An item type doesn't implement <see cref="ILysSerializableObject"/>, i.e. it doesn't have
	///   <see cref="Attributes.GenerateLysSerializationAttribute"/>.
	/// </exception>
	public void WriteLys(Stream outputStream)
	{
		var writer = new Utf8LysWriter(outputStream, new());
		writer.StartObject();
		foreach (var collection in objectCollections.Values)
		{
			writer.WritePropertyName(collection.Name);
			collection.WriteObjects(writer, null);
			collection.IsModified = false;
			collection.ModifiedPartitions.Clear();
		}
		writer.EndObjectOrList();
		writer.Flush();
	}

	/// <summary>
	/// Writes the modified collections to Lys files in a directory, one file per collection or
	/// partition.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A collection is written to the file <c>&lt;collection&gt;.lys</c>. A collection with a
	/// <see cref="ObjectCollection{TObject, TKey}.PartitionSelector"/> is written to one file per
	/// partition, <c>&lt;collection&gt;.&lt;partition&gt;.lys</c>, and the files of its partitions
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
	/// are not restored. The directory must exist. Multi-line strings are written as raw strings.
	/// </para>
	/// </remarks>
	/// <exception cref="InvalidOperationException">
	///   An item type doesn't implement <see cref="ILysSerializableObject"/>, i.e. it doesn't have
	///   <see cref="Attributes.GenerateLysSerializationAttribute"/>.
	/// </exception>
	/// <exception cref="IOException">A file cannot be written or deleted.</exception>
	public void WriteToLysFiles(string directoryPath)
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
						string fileName = Path.Combine(directoryPath, $"{collection.Name}.{key}.lys");
						WriteLysFile(collection, key, fileName);
					}
				}
				collection.IsModified = false;
				collection.ModifiedPartitions.Clear();

				// Delete all files for empty partitions
				DeleteFilesForEmptyPartitions(directoryPath, "lys", collection, partitions);

				// Delete the file for unpartitioned collection, if it exists
				string unpartitionedFileName = Path.Combine(directoryPath, $"{collection.Name}.lys");
				if (File.Exists(unpartitionedFileName))
				{
					File.Delete(unpartitionedFileName);
				}
			}
			else if (collection.IsModified)
			{
				string fileName = Path.Combine(directoryPath, $"{collection.Name}.lys");
				WriteLysFile(collection, null, fileName);
				collection.IsModified = false;
			}
		}
	}

	private static void WriteLysFile(IObjectCollection collection, string? partition, string fileName)
	{
		WriteFileAtomically(fileName, fileStream =>
		{
			var writer = new Utf8LysWriter(fileStream, new()
			{
				WriteMultiLineAsRawString = true
			});
			writer.StartObject();
			writer.WritePropertyName(collection.Name);
			collection.WriteObjects(writer, partition);
			writer.EndObjectOrList();
			writer.Flush();
		});
	}
}
