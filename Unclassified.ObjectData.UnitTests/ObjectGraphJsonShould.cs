using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Unclassified.ObjectData.UnitTests;

/// <summary>
/// Shows how ObjectGraph reads and writes Json documents and files.
/// </summary>
[TestClass]
public class ObjectGraphJsonShould
{
	[TestMethod]
	public void ReadNullTypeName()
	{
		string source = """
			{
			  "students": [{
			    "id": 1,
			    "type": null
			  }]
			}
			""";

		var objectGraph = new MyObjectGraph();
		objectGraph.ReadJson(Encoding.UTF8.GetBytes(source));

		Assert.AreEqual(0, objectGraph.Universities.Count);
		Assert.AreEqual(1, objectGraph.Students.Count);
		Assert.AreEqual(typeof(Student), objectGraph.Students[1].GetType());
	}

	[TestMethod]
	public void SkipSubobjectBeforeTypeName()
	{
		string source = """
			{
			  "students": [{
			    "id": 1,
			    "unused": {
			      "a": 1
				},
			    "type": "withBirthDate"
			  }]
			}
			""";

		var objectGraph = new MyObjectGraph();
		objectGraph.ReadJson(Encoding.UTF8.GetBytes(source));

		Assert.AreEqual(0, objectGraph.Universities.Count);
		Assert.AreEqual(1, objectGraph.Students.Count);
		Assert.IsInstanceOfType<StudentWithBirthDate>(objectGraph.Students[1]);
	}

	[TestMethod]
	public void SkipListBeforeTypeName()
	{
		string source = """
			{
			  "students": [{
			    "id": 1,
			    "unused": [1, 2],
			    "type": "withBirthDate"
			  }]
			}
			""";

		var objectGraph = new MyObjectGraph();
		objectGraph.ReadJson(Encoding.UTF8.GetBytes(source));

		Assert.AreEqual(typeof(StudentWithBirthDate), objectGraph.Students[1].GetType());
	}

	[TestMethod]
	public void ReadEmptyObject()
	{
		var objectGraph2 = new MyObjectGraph();
		objectGraph2.ReadJson(Encoding.UTF8.GetBytes("{}"));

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
		objectGraph.WriteJson(stream);

		var objectGraph2 = new MyObjectGraph();
		objectGraph2.ReadJson(stream.ToArray());

		Assert.AreEqual(1, objectGraph2.Universities.Count);
		Assert.AreEqual("Uni 1", objectGraph2.Universities[1].Name);

		Assert.AreEqual(0, objectGraph2.Students.Count);
	}

	[TestMethod]
	public void ReadNullOverInitialValue()
	{
		string source = """
			{
			  "universities": [{
			    "id": 1,
			    "motto": null,
			    "rank": null
			  }]
			}
			""";

		var objectGraph = new MyObjectGraph();
		objectGraph.ReadJson(Encoding.UTF8.GetBytes(source));

		Assert.IsNull(objectGraph.Universities[1].Motto);
		Assert.IsNull(objectGraph.Universities[1].Rank);
	}

	[TestMethod]
	public void KeepInitialValueOfNonNullablePropertyForNull()
	{
		string source = """
			{
			  "universities": [{
			    "id": 1,
			    "country": null
			  }]
			}
			""";

		var objectGraph = new MyObjectGraph();
		objectGraph.ReadJson(Encoding.UTF8.GetBytes(source));

		Assert.AreEqual("Initial country", objectGraph.Universities[1].Country);
	}

	[TestMethod]
	public void KeepInitialListForNull()
	{
		string source = """
			{
			  "universities": [{
			    "id": 1,
			    "managers": null
			  }]
			}
			""";

		var objectGraph = new MyObjectGraph();
		objectGraph.ReadJson(Encoding.UTF8.GetBytes(source));

		Assert.IsNotNull(objectGraph.Universities[1].Managers);
		Assert.IsEmpty(objectGraph.Universities[1].Managers);
	}

	[TestMethod]
	public void KeepInitialValueOfMissingProperty()
	{
		string source = """
			{
			  "universities": [{
			    "id": 1
			  }]
			}
			""";

		var objectGraph = new MyObjectGraph();
		objectGraph.ReadJson(Encoding.UTF8.GetBytes(source));

		Assert.AreEqual("Initial motto", objectGraph.Universities[1].Motto);
		Assert.AreEqual(1, objectGraph.Universities[1].Rank);
	}

