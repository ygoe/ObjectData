using System.Text.Json.Nodes;

namespace Unclassified.ObjectData.UnitTests;

/// <summary>
/// Shows what an ObjectGraph keeps through writing and reading it, in both formats.
/// </summary>
[TestClass]
public class ObjectGraphShould
{
	/// <summary>
	/// Checks that string, number and boolean properties, also null ones, keep their values through
	/// writing and reading the graph.
	/// </summary>
	[TestMethod]
	[DataRow("Lys")]
	[DataRow("Json")]
	public void KeepScalarProperties(string format)
	{
		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.Add(new() { Id = 1, Name = "Uni 1", Score = 5 });
		objectGraph.Universities.Add(new() { Id = 2, Name = null, Score = null });
		objectGraph.Students.Add(new() { Id = 1, IsActive = true });
		objectGraph.Students.Add(new() { Id = 2, IsActive = false });

		var readGraph = GraphRoundTrip.Copy(objectGraph, format);

		Assert.AreEqual("Uni 1", readGraph.Universities[1].Name);
		Assert.AreEqual(5, readGraph.Universities[1].Score);
		Assert.IsNull(readGraph.Universities[2].Name);
		Assert.IsNull(readGraph.Universities[2].Score);
		Assert.IsTrue(readGraph.Students[1].IsActive);
		Assert.IsFalse(readGraph.Students[2].IsActive);
	}

	/// <summary>
	/// Checks that enum properties, nullable enum properties and lists of them keep their values
	/// through writing and reading the graph.
	/// </summary>
	[TestMethod]
	[DataRow("Lys")]
	[DataRow("Json")]
	public void KeepEnumProperties(string format)
	{
		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.Add(new() { Id = 1, Field = UniField.Technical });
		objectGraph.Universities.Add(new()
		{
			Id = 2,
			Field = UniField.Arts,
			SecondField = UniField.OldLanguages,
			MoreFields = [UniField.Arts, UniField.Music],
			MaybeMoreFields = [UniField.Technical, null]
		});

		var readGraph = GraphRoundTrip.Copy(objectGraph, format);

		Assert.AreEqual(UniField.Technical, readGraph.Universities[1].Field);
		Assert.IsNull(readGraph.Universities[1].SecondField);
		Assert.AreEqual(UniField.Arts, readGraph.Universities[2].Field);
		Assert.AreEqual(UniField.OldLanguages, readGraph.Universities[2].SecondField);
		Assert.AreSequenceEqual([UniField.Arts, UniField.Music], readGraph.Universities[2].MoreFields);
		Assert.AreSequenceEqual(
			[UniField.Technical, null],
			readGraph.Universities[2].MaybeMoreFields);
	}

	/// <summary>
	/// Checks that empty and filled lists of strings and numbers keep their elements through
	/// writing and reading the graph.
	/// </summary>
	[TestMethod]
	[DataRow("Lys")]
	[DataRow("Json")]
	public void KeepListsOfScalars(string format)
	{
		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.Add(new() { Id = 1, Managers = [] });
		objectGraph.Universities.Add(new() { Id = 2, Managers = ["Alice", "Bob"] });
		objectGraph.Students.Add(new() { Id = 1, ExternalIds = [234, 567] });

		var readGraph = GraphRoundTrip.Copy(objectGraph, format);

		Assert.IsEmpty(readGraph.Universities[1].Managers);
		Assert.AreSequenceEqual(["Alice", "Bob"], readGraph.Universities[2].Managers);
		Assert.AreSequenceEqual([234, 567], readGraph.Students[1].ExternalIds);
	}

	/// <summary>
	/// Checks that a foreign model property and a list of them keep their values through the
	/// serializer extension methods for the foreign type.
	/// </summary>
	[TestMethod]
	[DataRow("Lys")]
	[DataRow("Json")]
	public void KeepForeignModelsThroughSerializerExtensions(string format)
	{
		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.Add(new()
		{
			Id = 1,
			ForeignModel = new() { Value = "ext value" },
			ForeignModels = [new() { Value = "ext value1" }, new() { Value = "ext value2" }]
		});

		var readGraph = GraphRoundTrip.Copy(objectGraph, format);

		Assert.AreEqual("ext value", readGraph.Universities[1].ForeignModel?.Value);
		Assert.AreSequenceEqual(
			["ext value1", "ext value2"],
			readGraph.Universities[1].ForeignModels.Select(m => m.Value));
	}

	/// <summary>
	/// Checks that a property and a list of a type with a custom serializer keep their values
	/// through writing and reading the graph.
	/// </summary>
	[TestMethod]
	[DataRow("Lys")]
	[DataRow("Json")]
	public void KeepValuesThroughCustomSerializers(string format)
	{
		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.Add(new()
		{
			Id = 1,
			SimpleForeignModel = new() { Value = "simple string" },
			SimpleForeignModels = [new() { Value = "simple string1" }, new() { Value = "simple string2" }]
		});

		var readGraph = GraphRoundTrip.Copy(objectGraph, format);

		Assert.AreEqual("simple string", readGraph.Universities[1].SimpleForeignModel.Value);
		Assert.AreSequenceEqual(
			["simple string1", "simple string2"],
			readGraph.Universities[1].SimpleForeignModels.Select(m => m.Value));
	}

