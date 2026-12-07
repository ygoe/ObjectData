using System.Text;
using System.Text.Json.Nodes;

namespace Unclassified.ObjectData.UnitTests;

/// <summary>
/// Shows how ObjectGraph reads and writes Lys documents and files.
/// </summary>
[TestClass]
public class ObjectGraphLysShould
{
	/// <summary>
	/// Checks that an item with a null type name is read as the base type.
	/// </summary>
	[TestMethod]
	public void ReadNullTypeName()
	{
		string source = """
			students:
			  - id: 1
			    type: null
			""";

		var objectGraph = new MyObjectGraph();
		objectGraph.ReadLys(Encoding.UTF8.GetBytes(source));

		Assert.IsEmpty(objectGraph.Universities);
		Assert.HasCount(1, objectGraph.Students);
		Assert.IsExactInstanceOfType<Student>(objectGraph.Students[1]);
	}

	/// <summary>
	/// Checks that an object property before the type name is skipped while looking for the type
	/// name, so that the item is read as the derived type.
	/// </summary>
	[TestMethod]
	public void SkipSubobjectBeforeTypeName()
	{
		string source = """
			students:
			  - id: 1
			    unused:
			      a: 1
			    type: "withBirthDate"
			""";

		var objectGraph = new MyObjectGraph();
		objectGraph.ReadLys(Encoding.UTF8.GetBytes(source));

		Assert.IsEmpty(objectGraph.Universities);
		Assert.HasCount(1, objectGraph.Students);
		Assert.IsInstanceOfType<StudentWithBirthDate>(objectGraph.Students[1]);
	}

	/// <summary>
	/// Checks that a list property before the type name is skipped while looking for the type name,
	/// so that the item is read as the derived type.
	/// </summary>
	[TestMethod]
	public void SkipListBeforeTypeName()
	{
		string source = """
			students:
			  - id: 1
			    unused:
			      - 1
			      - 2
			    type: "withBirthDate"
			""";

		var objectGraph = new MyObjectGraph();
		objectGraph.ReadLys(Encoding.UTF8.GetBytes(source));

		Assert.IsExactInstanceOfType<StudentWithBirthDate>(objectGraph.Students[1]);
	}

	/// <summary>
	/// Checks that an empty source is read as a graph with empty collections.
	/// </summary>
	[TestMethod]
	public void ReadEmptySource()
	{
		var objectGraph2 = new MyObjectGraph();
		objectGraph2.ReadLys([]);

		Assert.IsEmpty(objectGraph2.Universities);
		Assert.IsEmpty(objectGraph2.Students);
	}

	/// <summary>
	/// Checks that a written graph is read back with the items of its filled collection, and its
	/// empty collection stays empty.
	/// </summary>
	[TestMethod]
	public void ReadEmptyCollection()
	{
		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.Add(new()
		{
			Id = 1,
			Name = "Uni 1"
		});

		var stream = new MemoryStream();
		objectGraph.WriteLys(stream);

		var objectGraph2 = new MyObjectGraph();
		objectGraph2.ReadLys(stream.ToArray());

		Assert.HasCount(1, objectGraph2.Universities);
		Assert.AreEqual("Uni 1", objectGraph2.Universities[1].Name);

		Assert.IsEmpty(objectGraph2.Students);
	}

	/// <summary>
	/// Checks that null values of nullable properties replace their initial values.
	/// </summary>
	[TestMethod]
	public void ReadNullOverInitialValue()
	{
		string source = """
			universities:
			  - id: 1
			    motto: null
			    rank: null
			""";

		var objectGraph = new MyObjectGraph();
		objectGraph.ReadLys(Encoding.UTF8.GetBytes(source));

		Assert.IsNull(objectGraph.Universities[1].Motto);
		Assert.IsNull(objectGraph.Universities[1].Rank);
	}

	/// <summary>
	/// Checks that a null value of a non-nullable property keeps the property's initial value.
	/// </summary>
	[TestMethod]
	public void KeepInitialValueOfNonNullablePropertyForNull()
	{
		string source = """
			universities:
			  - id: 1
			    country: null
			""";

		var objectGraph = new MyObjectGraph();
		objectGraph.ReadLys(Encoding.UTF8.GetBytes(source));

		Assert.AreEqual("Initial country", objectGraph.Universities[1].Country);
	}

