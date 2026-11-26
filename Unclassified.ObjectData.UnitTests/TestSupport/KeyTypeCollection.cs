using System.Globalization;

namespace Unclassified.ObjectData.UnitTests.TestSupport;

/// <summary>
/// Creates collections with numeric keys of any type, for tests of key generation.
/// </summary>
internal static class KeyTypeCollection
{
	/// <summary>
	/// Returns the result of GetUniqueKey for a collection of the key type that holds the keys.
	/// </summary>
	/// <param name="keyType">The type code of the numeric key type.</param>
	/// <param name="existingKeys">The keys of the items in the collection, as invariant text.</param>
	/// <returns>The unique key as invariant text.</returns>
	public static string GetUniqueKey(TypeCode keyType, string[] existingKeys) =>
		keyType switch
		{
			TypeCode.SByte => GetUniqueKey<sbyte>(existingKeys),
			TypeCode.Byte => GetUniqueKey<byte>(existingKeys),
			TypeCode.Int16 => GetUniqueKey<short>(existingKeys),
			TypeCode.UInt16 => GetUniqueKey<ushort>(existingKeys),
			TypeCode.Int32 => GetUniqueKey<int>(existingKeys),
			TypeCode.UInt32 => GetUniqueKey<uint>(existingKeys),
			TypeCode.Int64 => GetUniqueKey<long>(existingKeys),
			TypeCode.UInt64 => GetUniqueKey<ulong>(existingKeys),
			_ => throw new ArgumentOutOfRangeException(nameof(keyType), keyType, "Unsupported key type.")
		};

	private static string GetUniqueKey<TKey>(string[] existingKeys)
		where TKey : notnull, IComparable, IConvertible, IEquatable<TKey>, IParsable<TKey>
	{
		var collection = new ObjectCollection<KeyedItem, TKey>()
		{
			CreateInstance = _ => new(),
			KeySelector = x => TKey.Parse(x.Key, CultureInfo.InvariantCulture)
		};
		collection.AddRange(existingKeys.Select(k => new KeyedItem { Key = k }));
		return collection.GetUniqueKey().ToString(CultureInfo.InvariantCulture);
	}

	/// <summary>
	/// An item whose key is stored as text, so that one item type serves every key type.
	/// </summary>
	private sealed class KeyedItem
	{
		public string Key { get; set; } = "";
	}
}
