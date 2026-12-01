# Unclassified.ObjectData

Unclassified.ObjectData keeps an in-memory graph of keyed object collections and stores it in Lys or JSON files. It suits applications that hold all their data in memory and save it to human-readable files instead of a database, e.g. configuration, small business data, or data under version control.

- All serialization code is generated at compile time by Roslyn source generators. There is no reflection, so the library is compatible with trimming and Native AOT.
- Data can be stored as a single document or as a directory with one file per collection, optionally split into partitions. Only the files of changed collections are rewritten.
- References between objects in different collections are stored as keys and resolved after reading.
- Derived classes are supported with a type discriminator.
- Lys is a simplified YAML-like format that is easy to read, edit and compare. JSON is supported as well, e.g. to pass data to a web front-end.

The library targets .NET 9 and .NET 10. The package contains the source generators, which need a compiler of Roslyn 4.14 or later, as in the .NET SDK 9.0.300 and Visual Studio 2022 17.14.

## Defining the model

An object graph is a `partial` class that derives from `ObjectGraph` and has the `[GenerateInitialization]` attribute. Each collection is a public get-only property of type `ObjectCollection<TObject, TKey>`.

```csharp
using System.ComponentModel.DataAnnotations;
using Unclassified.ObjectData;
using Unclassified.ObjectData.Attributes;

[GenerateInitialization]
public partial class SchoolData : ObjectGraph
{
	public ObjectCollection<University, int> Universities { get; }

	public ObjectCollection<Student, int> Students { get; }
}

[GenerateLysSerialization, GenerateJsonSerialization]
public partial class University
{
	[Key]
	public int Id { get; set; }

	public string? Name { get; set; }
}

[GenerateLysSerialization, GenerateJsonSerialization]
public partial class Student
{
	[Key]
	public int Id { get; set; }

	public string? Name { get; set; }

	[SerializeId]
	public University? University { get; set; }

	public List<string> PhoneNumbers { get; set; } = [];
}
```

The source generator creates the constructor of the object graph, which creates the collections. Don't declare a parameterless constructor yourself; the build fails with an error if you do. For setup code, declare a private method `void Initialize()`, which the generated constructor calls after the collections have been created.

Each item class is `partial` and has `[GenerateLysSerialization]`, `[GenerateJsonSerialization]` or both, for the formats that it is used with. Writing a collection in a format that its item class wasn't generated for throws an `InvalidOperationException`. An item class of a collection needs a property with the `[Key]` attribute from `System.ComponentModel.DataAnnotations`. Keys are numbers or strings, and must be unique within their collection.

### Names

Collection names, property names and enum values are written in camelCase: the property `Universities` becomes the collection `universities`, `HTTPServer` becomes `httpServer` and `CO2` becomes `co2`. Since the names are part of the files, **renaming a collection property, a serialized property or an enum value makes existing data unreadable or lost**. An enum value that isn't found when reading throws an error; a property that isn't found is ignored.

### Serialized properties

All public instance properties with a getter and a setter are serialized, including inherited ones, in the order of their declaration with base class properties first. Mark a property with `[SerializeIgnore]` to exclude it. These property types are supported:

- `sbyte`, `byte`, `short`, `ushort`, `int`, `uint`, `long`, `ulong`, `float`, `double`, `decimal`
- `bool`, `string`
- `DateTime`, `DateTimeOffset`, `DateOnly`, `TimeOnly`
- enums, written as camelCase names; `[Flags]` enums as comma-separated names
- nullable versions of all of these
- classes with `[GenerateLysSerialization]` or `[GenerateJsonSerialization]`, written as nested objects
- other types with a custom converter (see below)
- arrays and collection types like `List<T>` or `HashSet<T>` of the types above, but not lists of lists or dictionaries

When an object is read, a property that is missing in the data is not assigned, so it keeps the value that the constructor or the property initializer has set. A null in the data sets a nullable property to null, even if its initial value is not null. A property that cannot hold null, and a list or array, keeps its initial value for null. Properties in the data that the class doesn't have are ignored, and they are lost when the object is written again. **An empty list is written as null**, so initialize list properties (`= []`) if they should read back as empty lists instead of null.

A `DateTime` keeps its `Kind` when it is written and read again, in Lys as in JSON. A `Utc` value is written with `Z`, a `Local` value with the offset of the local time zone, e.g. `+02:00` or `+00:00`, and an `Unspecified` value without zone. On reading, `Z` becomes `Utc`, an offset becomes `Local`, converted to the local time zone of the reading machine, and a value without zone stays `Unspecified`. A local value thus keeps its instant, but not its clock time if it is read in another time zone; use `DateTimeOffset` to keep the offset as written.

### References to other collections