	/// <summary>
	/// Checks that a null value of a list property keeps the initial empty list.
	/// </summary>
	[TestMethod]
	public void KeepInitialListForNull()
	{
		string source = """
			universities:
			  - id: 1
			    managers: null
			""";

		var objectGraph = new MyObjectGraph();
		objectGraph.ReadLys(Encoding.UTF8.GetBytes(source));

		Assert.IsNotNull(objectGraph.Universities[1].Managers);
		Assert.IsEmpty(objectGraph.Universities[1].Managers);
	}

	/// <summary>
	/// Checks that properties missing from the document keep their initial values.
	/// </summary>
	[TestMethod]
	public void KeepInitialValueOfMissingProperty()
	{
		string source = """
			universities:
			  - id: 1
			""";

		var objectGraph = new MyObjectGraph();
		objectGraph.ReadLys(Encoding.UTF8.GetBytes(source));

		Assert.AreEqual("Initial motto", objectGraph.Universities[1].Motto);
		Assert.AreEqual(1, objectGraph.Universities[1].Rank);
	}

	/// <summary>
	/// Checks that ReadFromLysFiles reads each collection from its own file.
	/// </summary>
	[TestMethod]
	public void ReadFromFiles()
	{
		using var tempDir = new TempDirectory();
		File.WriteAllText(Path.Combine(tempDir.FullName, "universities.lys"), """
			universities:
			  - id: 1
			    name: "Uni 1"
			  - id: 2
			    name: "Uni 2"
			""");
		File.WriteAllText(Path.Combine(tempDir.FullName, "students.lys"), """
			students:
			  - id: 1
			    name: "Student 1"
			  - id: 2
			    name: "Student 2"
			""");

		var objectGraph = new MyObjectGraph();
		objectGraph.ReadFromLysFiles(tempDir.FullName);

		Assert.HasCount(2, objectGraph.Universities);
		Assert.AreEqual("Uni 1", objectGraph.Universities[1].Name);
		Assert.AreEqual("Uni 2", objectGraph.Universities[2].Name);

		Assert.HasCount(2, objectGraph.Students);
		Assert.AreEqual("Student 1", objectGraph.Students[1].Name);
		Assert.AreEqual("Student 2", objectGraph.Students[2].Name);
	}

	/// <summary>
	/// Checks that ReadFromLysFiles reads the items of a partitioned collection from all partition
	/// files without marking anything modified.
	/// </summary>
	[TestMethod]
	public void ReadFromFilesWithPartition()
	{
		using var tempDir = new TempDirectory();
		File.WriteAllText(Path.Combine(tempDir.FullName, "universities.arts.lys"), """
			universities:
			  - id: 1
			    name: "Uni 1"
			    field: "arts"
			""");
		File.WriteAllText(Path.Combine(tempDir.FullName, "universities.business.lys"), """
			universities:
			  - id: 2
			    name: "Uni 2"
			    field: "business"
			""");

		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.PartitionSelector = u => u.Field.ToString().ToLowerInvariant();
		objectGraph.ReadFromLysFiles(tempDir.FullName);

		Assert.IsFalse(((IObjectCollection)objectGraph.Universities).IsModified);
		Assert.IsEmpty(((IObjectCollection)objectGraph.Universities).ModifiedPartitions);

		Assert.HasCount(2, objectGraph.Universities);
		Assert.AreEqual("Uni 1", objectGraph.Universities[1].Name);
		Assert.AreEqual("Uni 2", objectGraph.Universities[2].Name);
	}

	/// <summary>
	/// Checks that reading an item from a partition file other than its own marks the whole
	/// collection modified.
	/// </summary>
	[TestMethod]
	public void ReadWrongPartitionFromFiles()
	{
		using var tempDir = new TempDirectory();
		File.WriteAllText(Path.Combine(tempDir.FullName, "universities.arts.lys"), """
			universities:
			  - id: 2
			    name: "Uni 2"
			    field: "business"
			""");

		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.PartitionSelector = u => u.Field.ToString().ToLowerInvariant();

		objectGraph.ReadFromLysFiles(tempDir.FullName);

		Assert.IsTrue(((IObjectCollection)objectGraph.Universities).IsModified);
	}

