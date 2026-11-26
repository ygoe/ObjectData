using Unclassified.ObjectData.Lys;

namespace Unclassified.ObjectData;

public abstract partial class ObjectGraph
{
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
