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
	/// <summary>
	/// Checks that an item with a null type name is read as the base type.
	/// </summary>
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

		Assert.IsExactInstanceOfType<StudentWithBirthDate>(objectGraph.Students[1]);
	}

	/// <summary>
	/// Checks that an empty JSON object is read as a graph with empty collections.
	/// </summary>
	[TestMethod]
	public void ReadEmptyObject()
	{
		var objectGraph2 = new MyObjectGraph();
		objectGraph2.ReadJson(Encoding.UTF8.GetBytes("{}"));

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
		objectGraph.WriteJson(stream);

		var objectGraph2 = new MyObjectGraph();
		objectGraph2.ReadJson(stream.ToArray());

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

	/// <summary>
	/// Checks that a null value of a non-nullable property keeps the property's initial value.
	/// </summary>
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

	/// <summary>
	/// Checks that a null value of a list property keeps the initial empty list.
	/// </summary>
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

	/// <summary>
	/// Checks that properties missing from the document keep their initial values.
	/// </summary>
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

	/// <summary>
	/// Checks that ReadFromJsonFiles reads each collection from its own file.
	/// </summary>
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

		Assert.HasCount(2, objectGraph.Universities);
		Assert.AreEqual("Uni 1", objectGraph.Universities[1].Name);
		Assert.AreEqual("Uni 2", objectGraph.Universities[2].Name);

		Assert.HasCount(2, objectGraph.Students);
		Assert.AreEqual("Student 1", objectGraph.Students[1].Name);
		Assert.AreEqual("Student 2", objectGraph.Students[2].Name);
	}

	/// <summary>
	/// Checks that ReadFromJsonFiles reads the items of a partitioned collection from all partition
	/// files without marking anything modified.
	/// </summary>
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

	/// <summary>
	/// Checks that WriteToJsonFiles writes each collection to its own file, without the items of
	/// the other collections.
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

	/// <summary>
	/// Checks that WriteToJsonFiles writes each item of a partitioned collection to the file of its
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

	/// <summary>
	/// Checks that WriteToJsonFiles deletes the files of empty partitions and the unpartitioned
	/// file of a partitioned collection.
	/// </summary>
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

	/// <summary>
	/// Checks that WriteToJsonFiles rewrites the files of a collection marked modified but not
	/// those of an unmodified collection.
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

		objectGraph.WriteToJsonFiles(tempDir.FullName);

		File.Delete(Path.Combine(tempDir.FullName, "universities.arts.json"));
		File.Delete(Path.Combine(tempDir.FullName, "students.json"));

		objectGraph.Universities.SetModified();

		objectGraph.WriteToJsonFiles(tempDir.FullName);

		Assert.IsTrue(File.Exists(Path.Combine(tempDir.FullName, "universities.arts.json")));
		Assert.IsTrue(File.Exists(Path.Combine(tempDir.FullName, "universities.business.json")));
		Assert.IsFalse(File.Exists(Path.Combine(tempDir.FullName, "students.json")));
	}

	/// <summary>
	/// Checks that WriteToJsonFiles rewrites only the partition files of added or explicitly marked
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
		objectGraph.WriteJson(stream);

		Assert.IsFalse(collection.IsModified);
		Assert.IsEmpty(collection.ModifiedPartitions);
	}

	/// <summary>
	/// Checks that writing a single collection to a stream resets its IsModified and
	/// ModifiedPartitions.
	/// </summary>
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
		Assert.IsEmpty(collection.ModifiedPartitions);
	}

	/// <summary>
	/// Checks that dates and times are written in ISO format whatever the current culture.
	/// </summary>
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

	/// <summary>
	/// Checks that dates and times in ISO format are read correctly whatever the current culture.
	/// </summary>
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

	/// <summary>
	/// Checks that a write that fails because of an invalid value keeps the existing file unchanged
	/// and leaves no other file behind.
	/// </summary>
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
		objectGraph.WriteToJsonFiles(tempDir.FullName);

		objectGraph.Universities.Remove(2);
		objectGraph.WriteToJsonFiles(tempDir.FullName);

		string arts = File.ReadAllText(Path.Combine(tempDir.FullName, "universities.arts.json"));
		Assert.Contains("\"name\":\"Uni 1\"", arts);
		Assert.DoesNotContain("\"name\":\"Uni 2\"", arts);
	}

	/// <summary>
	/// Checks that a collection read from a single file is written to partition files once it has a
	/// PartitionSelector, and the single file is deleted.
	/// </summary>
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

		Assert.AreSequenceEqual(
			["universities.arts.json", "universities.business.json"],
			Directory.GetFiles(tempDir.FullName).Select(Path.GetFileName),
			SequenceOrder.InAnyOrder);
	}

	/// <summary>
	/// Checks that writing a single collection to a stream writes a JSON array of its items only.
	/// </summary>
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