	[TestMethod]
	public void ReadFromFiles()
	{
		using var tempDir = new TempDirectory();
		File.WriteAllText(Path.Combine(tempDir.FullName, "universities.json"), """
			{
			  "universities": [{
			    "id": 1,
			    "name": "Uni 1"
			  }, {
			    "id": 2,
			    "name": "Uni 2"
			  }]
			}
			""");
		File.WriteAllText(Path.Combine(tempDir.FullName, "students.json"), """
			{
			  "students": [{
			    "id": 1,
			    "name": "Student 1"
			  }, {
			    "id": 2,
			    "name": "Student 2"
			  }]
			}
			""");

		var objectGraph = new MyObjectGraph();
		objectGraph.ReadFromJsonFiles(tempDir.FullName);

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
		File.WriteAllText(Path.Combine(tempDir.FullName, "universities.arts.json"), """
			{
			  "universities": [{
			    "id": 1,
			    "name": "Uni 1",
			    "field": "arts"
			  }]
			}
			""");
		File.WriteAllText(Path.Combine(tempDir.FullName, "universities.business.json"), """
			{
			  "universities": [{
			    "id": 2,
			    "name": "Uni 2",
			    "field": "business"
			  }]
			}
			""");

		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.PartitionSelector = u => u.Field.ToString().ToLowerInvariant();
		objectGraph.ReadFromJsonFiles(tempDir.FullName);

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
		File.WriteAllText(Path.Combine(tempDir.FullName, "universities.arts.json"), """
			{
			  "universities": [{
			    "id": 2,
			    "name": "Uni 2",
			    "field": "business"
			  }]
			}
			""");

		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.PartitionSelector = u => u.Field.ToString().ToLowerInvariant();

		objectGraph.ReadFromJsonFiles(tempDir.FullName);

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

		objectGraph.WriteToJsonFiles(tempDir.FullName);

		string universities = File.ReadAllText(Path.Combine(tempDir.FullName, "universities.json"));
		string students = File.ReadAllText(Path.Combine(tempDir.FullName, "students.json"));

		Assert.Contains("\"name\":\"Uni 1\"", universities);
		Assert.Contains("\"name\":\"Uni 2\"", universities);
		Assert.Contains("\"name\":\"Student 1\"", students);
		Assert.Contains("\"name\":\"Student 2\"", students);

		Assert.DoesNotContain("\"students\":", universities);
		Assert.DoesNotContain("\"universities\":", students);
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

		objectGraph.WriteToJsonFiles(tempDir.FullName);

		string artsUniversities = File.ReadAllText(Path.Combine(tempDir.FullName, "universities.arts.json"));
		string businessUniversities = File.ReadAllText(Path.Combine(tempDir.FullName, "universities.business.json"));

		Assert.Contains("\"name\":\"Uni 1\"", artsUniversities);
		Assert.Contains("\"name\":\"Uni 2\"", artsUniversities);
		Assert.DoesNotContain("\"name\":\"Uni 3\"", artsUniversities);

		Assert.DoesNotContain("\"name\":\"Uni 1\"", businessUniversities);
		Assert.DoesNotContain("\"name\":\"Uni 2\"", businessUniversities);
		Assert.Contains("\"name\":\"Uni 3\"", businessUniversities);
	}