A property with `[SerializeId]` refers to an object in another collection of the graph. It is written as the key of that object, named `<property>Id`, e.g. `universityId`. After all collections have been read, the keys are resolved to the objects. If the key has no object, the property stays null, but the key is kept and written again as long as the property is null, so the reference is not lost. Lists of references are not supported yet.

### Derived classes

A collection or property of a base class can hold instances of derived classes. Each derived class needs the serialization attributes too, and a `[SerializationTypeName]` with a name that identifies it in the data. The derived class must be in the same assembly as the base class.

```csharp
[GenerateLysSerialization, GenerateJsonSerialization, SerializationTypeName("exchange")]
public partial class ExchangeStudent : Student
{
	public string? HomeCountry { get; set; }
}
```

The type name is written as the property `type`, so a class with derived classes cannot have a property named `Type`. An object without `type` is read as the base class; if the base class is abstract, `type` is required. Don't change a type name after data has been written with it.

### Custom converters

A type that the format doesn't support directly can be converted to one that it does. Mark a static class with `[SerializerFor<T>]` and give it a `Serialize` method that converts `T` into a supported type, like `string`, and a `Deserialize` method that converts it back. It applies to all properties of type `T` in the same assembly.

```csharp
[SerializerFor<Version>]
internal static class VersionSerializer
{
	public static string? Serialize(Version? value) => value?.ToString();

	public static Version? Deserialize(string? value) => value != null ? Version.Parse(value) : null;
}
```

A single property can use another converter with `[SerializeWith<TConverter>]`, where `TConverter` has the same methods. For a list property, the methods convert a single item. A null value of a property is not passed to `Deserialize`; it sets a nullable property to null and leaves any other property at its initial value.

A class from another library can also be written as a nested object with extension methods named `SerializeObject` and `DeserializeObject`, one pair per format, in the namespace of the class that has the property. The type needs a public parameterless constructor. `DeserializeObject` reads the properties of the object up to its end, like the generated code does:

```csharp
public static class ForeignModelExtensions
{
	public static void SerializeObject(this ForeignModel model, Utf8LysWriter writer) { /* ... */ }

	public static void DeserializeObject(this ForeignModel model, ref Utf8LysReader reader) { /* ... */ }

	public static void SerializeObject(this ForeignModel model, Utf8JsonWriter writer) { /* ... */ }

	public static void DeserializeObject(this ForeignModel model, ref Utf8JsonReader reader) { /* ... */ }
}
```

## Reading and writing

An object graph can be read only once, into an empty graph; the read methods throw an `InvalidOperationException` otherwise. To reload data, create a new graph. If reading fails, the items read so far stay in the graph, so discard it.

### Single document

`ReadLys` and `WriteLys` read and write all collections as one document. `ReadJson` and `WriteJson` do the same for JSON.

```csharp
var data = new SchoolData();
data.ReadLys(File.ReadAllBytes("school.lys"));

data.Students.Add(new Student { Id = data.Students.GetUniqueKey(), Name = "Alice" });

using (var stream = File.Create("school.lys"))
{
	data.WriteLys(stream);
}
```

The document is an object with one property per collection:

```yaml
universities:
  - id: 1
    name: "Tech University"
students:
  - id: 1
    name: "Alice"
    universityId: 1
    phoneNumbers:
      - "+49 123 456789"
  - id: 2
    type: "exchange"
    name: "Bob"
    universityId: null
    phoneNumbers: null
    homeCountry: "France"
```

`WriteJson(stream, collectionName)` writes only the items of one collection as a JSON array, e.g. to send them to a web client. It cannot be read back with `ReadJson`.

### Directory with one file per collection

`ReadFromLysFiles` and `WriteToLysFiles` (and `ReadFromJsonFiles` and `WriteToJsonFiles`) store each collection in its own file, `<collection>.lys` or `<collection>.json`, in a directory that must exist. A missing file reads as an empty collection.

```csharp
var data = new SchoolData();
data.ReadFromLysFiles(dataDirectory);

Student student = data.Students[1];
student.Name = "Alice Smith";
data.Students.SetModified(student);

data.WriteToLysFiles(dataDirectory);
```

Writing to a directory only writes the collections that have changed since they were read or last written (see Change tracking). **An unchanged collection is not written at all**, so the directory must be the one that the data was read from. To write the whole graph to another directory, call `SetModified()` on each collection first.

Each file is written to a temporary `.tmp` file that then replaces it, so a failure leaves the existing file intact. Writing several files is not atomic, though: if a write fails, the files written before it already hold the new data.

### Partitions

A large collection can be split into several files with a `PartitionSelector`, a function that returns the partition of an item. Each partition is stored as `<collection>.<partition>.lys`, and only the partitions with changed items are written. Set the selector in `Initialize()`, here for a `Student` class with an `EnrolmentYear` property:

