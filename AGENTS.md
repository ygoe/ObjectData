# Unclassified.ObjectData

A .NET library that persists an in-memory graph of keyed object collections to Lys or JSON files. All serialization code is produced by Roslyn source generators, with no reflection, so it is AOT-compatible.

## Build & test

The library targets .NET 9 and .NET 10. The solution is `Unclassified.ObjectData.sln`.

```powershell
dotnet build Unclassified.ObjectData.sln
dotnet test --project Unclassified.ObjectData.UnitTests
dotnet test --project Unclassified.ObjectData.UnitTests --filter "FullyQualifiedName~ObjectGraphLysShould"
dotnet test --project Unclassified.ObjectData.UnitTests --filter "FullyQualifiedName=Unclassified.ObjectData.UnitTests.ObjectGraphLysShould.ReadNullTypeName"
```

- `Directory.Build.props` sends all build output to `artifacts/` (`artifacts/bin/<project>/debug`, `artifacts/obj/...`), not to per-project `bin/obj`.
- NuGet package versions are managed centrally in `Directory.Packages.props`; a `PackageReference` in a project has no `Version`. Raising `Microsoft.CodeAnalysis.CSharp` raises the minimum compiler version for the users of the package, which `README.md` states.
- Unit tests use MSTest on the Microsoft.Testing.Platform runner; see Unit test guidelines.
- Every build of the library also packs it as a NuGet package (`GeneratePackageOnBuild`). The package metadata is in `Unclassified.ObjectData.csproj`, and the root `README.md` is packed as the package readme, so it must exist and describe the current state of the library. `Unclassified.NetRevisionTask` sets the version from the git history at build time; don't add a `Version` property.
- The package carries the generator assembly as an analyzer (target `AddGeneratorsToPackage` in `Unclassified.ObjectData.csproj`), not as a package dependency.
- The test project sets `EmitCompilerGeneratedFiles`, so generator output can be inspected under `artifacts/obj/Unclassified.ObjectData.UnitTests/debug/generated/Unclassified.ObjectData.Generators/<GeneratorName>/`. Read these files when debugging generator changes.

## Library constraints

- **.NET Native AOT compatible** (`IsAotCompatible=true` on the library). Do **not** introduce reflection, dynamic code, or anything that breaks trimming.
- Minimal or zero SBOM (besides .NET).
- All serialization code for user types is produced by the source generators at compile time, never by reflection at run time.

## Projects

- **Unclassified.ObjectData** (net9.0 and net10.0, AOT-compatible): the library (runtime). It holds `ObjectGraph`, `ObjectCollection<TObject, TKey>`, the attributes, the serialization interfaces and the Lys reader/writer.
- **Unclassified.ObjectData.Generators** (netstandard2.0, Roslyn `IIncrementalGenerator`s): it generates the code for user types. It must stay netstandard2.0 (polyfills are in `Util/NetStandardCompatibility.cs`). Generator models must be value-equatable for incremental caching, so use records and `EquatableList<T>`, not plain lists or symbols.
- **Unclassified.ObjectData.UnitTests** (net9.0 and net10.0): the MSTest tests; see Unit test guidelines. It references the generator as an analyzer (`OutputItemType="Analyzer"`) and as an assembly, so that `TestSupport/GeneratorRunner` can run the generators on a source string to test what they reject. `Models/Models.cs` defines the shared test model (`MyObjectGraph` with universities, students and courses, plus derived types and enums). Most tests exercise the generated code through this model.

## Architecture

**User-facing pattern:** A user writes a `partial` class deriving from `ObjectGraph` with `[GenerateInitialization]` and get-only `ObjectCollection<T, TKey>` properties. Each `T` is a `partial` class with `[GenerateLysSerialization]` and/or `[GenerateJsonSerialization]` and one `[Key]` property (from `System.ComponentModel.DataAnnotations`).

**Generators:**
- `ObjectGraphGenerator` generates the graph's constructor. The constructor creates each collection with its camelCase name, key selector and `CreateInstance` factory, and fills `CollectionInfo`. The user must not declare a parameterless constructor (the generator emits `#error`). Put setup code in a private `Initialize()` method, which the generated constructor calls.
- `LysSerializationGenerator` and `JsonSerializationGenerator` implement `ILysSerializableObject` / `IJsonSerializableObject` (`Serialize` / `Deserialize`) on each attributed class. They also emit a static `SerializationInfo` (derived-type factory, key field, reference fields). **The two generators are near-duplicates, so a change to one almost always needs the same change in the other.**
- `SerializationGenerator` emits the shared `SerializeHelpers.g.cs` once (post-initialization). Its runtime `PascalToCamelCase` (used for enum values) must stay in sync with `Util/StaticHelpers.PascalToCamelCase` in the generator.