	[TestMethod]
	public void DeleteEmptyPartitionFiles()
	{
		using var tempDir = new TempDirectory();
		File.WriteAllText(Path.Combine(tempDir.FullName, "universities.json"), "");
		File.WriteAllText(Path.Combine(tempDir.FullName, "universities.business.json"), "");

		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.PartitionSelector = u => u.Field.ToString().ToLowerInvariant();
		objectGraph.Universities.Add(new()
		{
			Id = 1,
			Name = "Uni 1",
			Field = UniField.Arts
		});

		objectGraph.WriteToJsonFiles(tempDir.FullName);

		Assert.IsTrue(File.Exists(Path.Combine(tempDir.FullName, "universities.arts.json")));
		Assert.IsFalse(File.Exists(Path.Combine(tempDir.FullName, "universities.business.json")));
		Assert.IsFalse(File.Exists(Path.Combine(tempDir.FullName, "universities.json")));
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

		objectGraph.WriteToJsonFiles(tempDir.FullName);

		File.Delete(Path.Combine(tempDir.FullName, "universities.arts.json"));
		File.Delete(Path.Combine(tempDir.FullName, "students.json"));

		objectGraph.Universities.SetModified();

		objectGraph.WriteToJsonFiles(tempDir.FullName);

		Assert.IsTrue(File.Exists(Path.Combine(tempDir.FullName, "universities.arts.json")));
		Assert.IsTrue(File.Exists(Path.Combine(tempDir.FullName, "universities.business.json")));
		Assert.IsFalse(File.Exists(Path.Combine(tempDir.FullName, "students.json")));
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
		objectGraph.WriteToJsonFiles(tempDir.FullName);

		Assert.IsTrue(File.Exists(Path.Combine(tempDir.FullName, "universities.arts.json")));
		Assert.IsFalse(File.Exists(Path.Combine(tempDir.FullName, "universities.business.json")));
		Assert.IsTrue(File.Exists(Path.Combine(tempDir.FullName, "students.json")));

		objectGraph.Universities.Add(new()
		{
			Id = 2,
			Name = "Uni 2",
			Field = UniField.Business
		});

		// Write after adding an item (also creates new partition)
		objectGraph.WriteToJsonFiles(tempDir.FullName);

		Assert.IsTrue(File.Exists(Path.Combine(tempDir.FullName, "universities.arts.json")));
		Assert.IsTrue(File.Exists(Path.Combine(tempDir.FullName, "universities.business.json")));
		Assert.IsTrue(File.Exists(Path.Combine(tempDir.FullName, "students.json")));

		// Now clean up to see that files are not created again
		File.Delete(Path.Combine(tempDir.FullName, "universities.arts.json"));
		File.Delete(Path.Combine(tempDir.FullName, "students.json"));

		objectGraph.Universities.SetModified(objectGraph.Universities[2]);
		objectGraph.WriteToJsonFiles(tempDir.FullName);

		Assert.IsFalse(File.Exists(Path.Combine(tempDir.FullName, "universities.arts.json")));
		Assert.IsTrue(File.Exists(Path.Combine(tempDir.FullName, "universities.business.json")));
		Assert.IsFalse(File.Exists(Path.Combine(tempDir.FullName, "students.json")));
	}

	[TestMethod]
	public void ClearModifiedPartitionsWhenWritingToStream()
	{
		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.PartitionSelector = u => u.Field.ToString().ToLowerInvariant();
		objectGraph.Universities.Add(new() { Id = 1, Field = UniField.Arts });
		var collection = (IObjectCollection)objectGraph.Universities;

		using var stream = new MemoryStream();
		objectGraph.WriteJson(stream);

		Assert.IsFalse(collection.IsModified);
		Assert.AreEqual(0, collection.ModifiedPartitions.Count);
	}

	[TestMethod]
	public void ClearModifiedPartitionsWhenWritingCollectionToStream()
	{
		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.PartitionSelector = u => u.Field.ToString().ToLowerInvariant();
		objectGraph.Universities.Add(new() { Id = 1, Field = UniField.Arts });
		var collection = (IObjectCollection)objectGraph.Universities;

		using var stream = new MemoryStream();
		objectGraph.WriteJson(stream, "universities");

		Assert.IsFalse(collection.IsModified);
		Assert.AreEqual(0, collection.ModifiedPartitions.Count);
	}

	[TestMethod, DoNotParallelize]
	[DataRow("fi-FI")]
	[DataRow("th-TH")]
	public void WriteDateAndTimeIndependentOfCulture(string cultureName)
	{
		var objectGraph = new MyObjectGraph();
		objectGraph.Students.Add(new StudentWithBirthDate
		{
			Id = 1,
			BirthDate = new DateOnly(2001, 2, 3),
			BirthTime = new TimeOnly(4, 5, 6, 7, 8)
		});
		var stream = new MemoryStream();

		CultureInfo originalCulture = CultureInfo.CurrentCulture;
		try
		{
			CultureInfo.CurrentCulture = new CultureInfo(cultureName);
			objectGraph.WriteJson(stream);
		}
		finally
		{
			CultureInfo.CurrentCulture = originalCulture;
		}

		string json = Encoding.UTF8.GetString(stream.ToArray());
		Assert.Contains("\"birthDate\":\"2001-02-03\"", json);
		Assert.Contains("\"birthTime\":\"04:05:06.0070080\"", json);
	}