	/// <summary>
	/// Checks that WriteToLysFiles writes each collection to its own file, without the items of the
	/// other collections.
	/// </summary>
	[TestMethod]
	public void WriteToFiles()
	{
		using var tempDir = new TempDirectory();

		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.Add(new()
		{
			Id = 1,
			Name = "Uni 1"
		});
		objectGraph.Universities.Add(new()
		{
			Id = 2,
			Name = "Uni 2"
		});

		objectGraph.Students.Add(new()
		{
			Id = 1,
			Name = "Student 1"
		});
		objectGraph.Students.Add(new()
		{
			Id = 2,
			Name = "Student 2"
		});

		objectGraph.WriteToLysFiles(tempDir.FullName);

		string universities = File.ReadAllText(Path.Combine(tempDir.FullName, "universities.lys"));
		string students = File.ReadAllText(Path.Combine(tempDir.FullName, "students.lys"));

		Assert.Contains("name: \"Uni 1\"", universities);
		Assert.Contains("name: \"Uni 2\"", universities);
		Assert.Contains("name: \"Student 1\"", students);
		Assert.Contains("name: \"Student 2\"", students);

		Assert.DoesNotContain("students:", universities);
		Assert.DoesNotContain("universities:", students);
	}

	/// <summary>
	/// Checks that WriteToLysFiles writes each item of a partitioned collection to the file of its
	/// partition only.
	/// </summary>
	[TestMethod]
	public void WriteToFilesWithPartition()
	{
		using var tempDir = new TempDirectory();

		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.PartitionSelector = u => u.Field.ToString().ToLowerInvariant();
		objectGraph.Universities.Add(new()
		{
			Id = 1,
			Name = "Uni 1",
			Field = UniField.Arts
		});
		objectGraph.Universities.Add(new()
		{
			Id = 2,
			Name = "Uni 2",
			Field = UniField.Arts
		});
		objectGraph.Universities.Add(new()
		{
			Id = 3,
			Name = "Uni 3",
			Field = UniField.Business
		});

		objectGraph.WriteToLysFiles(tempDir.FullName);

		string artsUniversities = File.ReadAllText(Path.Combine(tempDir.FullName, "universities.arts.lys"));
		string businessUniversities = File.ReadAllText(Path.Combine(tempDir.FullName, "universities.business.lys"));

		Assert.Contains("name: \"Uni 1\"", artsUniversities);
		Assert.Contains("name: \"Uni 2\"", artsUniversities);
		Assert.DoesNotContain("name: \"Uni 3\"", artsUniversities);

		Assert.DoesNotContain("name: \"Uni 1\"", businessUniversities);
		Assert.DoesNotContain("name: \"Uni 2\"", businessUniversities);
		Assert.Contains("name: \"Uni 3\"", businessUniversities);
	}

	/// <summary>
	/// Checks that WriteToLysFiles deletes the files of empty partitions and the unpartitioned file
	/// of a partitioned collection.
	/// </summary>
	[TestMethod]
	public void DeleteEmptyPartitionFiles()
	{
		using var tempDir = new TempDirectory();
		File.WriteAllText(Path.Combine(tempDir.FullName, "universities.lys"), "");
		File.WriteAllText(Path.Combine(tempDir.FullName, "universities.business.lys"), "");

		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.PartitionSelector = u => u.Field.ToString().ToLowerInvariant();
		objectGraph.Universities.Add(new()
		{
			Id = 1,
			Name = "Uni 1",
			Field = UniField.Arts
		});

		objectGraph.WriteToLysFiles(tempDir.FullName);

		Assert.IsTrue(File.Exists(Path.Combine(tempDir.FullName, "universities.arts.lys")));
		Assert.IsFalse(File.Exists(Path.Combine(tempDir.FullName, "universities.business.lys")));
		Assert.IsFalse(File.Exists(Path.Combine(tempDir.FullName, "universities.lys")));
	}