	/// <summary>
	/// Checks that a property with its own serializer is written by that serializer, and another
	/// property of the same type by the serializer for the type.
	/// </summary>
	[TestMethod]
	[DataRow("Lys", "simpleForeignModel: \"simple string\"", "- \"alt:simple string1\"")]
	[DataRow("Json", "\"simpleForeignModel\":\"simple string\"", "[\"alt:simple string1\"]")]
	public void PreferPropertySerializerOverTypeSerializer(
		string format,
		string expectedTypeSerializerText,
		string expectedPropertySerializerText)
	{
		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.Add(new()
		{
			Id = 1,
			SimpleForeignModel = new() { Value = "simple string" },
			SimpleForeignModels = [new() { Value = "simple string1" }]
		});

		string text = GraphRoundTrip.Write(objectGraph, format);

		Assert.Contains(expectedTypeSerializerText, text);
		Assert.Contains(expectedPropertySerializerText, text);
	}

	/// <summary>
	/// Checks that a JsonObject property, also a null one, keeps its content through the serializer
	/// extension methods for JsonObject.
	/// </summary>
	[TestMethod]
	[DataRow("Lys")]
	[DataRow("Json")]
	public void KeepJsonObjectThroughSerializerExtension(string format)
	{
		var objectGraph = new MyObjectGraph();
		objectGraph.Courses.Add(new()
		{
			CourseId = "intro",
			Content = new JsonObject
			{
				["title"] = "Introduction",
				["chapters"] = new JsonArray("Chapter 1", "Chapter 2")
			}
		});
		objectGraph.Courses.Add(new() { CourseId = "adv" });

		var readGraph = GraphRoundTrip.Copy(objectGraph, format);

		Assert.AreEqual(
			"""{"title":"Introduction","chapters":["Chapter 1","Chapter 2"]}""",
			readGraph.Courses["intro"].Content?.ToJsonString());
		Assert.IsNull(readGraph.Courses["adv"].Content);
	}

	/// <summary>
	/// Checks that items of a derived type are read back as that type, and items of the base type
	/// as the base type.
	/// </summary>
	[TestMethod]
	[DataRow("Lys")]
	[DataRow("Json")]
	public void KeepDerivedTypes(string format)
	{
		var objectGraph = new MyObjectGraph();
		objectGraph.Students.Add(new Student { Id = 1, Name = "Stud 1" });
		objectGraph.Students.Add(new StudentWithBirthDate { Id = 2, Name = "Stud 2" });

		var readGraph = GraphRoundTrip.Copy(objectGraph, format);

		Assert.IsExactInstanceOfType<Student>(readGraph.Students[1]);
		Assert.IsExactInstanceOfType<StudentWithBirthDate>(readGraph.Students[2]);
		Assert.AreEqual("Stud 2", readGraph.Students[2].Name);
	}

	/// <summary>
	/// Checks that the elements of a nested list are read back as their derived types with all
	/// their properties.
	/// </summary>
	[TestMethod]
	[DataRow("Lys")]
	[DataRow("Json")]
	public void KeepDerivedTypesInNestedList(string format)
	{
		var objectGraph = new MyObjectGraph();
		objectGraph.Students.Add(new()
		{
			Id = 1,
			Address = new()
			{
				Emails = [
					new EmailAddressWithUserId { Email = "test@example.com", Priority = 10, UserId = "id0" },
					new EmailAddressWithName { Email = "test2@example.com", Priority = -2, Name = "test2" }]
			}
		});

		var readGraph = GraphRoundTrip.Copy(objectGraph, format);

		var emails = readGraph.Students[1].Address!.Emails;
		Assert.HasCount(2, emails);
		var email0 = (EmailAddressWithUserId)emails[0];
		Assert.AreEqual("test@example.com", email0.Email);
		Assert.AreEqual(10, email0.Priority);
		Assert.AreEqual("id0", email0.UserId);
		var email1 = (EmailAddressWithName)emails[1];
		Assert.AreEqual("test2@example.com", email1.Email);
		Assert.AreEqual(-2, email1.Priority);
		Assert.AreEqual("test2", email1.Name);
	}