```csharp
[GenerateInitialization]
public partial class SchoolData : ObjectGraph
{
	public ObjectCollection<Student, int> Students { get; }

	private void Initialize()
	{
		Students.PartitionSelector = s => s.EnrolmentYear.ToString();
	}
}
```

The partition becomes part of the file name, so it must only contain characters that are valid in file names, also regarding case-sensitivity. Files of partitions that have become empty are deleted when the collection is written. If an item is read from the file of another partition, the whole collection is marked as modified, so the next write moves it into the right file.

## Change tracking

`ObjectCollection` tracks its changes so that `WriteToLysFiles` and `WriteToJsonFiles` only rewrite the files that have changed. A change that isn't tracked is lost on the next write.

- Adding, removing, replacing and clearing items marks the collection, or the partition of the item, as modified.
- **Changing a property of an item that is in a collection is not detected.** Call `collection.SetModified(item)` after the change.
- If the change moves the item to another partition, call `SetModified(item)` twice, before and after the change, so that both partition files are written.
- `collection.SetModified()` marks the whole collection, e.g. after changing many items or the `PartitionSelector`.
- All write methods, including `WriteLys` and `WriteJson`, reset the modified state.

The key of an item must not change while it is in a collection. To change it, remove the item, change the key, and add it again.

**Changing a key also changes the data of all items that refer to it with `[SerializeId]`**, because a reference is written with the key that the referenced object has at the time of writing. These items are not marked as modified automatically, so call `SetModified(item)` for each of them, or `SetModified()` on each collection that can refer to the item. Otherwise their files keep the old key, and after the next read the reference is null, or it points to another object that got the old key in the meantime. `CollectionInfo` of the object graph lists for each collection which reference properties point to which collection. `WriteLys` and `WriteJson` are not affected, as they write all collections.

The `CollectionChanged` event of a collection reports added and removed items and resets. It isn't raised while data is read, nor for property changes.

## Working with collections

`ObjectCollection<TObject, TKey>` is a dictionary of the items by their key (`IDictionary<TKey, TObject>`) and a collection of items (`ICollection<TObject>`).

- `collection[key]` returns an item and throws for a missing key; `Find(key)` returns null instead.
- `Add(item)` adds an item with the key that its key property has, and throws if the key is used.
- `GetUniqueKey()` returns an unused key: the highest numeric key plus 1, or a new GUID for string keys.
- `Remove(key)` and `Remove(item)` remove an item. `Remove(item)` only removes that instance, not another one with the same key.
- `ObjectGraph.Find<T>(id)` finds an item in the collection of type `T`. The type of `id` must be the key type exactly.
- Since the collection is both a dictionary and a collection of items, use `Values` for LINQ queries over the items.

Object graphs and collections are not thread-safe. Synchronize access from several threads yourself.

## Errors

Invalid data throws an exception that names the problem and ends with its position, `(line X, col Y)`, both starting at 1. The position is where the offending token starts; for a quoted string, its opening quote, and for a raw string, its `|`.

- Lys: `LysException`, with `LineNumber` and `BytePositionInLine`. The generated code throws the derived `LysSerializationException` for property values of the wrong type and for values that cannot be converted, such as a number out of range or an unknown enum value.
- JSON: `JsonSerializationException`, a `JsonException`, with `LineNumber` and `BytePositionInLine`. Syntax errors are reported by `Utf8JsonReader` with a plain `JsonException`, whose positions start at 0.

The byte position counts bytes of the UTF-8 source, so it differs from the column in an editor if the line has non-ASCII characters before the error.

Problems in the model, such as a missing `[Key]` property, a property named `Type` in a class with derived classes, or an abstract class without derived classes, are reported as build errors from the generated code.

## The Lys format

Lys is “Like YAML, simplified”: mostly a subset of YAML 1.2.2 that a YAML parser can read. Objects and lists are defined by indentation only, strings are always double-quoted (or written as `|` raw multi-line strings), booleans are `yes` and `no`, and dates and times are unquoted ISO 8601 values. There is no flow syntax, no anchors and no tags. Comments start with `#`.

- [docs/syntax.lys](docs/syntax.lys) is the annotated syntax reference.
- [docs/lys-vs-yaml.md](docs/lys-vs-yaml.md) lists the restrictions and deviations from YAML.

`Utf8LysReader` and `Utf8LysWriter` read and write Lys token by token, like `Utf8JsonReader` and `Utf8JsonWriter` do for JSON. They can be used on their own, and in custom `SerializeObject` and `DeserializeObject` methods. The reader supports up to 24 nested levels.

## License

MIT license. Copyright Yves Goergen.