**Serialization conventions:**
- Property names, collection names and enum values are written in camelCase. Acronym handling: `HTTPServer` becomes `httpServer` and `CO2` becomes `co2`. Flags enums become comma-separated values.
- Polymorphism: derived classes get a discriminator with `[SerializationTypeName("...")]`. It is written as the `type` property (`ObjectGraph.TypeNameProperty`), which reserves the property name `Type` on such classes. On read, `ObjectGraph.ReadTypeName` scans ahead on a *copy* of the reader (a struct passed by value) to find the type before the instance is created.
- `[SerializeId]` on a reference property writes `<name>Id` with the target's key. The class then implements `IResolvableObject`, and `ObjectGraph.ResolveReferences()` resolves the IDs after all collections have been read. An ID without a target leaves the property null but is kept and written again while the property stays null. `[SerializeIgnore]` skips a property.
- Custom value conversion: a static class marked `[SerializerFor<T>]` with `Serialize`/`Deserialize` methods applies to every property of type `T`. `[SerializeWith<TSerializer>]` on a single property overrides it.

**Persistence:** The read methods require an empty graph and throw otherwise; a read that fails keeps the items read so far. `ObjectGraph` is split into partial files per format (`ObjectGraph.Lys.cs`, `ObjectGraph.Json.cs`) with mirrored APIs: `ReadLys`/`WriteLys` for a single document, and `ReadFromLysFiles`/`WriteToLysFiles` (and the JSON equivalents) for a directory with one file per collection (`<collection>.lys`). A collection with a `PartitionSelector` writes one file per partition (`<collection>.<partition>.lys`). Files for empty partitions are deleted.

**Change tracking:** `ObjectCollection` tracks `IsModified` (whole collection) and `ModifiedPartitions` so that `WriteTo…Files` rewrites only the changed files. A change that isn't tracked is silently lost on the next write.
- *Automatic:* adding, removing, replacing or clearing items through any `ObjectCollection` method or interface member marks the item's partition, or the whole collection if it isn't partitioned.
- *Explicit:* changing a property of an object that is already in a collection is **not** detected. Call `collection.SetModified(item)` after the change. If the change alters the item's partition, call it twice: once before and once after the change, so that both the old and the new partition file are rewritten. `collection.SetModified()` marks the whole collection.
- *Reading* doesn't mark anything, except when an object turns up in the wrong partition file: then the whole collection is marked so that the next write cleans up the files.
- *Writing* (`WriteLys`/`WriteJson` and `WriteTo…Files`) resets both `IsModified` and `ModifiedPartitions`.
- When adding a mutation path to `ObjectCollection`, call `SetModified` for each affected item (for a replacement, both the old and the new item). When adding a write path to `ObjectGraph`, reset both flags.

## Lys format

Lys is the project's own YAML-like format and mostly a subset of YAML 1.2.2 (the deviations are listed in `docs/lys-vs-yaml.md`). Strings are always double-quoted (or `|` raw multi-line strings), booleans are `yes`/`no`, and there is no flow syntax, no anchors and no tags. Dates and times are unquoted ISO 8601. A UTC `DateTime` is written with `Z` and a local one with a numeric offset, also `+00:00`; `GetDateTime` returns `Z` as UTC, a numeric offset as local and no zone as `Unspecified`, like System.Text.Json, so the kind survives a round trip.
- `Lys/Utf8LysReader.cs` is a hand-written, indentation-driven state machine, modelled on `Utf8JsonReader` (a ref struct, `Read()`, `TokenType`, `SkipCurrentLevel()`). The algorithm is documented in `docs/lys-parser.txt`; when a change to the reader changes which tokens or errors it produces for some input, update that file in the same change. Reader errors throw `LysException` with line and byte position.
- **Error positions:** an exception about a token reports where that token starts (`TokenLineNumber`/`TokenBytePositionInLine`), not `LineNumber`/`BytePositionInLine`, which may already be past it. Lines and byte positions start at 1 and the message ends with `(line X, col Y)` in both formats. JSON code throws `JsonSerializationException` with the token's `SourceIndex`, which `ObjectGraph.ReadJson` converts into line and byte position, because `Utf8JsonReader` knows no lines.
- `docs/syntax.lys` is the annotated syntax reference and `docs/lys-vs-yaml.md` lists the restrictions.