	/// <summary>
	/// Checks that DateOnly, TimeOnly, DateTime and DateTimeOffset properties keep their values
	/// through writing and reading the graph.
	/// </summary>
	[TestMethod]
	[DataRow("Lys")]
	[DataRow("Json")]
	public void KeepDatesAndTimes(string format)
	{
		var objectGraph = new MyObjectGraph();
		objectGraph.Students.Add(new StudentWithBirthDate
		{
			Id = 1,
			BirthDate = new DateOnly(1999, 12, 31),
			BirthTime = new TimeOnly(1, 2, 3, 4, 5),
			DateTime = new DateTime(2001, 2, 3, 4, 5, 6),
			DateTimeOffset = new DateTimeOffset(2001, 2, 3, 4, 5, 6, TimeSpan.FromHours(7))
		});

		var readGraph = GraphRoundTrip.Copy(objectGraph, format);

		var student = (StudentWithBirthDate)readGraph.Students[1];
		Assert.AreEqual(new DateOnly(1999, 12, 31), student.BirthDate);
		Assert.AreEqual(new TimeOnly(1, 2, 3, 4, 5), student.BirthTime);
		Assert.AreEqual(new DateTime(2001, 2, 3, 4, 5, 6), student.DateTime);
		Assert.AreEqual(
			new DateTimeOffset(2001, 2, 3, 4, 5, 6, TimeSpan.FromHours(7)),
			student.DateTimeOffset);
	}

	/// <summary>
	/// Checks that a property marked with SerializeIgnore is read back as null while the other
	/// properties keep their values.
	/// </summary>
	[TestMethod]
	[DataRow("Lys")]
	[DataRow("Json")]
	public void SkipIgnoredProperty(string format)
	{
		var objectGraph = new MyObjectGraph();
		objectGraph.Students.Add(new()
		{
			Id = 1,
			Address = new() { Street = "S", Place = "P", PhoneNumbers = ["123", "456"] }
		});

		var readGraph = GraphRoundTrip.Copy(objectGraph, format);

		var address = readGraph.Students[1].Address!;
		Assert.AreEqual("S", address.Street);
		Assert.IsNull(address.Place);
		Assert.AreSequenceEqual(["123", "456"], address.PhoneNumbers);
	}

	/// <summary>
	/// Checks that reference properties written as IDs are resolved to the read items, and that
	/// missing references stay null.
	/// </summary>
	[TestMethod]
	[DataRow("Lys")]
	[DataRow("Json")]
	public void ResolveReferences(string format)
	{
		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.Add(new() { Id = 1 });
		objectGraph.Courses.Add(new() { CourseId = "intro" });
		objectGraph.Students.Add(new()
		{
			Id = 1,
			University = objectGraph.Universities[1],
			BestCourse = objectGraph.Courses["intro"]
		});
		objectGraph.Students.Add(new() { Id = 2 });

		var readGraph = GraphRoundTrip.Copy(objectGraph, format);

		Assert.AreSame(readGraph.Universities[1], readGraph.Students[1].University);
		Assert.AreSame(readGraph.Courses["intro"], readGraph.Students[1].BestCourse);
		Assert.IsNull(readGraph.Students[2].University);
		Assert.IsNull(readGraph.Students[2].BestCourse);
	}

	/// <summary>
	/// Checks that a reference to an item in another collection file is resolved after reading all
	/// files.
	/// </summary>
	[TestMethod]
	[DataRow("Lys")]
	[DataRow("Json")]
	public void ResolveReferencesAcrossFiles(string format)
	{
		using var tempDir = new TempDirectory();
		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.Add(new() { Id = 1 });
		objectGraph.Students.Add(new() { Id = 1, University = objectGraph.Universities[1] });
		GraphRoundTrip.WriteToFiles(objectGraph, tempDir.FullName, format);

		var readGraph = GraphRoundTrip.ReadFromFiles(tempDir.FullName, format);

		Assert.AreSame(readGraph.Universities[1], readGraph.Students[1].University);
	}

	/// <summary>
	/// Checks that a reference ID without a target leaves the property null and is written again.
	/// </summary>
	[TestMethod]
	[DataRow("Lys", "students:\n  - id: 1\n    universityId: 99\n", "universityId: 99")]
	[DataRow("Json", """{"students":[{"id":1,"universityId":99}]}""", "\"universityId\":99")]
	public void KeepUnresolvedReferenceId(string format, string source, string expectedText)
	{
		var objectGraph = GraphRoundTrip.Read(source, format);

		string text = GraphRoundTrip.Write(objectGraph, format);

		Assert.IsNull(objectGraph.Students[1].University);
		Assert.Contains(expectedText, text);
	}

	/// <summary>
	/// Checks that Find returns the item with the key from the collection of its type, or null for
	/// a missing key.
	/// </summary>
	[TestMethod]
	public void FindItemByKey()
	{
		var objectGraph = new MyObjectGraph();
		var uni = new University { Id = 1 };
		objectGraph.Universities.Add(uni);

		Assert.AreSame(uni, objectGraph.Find<University>(1));
		Assert.IsNull(objectGraph.Find<University>(9999));
	}

	/// <summary>
	/// Checks that Find returns null for a type that has no collection in the graph.
	/// </summary>
	[TestMethod]
	public void NotFindForeignType()
	{
		var objectGraph = new MyObjectGraph();
		Assert.IsNull(objectGraph.Find<Address>(0));
	}
}