	[TestMethod, DoNotParallelize]
	[DataRow("fi-FI")]
	[DataRow("th-TH")]
	public void ReadDateAndTimeIndependentOfCulture(string cultureName)
	{
		string source = """
			{
			  "students": [{
			    "id": 1,
			    "type": "withBirthDate",
			    "birthDate": "2001-02-03",
			    "birthTime": "04:05:06.0070080"
			  }]
			}
			""";
		var objectGraph = new MyObjectGraph();

		CultureInfo originalCulture = CultureInfo.CurrentCulture;
		try
		{
			CultureInfo.CurrentCulture = new CultureInfo(cultureName);
			objectGraph.ReadJson(Encoding.UTF8.GetBytes(source));
		}
		finally
		{
			CultureInfo.CurrentCulture = originalCulture;
		}

		var student = (StudentWithBirthDate)objectGraph.Students[1];
		Assert.AreEqual(new DateOnly(2001, 2, 3), student.BirthDate);
		Assert.AreEqual(new TimeOnly(4, 5, 6, 7, 8), student.BirthTime);
	}

	[TestMethod]
	public void KeepExistingFileWhenWriteFails()
	{
		using var tempDir = new TempDirectory();
		var objectGraph = new MyObjectGraph();
		objectGraph.Courses.Add(new() { CourseId = "intro", Name = "Intro" });
		objectGraph.WriteToJsonFiles(tempDir.FullName);
		string fileName = Path.Combine(tempDir.FullName, "courses.json");
		string writtenText = File.ReadAllText(fileName);
		objectGraph.Courses.Add(new() { CourseId = "bad", Content = new JsonObject { ["a"] = double.NaN } });

		Assert.ThrowsExactly<ArgumentException>(() => objectGraph.WriteToJsonFiles(tempDir.FullName));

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
		objectGraph.WriteToJsonFiles(tempDir.FullName);

		objectGraph.Universities.Remove(2);
		objectGraph.WriteToJsonFiles(tempDir.FullName);

		string arts = File.ReadAllText(Path.Combine(tempDir.FullName, "universities.arts.json"));
		Assert.Contains("\"name\":\"Uni 1\"", arts);
		Assert.DoesNotContain("\"name\":\"Uni 2\"", arts);
	}

	[TestMethod]
	public void MoveCollectionFileIntoPartitionFiles()
	{
		using var tempDir = new TempDirectory();
		File.WriteAllText(
			Path.Combine(tempDir.FullName, "universities.json"),
			"""{"universities":[{"id":1,"field":"arts"},{"id":2,"field":"business"}]}""");
		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.PartitionSelector = u => u.Field.ToString().ToLowerInvariant();

		objectGraph.ReadFromJsonFiles(tempDir.FullName);
		objectGraph.WriteToJsonFiles(tempDir.FullName);

		CollectionAssert.AreEquivalent(
			new[] { "universities.arts.json", "universities.business.json" },
			Directory.GetFiles(tempDir.FullName).Select(Path.GetFileName).ToArray());
	}

	[TestMethod]
	public void WriteSingleCollectionAsArray()
	{
		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.Add(new() { Id = 1, Name = "Uni 1" });
		objectGraph.Students.Add(new() { Id = 7 });
		using var stream = new MemoryStream();

		objectGraph.WriteJson(stream, "universities");

		using var document = JsonDocument.Parse(stream.ToArray());
		Assert.AreEqual(JsonValueKind.Array, document.RootElement.ValueKind);
		Assert.AreEqual(1, document.RootElement.GetArrayLength());
		Assert.AreEqual(1, document.RootElement[0].GetProperty("id").GetInt32());
		Assert.AreEqual("Uni 1", document.RootElement[0].GetProperty("name").GetString());
	}
}
