using System.Text;
using System.Text.Json.Nodes;

namespace Unclassified.ObjectData.UnitTests;

/// <summary>
/// Shows how ObjectGraph reads and writes Lys documents and files.
/// </summary>
[TestClass]
public class ObjectGraphLysShould
{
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

		Assert.AreEqual(0, objectGraph.Universities.Count);
		Assert.AreEqual(1, objectGraph.Students.Count);
		Assert.AreEqual(typeof(Student), objectGraph.Students[1].GetType());
	}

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

		Assert.AreEqual(0, objectGraph.Universities.Count);
		Assert.AreEqual(1, objectGraph.Students.Count);
		Assert.IsInstanceOfType<StudentWithBirthDate>(objectGraph.Students[1]);
	}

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

		Assert.AreEqual(typeof(StudentWithBirthDate), objectGraph.Students[1].GetType());
	}

	[TestMethod]
	public void ReadEmptySource()
	{
		var objectGraph2 = new MyObjectGraph();
		objectGraph2.ReadLys([]);

		Assert.AreEqual(0, objectGraph2.Universities.Count);
		Assert.AreEqual(0, objectGraph2.Students.Count);
	}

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

		Assert.AreEqual(1, objectGraph2.Universities.Count);
		Assert.AreEqual("Uni 1", objectGraph2.Universities[1].Name);

		Assert.AreEqual(0, objectGraph2.Students.Count);
	}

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

		Assert.AreEqual(2, objectGraph.Universities.Count);
		Assert.AreEqual("Uni 1", objectGraph.Universities[1].Name);
		Assert.AreEqual("Uni 2", objectGraph.Universities[2].Name);

		Assert.AreEqual(2, objectGraph.Students.Count);
		Assert.AreEqual("Student 1", objectGraph.Students[1].Name);
		Assert.AreEqual("Student 2", objectGraph.Students[2].Name);
	}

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
		Assert.AreEqual(0, ((IObjectCollection)objectGraph.Universities).ModifiedPartitions.Count);

		Assert.AreEqual(2, objectGraph.Universities.Count);
		Assert.AreEqual("Uni 1", objectGraph.Universities[1].Name);
		Assert.AreEqual("Uni 2", objectGraph.Universities[2].Name);
	}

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
			""";

		var objectGraph = new MyObjectGraph();
		objectGraph.ReadLys(Encoding.UTF8.GetBytes(source));

		CollectionAssert.AreEqual(
			new[] { "Line 1\r\nLine 2", "Quoted" },
			objectGraph.Universities[1].Managers);
	}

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

		Assert.AreEqual(3, objectGraph.Universities.Count);
		Assert.AreEqual(SupportedPatterns.None, objectGraph.Universities[1].SupportedPatterns);
		Assert.AreEqual(SupportedPatterns.Single, objectGraph.Universities[2].SupportedPatterns);
		Assert.AreEqual(SupportedPatterns.Single | SupportedPatterns.Triple, objectGraph.Universities[3].SupportedPatterns);
	}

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
		Assert.AreEqual(0, collection.ModifiedPartitions.Count);
	}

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
		CollectionAssert.AreEqual(new[] { fileName }, Directory.GetFiles(tempDir.FullName));
	}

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

		CollectionAssert.AreEquivalent(
			new[] { "universities.arts.lys", "universities.business.lys" },
			Directory.GetFiles(tempDir.FullName).Select(Path.GetFileName).ToArray());
	}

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