## C# coding guidelines

### Format

- Tabs for indentation.
- File-scoped namespaces.
- Braces around a single-line body of an `if` statement are optional, but if any branch needs or has braces around the body, add them to all other branches as well. Always add braces around the body of other statements (loops, locks etc.).
- Wrap a method chain such as a LINQ query before each `.`, with one call per line, indented one level deeper than the statement. A short chain may stay on one line.
  ```csharp
  var partitions = Values
  	.GroupBy(u => PartitionSelector(u))
  	.Select(g => g.Key)
  	.ToList();
  ```
- Wrap a conditional expression after `?` and `:`, so that both stay at the line ends like other operators. A chained conditional starts on a new line and puts each condition with its result on one line, with the fallback last.
  ```csharp
  LysTokenType tokenType =
  	hasTimeOffset ? LysTokenType.DateTimeOffsetValue :
  	hasTime ? LysTokenType.DateTimeValue :
  	LysTokenType.DateValue;
  ```

### Naming

- Name a boolean member, parameter or local as a statement, usually with `Is`, `Has` or `Use` (`IsModified`, `hasTimeOffset`).
- Name tuple elements in PascalCase, like properties: `(string KeyField, bool HasDerivedTypes)`.
- Name a method that raises an event `Raise<Event>` (`RaiseCollectionChanged`). Name an event handler method `Handle<Source><Event>` (`HandleStudentsCollectionChanged`), or `Handle<Event>` if the class handles that event from a single source only, and name its parameters `sender` and `args`. Use the `Handle` prefix for event handlers only. An override of an `On<Event>` method that a base class defines keeps its name.
- Don't add the `Async` suffix to new asynchronous methods. Use it only to tell an asynchronous method from a synchronous one with the same name (`FlushAsync` next to `Flush`), or where an interface or base class prescribes it.

### Language

- `Nullable` is enabled in all projects and `ImplicitUsings` in the runtime and test projects, each in its own `.csproj`. The generator project (netstandard2.0) has no implicit usings, so its files list their `using` directives explicitly.
- Use the explicit language type keyword instead of `var` for simple types.
- Use `""` instead of `string.Empty`.
- Anchor a match of a whole string with `\z`, not `$`, which also matches before a final `\n`. Match ASCII digits with `[0-9]`, not `\d`, which matches any Unicode digit that `int.Parse` rejects.
- Catch specific exceptions. A broad handler (`catch (Exception)`, bare `catch` or an empty catch block) must not hide an exception without a discoverable reason: it logs the exception, handles it in an obviously proper way, e.g. by reporting an error result to the caller, or has a comment that says why the exception is ignored. A log call needs no additional comment. Rethrow with `throw;`, or wrap the caught exception as `InnerException` of a new one. Throw the most specific exception type that applies, e.g. `ArgumentNullException` rather than `ArgumentException`, and `UnreachableException` for a case that cannot happen.
- Never drop a `Task` unobserved: its exception would go unnoticed, or end the process if it escapes an `async void` method. Await or return it; a test that calls an asynchronous method is itself declared `async Task`.

### Structure

- Prefer early returns over nested conditions: handle invalid and trivial cases first and keep the main path at the lowest indentation level.
- Keep a member within 100 lines from its declaration to its closing brace; the XML doc comment above it does not count. About 50 lines fit on one screen and are the better size. A member that a task adds or makes longer must stay within the limit, so the task splits it: extract coherent parts into methods that return what they compute rather than set the caller's variables, so that every assignment stays visible in the caller.
- Order the members of a type: fields (readonly fields holding injected services first, then other readonly fields, then mutable fields), constructors, events, properties, public methods, private methods, and nested types last.
- A file holds one main type and is named after it. An interface whose only implementation is the main type may precede it in the same file (`IObjectCollection` in `ObjectCollection.cs`). Small types that belong to the main type, such as its `EventArgs` classes and the enums of its properties, go into the same file below it.
- Split a large class that serves several domains into partial class files named `<Class>.<Domain>.cs`, e.g. `ObjectGraph.Lys.cs`. The main file `<Class>.cs` keeps the constructor and the fields and helpers that several parts share; a field or helper that only one part uses goes into that part's file.
- The first member of an enum is its default value: `None`, `Unknown` or the natural initial state, such as `Off`.

