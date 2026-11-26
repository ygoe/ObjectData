using System.Text;
using System.Text.Json.Nodes;

namespace Unclassified.ObjectData.UnitTests;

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
		Assert.IsInstanceOfType<Student>(objectGraph.Students[1]);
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

		Assert.IsTrue(universities.Contains("name: \"Uni 1\""));
		Assert.IsTrue(universities.Contains("name: \"Uni 2\""));
		Assert.IsTrue(students.Contains("name: \"Student 1\""));
		Assert.IsTrue(students.Contains("name: \"Student 2\""));

		Assert.IsFalse(universities.Contains("students:"));
		Assert.IsFalse(students.Contains("universities:"));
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

		Assert.IsTrue(artsUniversities.Contains("name: \"Uni 1\""));
		Assert.IsTrue(artsUniversities.Contains("name: \"Uni 2\""));
		Assert.IsFalse(artsUniversities.Contains("name: \"Uni 3\""));

		Assert.IsFalse(businessUniversities.Contains("name: \"Uni 1\""));
		Assert.IsFalse(businessUniversities.Contains("name: \"Uni 2\""));
		Assert.IsTrue(businessUniversities.Contains("name: \"Uni 3\""));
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

		// Also test remove methods (by key and item)
		objectGraph.Universities.Remove(1);
		objectGraph.Universities.Remove(objectGraph.Universities[2]);
		// Non-existent keys/items have no effect
		objectGraph.Students.Remove(101);
		objectGraph.Students.Remove(new Student { Id = 102 });
		objectGraph.WriteToLysFiles(tempDir.FullName);

		Assert.IsFalse(File.Exists(Path.Combine(tempDir.FullName, "universities.arts.lys")));
		Assert.IsFalse(File.Exists(Path.Combine(tempDir.FullName, "universities.business.lys")));
		Assert.IsFalse(File.Exists(Path.Combine(tempDir.FullName, "students.lys")));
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

		Assert.IsTrue(universities.Contains("supportedPatterns: \"none\""));
		Assert.IsTrue(universities.Contains("supportedPatterns: \"single\""));
		Assert.IsTrue(universities.Contains("supportedPatterns: \"single,triple\""));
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
}