	/// <summary>
	/// Checks that WriteToLysFiles rewrites the files of a collection marked modified but not those
	/// of an unmodified collection.
	/// </summary>
	[TestMethod]
	public void OnlyWriteModifiedCollectionFiles()
	{
		using var tempDir = new TempDirectory();

		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.PartitionSelector = u => u.Field.ToString().ToLowerInvariant();
		objectGraph.Universities.Add(new()
		{
			Id = 1,
			Name = "Uni 1",
			Field = UniField.Arts
		});
		objectGraph.Universities.Add(new()
		{
			Id = 2,
			Name = "Uni 2",
			Field = UniField.Business
		});
		objectGraph.Students.Add(new()
		{
			Id = 1,
			Name = "Student 1"
		});

		objectGraph.WriteToLysFiles(tempDir.FullName);

		File.Delete(Path.Combine(tempDir.FullName, "universities.arts.lys"));
		File.Delete(Path.Combine(tempDir.FullName, "students.lys"));

		objectGraph.Universities.SetModified();

		objectGraph.WriteToLysFiles(tempDir.FullName);

		Assert.IsTrue(File.Exists(Path.Combine(tempDir.FullName, "universities.arts.lys")));
		Assert.IsTrue(File.Exists(Path.Combine(tempDir.FullName, "universities.business.lys")));
		Assert.IsFalse(File.Exists(Path.Combine(tempDir.FullName, "students.lys")));
	}

	/// <summary>
	/// Checks that WriteToLysFiles rewrites only the partition files of added or explicitly marked
	/// items, and no unmodified collection files.
	/// </summary>
	[TestMethod]
	public void OnlyWriteModifiedPartitionFiles()
	{
		using var tempDir = new TempDirectory();

		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.PartitionSelector = u => u.Field.ToString().ToLowerInvariant();
		objectGraph.Universities.Add(new()
		{
			Id = 1,
			Name = "Uni 1",
			Field = UniField.Arts
		});
		objectGraph.Students.Add(new()
		{
			Id = 1,
			Name = "Student 1"
		});

		// Write initial files
		objectGraph.WriteToLysFiles(tempDir.FullName);

		Assert.IsTrue(File.Exists(Path.Combine(tempDir.FullName, "universities.arts.lys")));
		Assert.IsFalse(File.Exists(Path.Combine(tempDir.FullName, "universities.business.lys")));
		Assert.IsTrue(File.Exists(Path.Combine(tempDir.FullName, "students.lys")));

		objectGraph.Universities.Add(new()
		{
			Id = 2,
			Name = "Uni 2",
			Field = UniField.Business
		});

		// Write after adding an item (also creates new partition)
		objectGraph.WriteToLysFiles(tempDir.FullName);

		Assert.IsTrue(File.Exists(Path.Combine(tempDir.FullName, "universities.arts.lys")));
		Assert.IsTrue(File.Exists(Path.Combine(tempDir.FullName, "universities.business.lys")));
		Assert.IsTrue(File.Exists(Path.Combine(tempDir.FullName, "students.lys")));

		// Now clean up to see that files are not created again
		File.Delete(Path.Combine(tempDir.FullName, "universities.arts.lys"));
		File.Delete(Path.Combine(tempDir.FullName, "students.lys"));

		objectGraph.Universities.SetModified(objectGraph.Universities[2]);
		objectGraph.WriteToLysFiles(tempDir.FullName);

		Assert.IsFalse(File.Exists(Path.Combine(tempDir.FullName, "universities.arts.lys")));
		Assert.IsTrue(File.Exists(Path.Combine(tempDir.FullName, "universities.business.lys")));
		Assert.IsFalse(File.Exists(Path.Combine(tempDir.FullName, "students.lys")));
	}