### Messages

- Write log messages as message templates with named placeholders in PascalCase, never with string interpolation, and without a trailing period. A log message is a single statement: join a second part with a comma or semicolon instead of starting a new sentence. Refer to an entity by its name in escaped quotes (`"Collection \"{CollectionName}\" could not be written to {FilePath}"`).
- Write exception messages as a short sentence that names the problem and ends with a period: `"Unexpected end of file."`, `"Inconsistent indentation."`.

## General coding guidelines

- Code symbols (classes, functions, variables etc.), log messages (`ILogger`) and exception messages in English only.
- When adding new methods/functions, sections or similar to a set where existing entries are sorted in alphabetical order, also insert new elements in alphabetical order. When renaming elements, move them to maintain the sort order.
- Never use EN-DASH (U+2013), EM-DASH (U+2014) or MINUS (U+2212) in code comments; find other ways to phrase it, e.g. using colon, semicolon or a new sentence and use a regular hyphen for maths or exceptional cases.
- Keep lines within 100 chars, counting a tab as 4 columns. Go past that only where a break would hurt readability or deviate from similar lines nearby, and rarely past 120. An auto-property declaration such as `public Type Name { get; set; }` stays on one line even when it is longer: once it is wrapped, the formatter requires the accessor braces on lines of their own, which is worse.
- When wrapping calls, either move all call arguments together on the next line, or move each argument on its own line. Never place more than one argument in a line where all arguments span multiple lines. When wrapping arguments, always wrap the first argument and don't keep it on the line with the method name. Only deviate from this rule for groups of adjacent short arguments that belong together, e.g. coordinates with x and y, or maps with key and value, and where the line length limit is not exceeded.
- Files use CRLF line endings unless LF endings are necessary (e.g. for Bash scripts), and `.gitattributes` disables git's line ending normalization, so write new and edited files with CRLF. A tool that can only write LF endings needs a conversion of each file it creates to CRLF, with `unix2dos <file>...` in Git Bash, which keeps UTF-8 without BOM; edits keep a file's existing endings.
- Files use UTF-8 encoding without BOM.

## Comment policy

- Comments in English only.
- Wrap comments at 100 chars, with tab indentation of 4 columns, if the comment is multiple lines long. Single-line comments up to 120 chars are acceptable inside a body. Exceeding that makes side-by-side comparisons harder to read.
- Preserve existing comments verbatim unless your own change makes them incorrect.
- Don't compare with a previous version of the code, only mention what is there now.
- When mentioning a code symbol (e.g. an enum value like "Added" in PascalCase) that happens to be an adjective or other existing word, preserve the symbol's casing for differentiation.
- Magic values:
	- A literal a reader cannot name gets its name, not a sentence: `0xef   // UTF-8 BOM`. If the value appears in several places, consider giving it (and related values) a named constant instead of a comment.
	- A literal needs a reason only when a reader cannot tell from nearby code whether it is right: a margin or timing threshold, a value that must match something outside this file, or an exception carved out of a range.
	- A size or count whose only job is to fit its content needs neither; if it is wrong, the result shows it.
	- When the non-obvious part is the approach rather than the number, that is a rejected alternative, not a magic value.
- When you find a comment that already disagrees with the code, treat it as a bug to report, not a wording problem to fix silently. Possibly the code is wrong.
- When you find commented-out code that would need to be updated with your changes, report it.
- Do not invent a rationale to fill a comment; if the reason is unknown, state only what is known.

### Comments inside a body

- Only comment code whose purpose isn't obvious from naming.
- One short line per comment; no full sentences, no trailing periods.
- A comment that carries a reason rather than a label may run longer and be written as sentences, with normal punctuation.
- Never restate what the code does ("// increment counter").
- Don't add comments to code that had none, unless the logic is non-obvious.
- A comment explaining an absence has nothing to attach to, so it has to be phrased as a statement about what is there.
- Put three spaces between code and a trailing `//` comment on the same line.

### Function and class header comments

- Open with one short line, phrased so that someone scanning search results can tell whether it is relevant to them:
	- third person without a subject for anything that acts (`Writes all collections to the stream.`) or defines (`Defines the Lys token types.`)
	- a plain noun phrase for anything that only holds a value (`The name of the key property in the serialized objects.`)