	/// <summary>
	/// Checks that a list of strings is read with both a raw multi-line string and a quoted string
	/// as elements.
	/// </summary>
	[TestMethod]
	public void ReadRawStringsInList()
	{
		string source = """
			universities:
			  - id: 1
			    managers:
			      - |
			        Line 1
			        Line 2
			      - "Quoted"
			""".ReplaceLineEndings("\r\n");

		var objectGraph = new MyObjectGraph();
		objectGraph.ReadLys(Encoding.UTF8.GetBytes(source));

		Assert.AreSequenceEqual(
			["Line 1\r\nLine 2", "Quoted"],
			objectGraph.Universities[1].Managers);
	}

	/// <summary>
	/// Checks that a written DateTime is read back with the same value and DateTimeKind.
	/// </summary>
	[TestMethod]
	[DataRow(DateTimeKind.Utc)]
	[DataRow(DateTimeKind.Local)]
	[DataRow(DateTimeKind.Unspecified)]
	public void ReadDateTimeWithKindAsWritten(DateTimeKind kind)
	{
		var dateTime = new DateTime(2024, 7, 31, 23, 58, 0, kind);
		var objectGraph = new MyObjectGraph();
		objectGraph.Students.Add(new StudentWithBirthDate { Id = 1, DateTime = dateTime });
		var stream = new MemoryStream();
		objectGraph.WriteLys(stream);

		var objectGraph2 = new MyObjectGraph();
		objectGraph2.ReadLys(stream.ToArray());

		DateTime? readDateTime = ((StudentWithBirthDate)objectGraph2.Students[1]).DateTime;
		Assert.AreEqual(kind, readDateTime?.Kind);
		Assert.AreEqual(dateTime, readDateTime);
	}

	/// <summary>
	/// Checks that a flags enum is read from none, a single value and comma-separated values.
	/// </summary>
	[TestMethod]
	public void ReadFlagsEnum()
	{
		string source = """
			universities:
			  - id: 1
			    name: "Uni 1"
			    supportedPatterns: "none"
			  - id: 2
			    name: "Uni 2"
			    supportedPatterns: "single"
			  - id: 3
			    name: "Uni 3"
			    supportedPatterns: "single,triple"
			""";

		var objectGraph = new MyObjectGraph();
		objectGraph.ReadLys(Encoding.UTF8.GetBytes(source));

		Assert.HasCount(3, objectGraph.Universities);
		Assert.AreEqual(SupportedPatterns.None, objectGraph.Universities[1].SupportedPatterns);
		Assert.AreEqual(SupportedPatterns.Single, objectGraph.Universities[2].SupportedPatterns);
		Assert.AreEqual(SupportedPatterns.Single | SupportedPatterns.Triple, objectGraph.Universities[3].SupportedPatterns);
	}

	/// <summary>
	/// Checks that a flags enum is written as none, a single value and comma-separated values.
	/// </summary>
	[TestMethod]
	public void WriteFlagsEnum()
	{
		using var tempDir = new TempDirectory();

		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.Add(new()
		{
			Id = 1,
			Name = "Uni 1",
			SupportedPatterns = SupportedPatterns.None
		});
		objectGraph.Universities.Add(new()
		{
			Id = 2,
			Name = "Uni 2",
			SupportedPatterns = SupportedPatterns.Single
		});
		objectGraph.Universities.Add(new()
		{
			Id = 3,
			Name = "Uni 3",
			SupportedPatterns = SupportedPatterns.Single | SupportedPatterns.Triple
		});

		objectGraph.WriteToLysFiles(tempDir.FullName);

		string universities = File.ReadAllText(Path.Combine(tempDir.FullName, "universities.lys"));

		Assert.Contains("supportedPatterns: \"none\"", universities);
		Assert.Contains("supportedPatterns: \"single\"", universities);
		Assert.Contains("supportedPatterns: \"single,triple\"", universities);
	}

	/// <summary>
	/// Checks that writing the whole graph to a stream resets IsModified and ModifiedPartitions.
	/// </summary>
	[TestMethod]
	public void ClearModifiedPartitionsWhenWritingToStream()
	{
		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.PartitionSelector = u => u.Field.ToString().ToLowerInvariant();
		objectGraph.Universities.Add(new() { Id = 1, Field = UniField.Arts });
		var collection = (IObjectCollection)objectGraph.Universities;

		using var stream = new MemoryStream();
		objectGraph.WriteLys(stream);

		Assert.IsFalse(collection.IsModified);
		Assert.IsEmpty(collection.ModifiedPartitions);
	}