- Use one of the two forms throughout a type; do not mix `Gets or sets the ...` and `The ...` for properties in the same class. In an existing type, keep the form it already uses.
- Add more only where a reader needs it in order not to break the code, and cannot get it from the code itself or its immediate surroundings (examples below). Having nothing to add is the normal case.
	- an ordering constraint
	- an invariant
	- coupling to something in another file
	- a protocol detail
	- an approach that was tried and does not work
	- why something a reader would expect to find is deliberately absent
- Prefer explaining why over what. The test is whether a reader could recover the sentence at a glance from the body itself; if they could, cut it.
- When adding or changing a public, protected or exported member, give it a comment that at least states what it does. Also describe private members where it provides value and cannot easily be derived from the code. Prefer a more descriptive name over a simple description, e.g. `modifiedPartitions` instead of `partitions` with a comment stating "the partitions that were modified".
- Use XML doc comments with a `<summary>` element for the most important part and an optional `<remarks>` for details or the why. `<param>` and `<returns>` may be omitted if obvious from the names; but must be complete if used. An `async Task` method without a true return value needs no `<returns>`. Keep `<param>` tags and contents in one line and indent wrapped lines with two spaces. Use `<para>` for longer remarks.
- In XML doc comments, refer to types and members with `<see cref="..."/>` and to parameters with `<paramref name="..."/>` (or `<typeparamref name="..."/>`), so the references follow renames.
- The library generates its XML documentation file (`GenerateDocumentationFile`), so the build warns about a public or protected member without a doc comment (CS1591), an ambiguous or unresolved `cref` (CS0419, CS1574) and a `<param>` tag that does not match the parameters (CS1572, CS1573). A change adds none of these warnings to the members it touches.

## Unit test guidelines

### Projects and naming

- Unit tests live in `Unclassified.ObjectData.UnitTests/` (MSTest). A test class is named `XxxShould` after the type whose behaviour it shows.
- A test where the operation reports to its caller that it did not do what was asked (it throws, returns an error result or `false` from a `Try` method, or a generator reports a diagnostic) goes into a second class `XxxShouldFailTo` next to it. Its method name is the attempted operation with the condition that prevents it, completing that sentence (`ObjectCollectionShouldFailTo.AddItemWithDuplicateKey`), not the check that detects it. A type gets an `XxxShouldFailTo` class only when it has such tests. An abstract test class shared by several implementations gets an abstract `XxxShouldFailTo` counterpart in the same way.
- A test where the type declines, ignores, skips or limits something without reporting it shows ordinary behaviour and stays in `XxxShould`, named with the verb of the outcome (`IgnoreRemovingMissingItem`). What a failed operation leaves behind, such as state it keeps or rolls back, is also a behaviour of its own in `XxxShould` (`KeepExistingFileWhenWriteFails`).
- Each `[TestMethod]` covers exactly one behaviour. Name it in concise PascalCase that completes the `XxxShould` sentence, without articles unless the name would be misread without them (`AddItemWithDuplicateKey`, not `AddAnItemWithADuplicateKey`).
- A behaviour is what the code must do on one input or event, with all its required effects, which a test may check with several assertions. Parts of a test that depend on conditions of their own, which could each be varied and tested apart, belong into tests of their own.
- A test file mirrors the directory and namespace of the type under test: `Unclassified.ObjectData/Lys/LysException.cs` is tested in `Unclassified.ObjectData.UnitTests/Lys/LysExceptionShould.cs`, namespace `Unclassified.ObjectData.UnitTests.Lys`. Split a large test class into partial class files by domain, like other classes.
- A type whose tests would make one class too large may have one test class per entry point or per partial file, named `<Type><Domain>Should` (`ObjectGraphLysShould` for `ObjectGraph.Lys.cs`). This also avoids clashing method names where the parts have mirrored APIs.
- Variants of one behaviour are `[DataRow]`s of one test method, or `[DynamicData]` where several tests share the rows, not separate methods.
- Separate arrange, act and assert by blank lines.
- A test method has a one-line `<summary>` that says what it checks ("Checks that ..."), and may add what its name cannot say. A test class has a one-line summary on its main part, and `<remarks>` where a reader needs them to understand its setup, such as the IDs of its test objects or the files it expects in its directory.
- Generator behaviour is tested through the code generated for the shared model in `Models/`. Such a test class is named after the generated behaviour it shows (`SerializedNamesShould`), not after a generator type, and lives in the test project root rather than mirroring the generator project's directories.

### Assertions

- Assert only with the `Assert` class, never with `CollectionAssert` or `StringAssert`: `Assert` has the string checks (`StartsWith`, `EndsWith`, `Contains`, `MatchesRegex`) and the collection checks.
- Write the expected elements of a collection as a collection expression: `Assert.AreSequenceEqual(["arts", "music"], partitions)`. `AreSequenceEqual` compares in order, or in any order with `SequenceOrder.InAnyOrder`, and accepts any sequence as the actual value, so it needs no `ToArray()`. Use it for every collection whose elements compare by `Equals`, such as strings and numbers.
- Use `Assert.AreEquivalent` only to compare structured objects by content, such as model objects read from a document, which have no value equality. It compares in order and deeply: it recurses into public properties and fields, nested collections and dictionaries, and ignores an `Equals` override that comes without `IEquatable<T>`. Don't use it for collections of values: it is ambiguous with its span overloads when the actual value is an array, and it has no option to ignore the order.
- Assert an expected exception with `Assert.ThrowsExactly<T>` (or `ThrowsExactlyAsync<T>`), which returns the exception for further checks of its message. The exact type is part of the behaviour that callers rely on (`LysException`, `JsonSerializationException`). Use `Assert.Throws<T>` only where the code under test promises a base type and leaves the derived type open.
- Use the most specific assertion method for the expectation (`IsFalse`, `IsNull`, `HasCount`, `IsEmpty`, `Contains`, `IsLessThan`, `EndsWith` etc.) rather than `Assert.AreEqual` or `Assert.IsTrue` with a computed value, so that a failure reports the actual value and the MSTest analyzers raise no suggestion.

### Where test knowledge goes

- This file only holds what applies to more than one test class. A detail of one test helper goes into the helper's header comments, and a detail of one test class into its `<remarks>`.

### Test project setup

- Where a test needs an internal type of the library, make the internal types visible to the test project with `InternalsVisibleTo` in `Unclassified.ObjectData.csproj`, so tests call them directly instead of making them public.
- Run the tests with `dotnet test --project Unclassified.ObjectData.UnitTests`. `global.json` selects the Microsoft.Testing.Platform runner, so the test project must keep `EnableMSTestRunner`.
- A test class that needs its `TestContext` declares the property `public TestContext TestContext { get; set; }` in its main file, not as a constructor parameter. The property follows the fields and precedes the constructor and the other members. In a file that groups its members in `#region` blocks, it goes into a `Properties` region, after the `Private data` region if there is one. MSTest sets the property on each new instance of the class before it runs the test. Pass `TestContext.CancellationToken` only to a parameter that means "stop waiting", never to one that cancels the operation under test as part of its behaviour.

### Test doubles

- Use real collaborators, not a mocking library. The only boundary to the outside world is the file system: a test of a single document reads from or writes to a `MemoryStream`, and a test of the `…Files` methods uses a real temporary directory that it deletes afterwards (`TempDirectory`). Where a test needs to observe a collaborator, a small helper derives from the real type or implements the real interface.
- Keep shared test setup in helpers in a `TestSupport/` directory of the test project, namespace `Unclassified.ObjectData.UnitTests.TestSupport`, which the test project imports globally.
- The shared test model and the custom serializers it uses live in `Models/`, namespace `Unclassified.ObjectData.UnitTests.Models`, which the test project imports globally. A serializer extension class must stay in the namespace of the model class that uses it, because the generated code finds its extension methods through that namespace.

### Test data

- Feed the code under test its data the way it receives it in operation. Data that arrives by another path can have a different shape or timing, and the test would fail, or pass, for a reason that does not occur in operation.
- Build values that the code under test receives from a file the way they arrive: parse Lys or JSON from text instead of constructing the objects in code, which can give a value a different runtime type.
- Show the values that the expected result depends on in the test itself, not only as a helper's default. Otherwise a change of the default breaks the test or, worse, lets it pass without checking anything.

### Shared state

- A test never depends on what an earlier test left behind: it creates the object graph and the files it needs itself.
- Tests run in parallel per method (`MSTestSettings.cs`). Mark a test that changes static state `[DoNotParallelize]`, on the line of `[TestMethod]`: `[TestMethod, DoNotParallelize]`.
- A test that changes static state restores it in `finally`, in addition to being marked `[DoNotParallelize]`, so that later tests see the original value.