	/// <summary>
	/// Checks that a write that fails because of an invalid property name keeps the existing file
	/// unchanged and leaves no other file behind.
	/// </summary>
	[TestMethod]
	public void KeepExistingFileWhenWriteFails()
	{
		using var tempDir = new TempDirectory();
		var objectGraph = new MyObjectGraph();
		objectGraph.Courses.Add(new() { CourseId = "intro", Name = "Intro" });
		objectGraph.WriteToLysFiles(tempDir.FullName);
		string fileName = Path.Combine(tempDir.FullName, "courses.lys");
		string writtenText = File.ReadAllText(fileName);
		objectGraph.Courses.Add(new() { CourseId = "bad", Content = new JsonObject { [" a"] = 1 } });

		Assert.ThrowsExactly<ArgumentException>(() => objectGraph.WriteToLysFiles(tempDir.FullName));

		Assert.AreEqual(writtenText, File.ReadAllText(fileName));
		Assert.AreSequenceEqual([fileName], Directory.GetFiles(tempDir.FullName));
	}

	/// <summary>
	/// Checks that removing an item rewrites its partition file without that item.
	/// </summary>
	[TestMethod]
	public void RewritePartitionFileWithoutRemovedItem()
	{
		using var tempDir = new TempDirectory();
		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.PartitionSelector = u => u.Field.ToString().ToLowerInvariant();
		objectGraph.Universities.Add(new() { Id = 1, Name = "Uni 1", Field = UniField.Arts });
		objectGraph.Universities.Add(new() { Id = 2, Name = "Uni 2", Field = UniField.Arts });
		objectGraph.WriteToLysFiles(tempDir.FullName);

		objectGraph.Universities.Remove(2);
		objectGraph.WriteToLysFiles(tempDir.FullName);

		string arts = File.ReadAllText(Path.Combine(tempDir.FullName, "universities.arts.lys"));
		Assert.Contains("name: \"Uni 1\"", arts);
		Assert.DoesNotContain("name: \"Uni 2\"", arts);
	}

	/// <summary>
	/// Checks that a collection read from a single file is written to partition files once it has a
	/// PartitionSelector, and the single file is deleted.
	/// </summary>
	[TestMethod]
	public void MoveCollectionFileIntoPartitionFiles()
	{
		using var tempDir = new TempDirectory();
		File.WriteAllText(Path.Combine(tempDir.FullName, "universities.lys"), """
			universities:
			  - id: 1
			    field: "arts"
			  - id: 2
			    field: "business"
			""");
		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.PartitionSelector = u => u.Field.ToString().ToLowerInvariant();

		objectGraph.ReadFromLysFiles(tempDir.FullName);
		objectGraph.WriteToLysFiles(tempDir.FullName);

		Assert.AreSequenceEqual(
			["universities.arts.lys", "universities.business.lys"],
			Directory.GetFiles(tempDir.FullName).Select(Path.GetFileName),
			SequenceOrder.InAnyOrder);
	}

	/// <summary>
	/// Checks that multi-line strings with trailing line breaks, leading spaces or empty lines are
	/// read back unchanged from files.
	/// </summary>
	[TestMethod]
	[DataRow("line 1\nline 2")]
	[DataRow("line 1\nline 2\n")]
	[DataRow("  line 1\n  line 2")]
	[DataRow("line 1\r\n\r\nline 2")]
	public void KeepMultiLineStringInFiles(string name)
	{
		using var tempDir = new TempDirectory();
		var objectGraph = new MyObjectGraph();
		objectGraph.Courses.Add(new() { CourseId = "intro", Name = name });
		objectGraph.WriteToLysFiles(tempDir.FullName);

		var readGraph = new MyObjectGraph();
		readGraph.ReadFromLysFiles(tempDir.FullName);

		Assert.AreEqual(name, readGraph.Courses["intro"].Name);
	}
}
