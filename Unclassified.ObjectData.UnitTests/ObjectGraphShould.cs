using System.Text;
using System.Text.Json.Nodes;

namespace Unclassified.ObjectData.UnitTests;

[TestClass]
public class ObjectGraphShould
{
	[TestMethod]
	[DataRow("Lys")]
	[DataRow("Json")]
	public void FullTest(string format)
	{
		var objectGraph = new MyObjectGraph();
		objectGraph.Universities.Add(new()
		{
			Id = 1,
			Name = "Uni 1",
			Field = UniField.Technical,
			Score = 5,
			ForeignModel = new()
			{
				Value = "ext value"
			},
			ForeignModels = [new()
				{
					Value = "ext value1"
				},
				new()
				{
					Value = "ext value2"
				}],
			SimpleForeignModel = new()
			{
				Value = "simple string"
			},
			SimpleForeignModels = [new()
				{
					Value = "simple string1"
				},
				new()
				{
					Value = "simple string2"
				}]
		});
		objectGraph.Universities.Add(new()
		{
			Id = 2,
			Name = "Uni 2",
			Field = UniField.Arts,
			SecondField = UniField.OldLanguages,
			MoreFields = [UniField.Arts, UniField.Music],
			MaybeMoreFields = [UniField.Technical, null],
			Managers = ["Alice", "Bob"]
		});

		objectGraph.Students.Add(new Student()
		{
			Id = 1,
			Name = "Stud 1",
			University = objectGraph.Universities[1],
			IsActive = true,
			ExternalIds = [234, 567]
		});
		objectGraph.Students.Add(new StudentWithBirthDate()
		{
			Id = 2,
			Name = "Stud 2",
			BirthDate = new DateOnly(1999, 12, 31),
			BirthTime = new TimeOnly(1, 2, 3, 4, 5),
			DateTime = new DateTime(2001, 2, 3, 4, 5, 6),
			DateTimeOffset = new DateTimeOffset(2001, 2, 3, 4, 5, 6, TimeSpan.FromHours(7)),
			Address = new()
			{
				Place = "P",
				Street = "S",
				PhoneNumbers = ["123", "456"],
				Emails = [
					new EmailAddressWithUserId()
					{
						Email = "test@example.com",
						Priority = 10,
						UserId = "id0"
					},
					new EmailAddressWithName()
					{
						Email = "test2@example.com",
						Name = "test2",
						Priority = -2
					}]
			}
		});

		objectGraph.Courses.Add(new()
		{
			CourseId = "intro",
			Name = "Introduction",
			Content = new JsonObject
			{
				["title"] = "Introduction",
				["chapters"] = new JsonArray("Chapter 1", "Chapter 2")
			}
		});
		objectGraph.Courses.Add(new()
		{
			CourseId = "adv",
			Name = "Advanced Topics"
		});

		objectGraph.Students.Find(1)!.BestCourse = objectGraph.Courses.Find("intro");

		var stream = new MemoryStream();
		if (format == "Lys")
			objectGraph.WriteLys(stream);
		else if (format == "Json")
			objectGraph.WriteJson(stream);

		// String variable can be used to extract the Lys content
		string serializedText = Encoding.UTF8.GetString(stream.ToArray());

		var objectGraph2 = new MyObjectGraph();
		if (format == "Lys")
			objectGraph2.ReadLys(stream.ToArray());
		else if (format == "Json")
			objectGraph2.ReadJson(stream.ToArray());

		Assert.AreEqual(2, objectGraph2.Universities.Count);

		Assert.AreEqual("Uni 1", objectGraph2.Universities[1].Name);
		Assert.AreEqual(UniField.Technical, objectGraph2.Universities[1].Field);
		Assert.AreEqual(null, objectGraph2.Universities[1].SecondField);
		Assert.AreEqual(5, objectGraph2.Universities[1].Score);
		Assert.AreEqual(0, objectGraph2.Universities[1].Managers.Length);
		Assert.AreEqual("ext value", objectGraph2.Universities[1].ForeignModel?.Value);
		Assert.AreEqual(2, objectGraph2.Universities[1].ForeignModels.Count);
		Assert.AreEqual("ext value1", objectGraph2.Universities[1].ForeignModels[0].Value);
		Assert.AreEqual("ext value2", objectGraph2.Universities[1].ForeignModels[1].Value);
		Assert.AreEqual("simple string", objectGraph2.Universities[1].SimpleForeignModel.Value);
		Assert.AreEqual(2, objectGraph2.Universities[1].SimpleForeignModels.Count);
		Assert.AreEqual("simple string1", objectGraph2.Universities[1].SimpleForeignModels[0].Value);
		Assert.AreEqual("simple string2", objectGraph2.Universities[1].SimpleForeignModels[1].Value);

		Assert.AreEqual("Uni 2", objectGraph2.Universities[2].Name);
		Assert.AreEqual(UniField.Arts, objectGraph2.Universities[2].Field);
		Assert.AreEqual(UniField.OldLanguages, objectGraph2.Universities[2].SecondField);
		CollectionAssert.AreEqual(new[] { UniField.Arts, UniField.Music }, objectGraph2.Universities[2].MoreFields);
		CollectionAssert.AreEqual(new UniField?[] { UniField.Technical, null }, objectGraph2.Universities[2].MaybeMoreFields);
		Assert.AreEqual(null, objectGraph2.Universities[2].Score);
		CollectionAssert.AreEqual(new[] { "Alice", "Bob" }, objectGraph2.Universities[2].Managers);

		Assert.AreEqual(2, objectGraph2.Students.Count);

		Assert.IsInstanceOfType(objectGraph2.Students[1], typeof(Student));
		Assert.AreEqual("Stud 1", objectGraph2.Students[1].Name);
		Assert.AreEqual(objectGraph2.Universities[1], objectGraph2.Students[1].University);
		Assert.AreEqual(objectGraph2.Courses["intro"], objectGraph2.Students[1].BestCourse);
		Assert.AreEqual(true, objectGraph2.Students[1].IsActive);
		Assert.AreEqual(null, objectGraph2.Students[1].Address);
		Assert.AreEqual(2, objectGraph2.Students[1].ExternalIds.Count);
		Assert.AreEqual(234, objectGraph2.Students[1].ExternalIds[0]);
		Assert.AreEqual(567, objectGraph2.Students[1].ExternalIds[1]);

		Assert.IsInstanceOfType(objectGraph2.Students[2], typeof(StudentWithBirthDate));
		Assert.AreEqual("Stud 2", objectGraph2.Students[2].Name);
		Assert.AreEqual(new DateOnly(1999, 12, 31), ((StudentWithBirthDate)objectGraph2.Students[2]).BirthDate);
		Assert.AreEqual(new TimeOnly(1, 2, 3, 4, 5), ((StudentWithBirthDate)objectGraph2.Students[2]).BirthTime);
		Assert.AreEqual(new DateTime(2001, 2, 3, 4, 5, 6), ((StudentWithBirthDate)objectGraph2.Students[2]).DateTime);
		Assert.AreEqual(new DateTimeOffset(2001, 2, 3, 4, 5, 6, TimeSpan.FromHours(7)), ((StudentWithBirthDate)objectGraph2.Students[2]).DateTimeOffset);
		Assert.AreEqual(null, objectGraph2.Students[2].University);
		Assert.AreEqual(null, objectGraph2.Students[2].BestCourse);
		Assert.AreEqual(false, objectGraph2.Students[2].IsActive);
		Assert.AreEqual(null, objectGraph2.Students[2].Address?.Place);
		Assert.AreEqual("S", objectGraph2.Students[2].Address?.Street);
		Assert.AreEqual(2, objectGraph2.Students[2].Address?.PhoneNumbers.Count);
		Assert.AreEqual("123", objectGraph2.Students[2].Address?.PhoneNumbers[0]);
		Assert.AreEqual("456", objectGraph2.Students[2].Address?.PhoneNumbers[1]);
		Assert.AreEqual(2, objectGraph2.Students[2].Address?.Emails.Count);
		Assert.IsInstanceOfType(objectGraph2.Students[2].Address?.Emails[0], typeof(EmailAddressWithUserId));
		Assert.AreEqual("test@example.com", objectGraph2.Students[2].Address?.Emails[0].Email);
		Assert.AreEqual(10, objectGraph2.Students[2].Address?.Emails[0].Priority);
		Assert.AreEqual("id0", ((EmailAddressWithUserId)objectGraph2.Students[2].Address!.Emails[0]).UserId);
		Assert.IsInstanceOfType(objectGraph2.Students[2].Address?.Emails[1], typeof(EmailAddressWithName));
		Assert.AreEqual("test2@example.com", objectGraph2.Students[2].Address?.Emails[1].Email);
		Assert.AreEqual("test2", ((EmailAddressWithName)objectGraph2.Students[2].Address!.Emails[1]).Name);
		Assert.AreEqual(-2, objectGraph2.Students[2].Address?.Emails[1].Priority);
		Assert.AreEqual("123", objectGraph2.Students[2].Address?.PhoneNumbers[0]);
		Assert.AreEqual(0, objectGraph2.Students[2].ExternalIds.Count);

		Assert.AreEqual(2, objectGraph2.Courses.Count);

		Assert.AreEqual("Introduction", objectGraph2.Courses["intro"].Name);
		Assert.AreEqual("""{"title":"Introduction","chapters":["Chapter 1","Chapter 2"]}""", objectGraph2.Courses["intro"].Content?.ToJsonString());

		Assert.AreEqual("Advanced Topics", objectGraph2.Courses["adv"].Name);

		Assert.AreEqual(objectGraph2.Students[2], objectGraph2.Students.Find(2));
		Assert.AreEqual(null, objectGraph2.Students.Find(9999));
	}

	[TestMethod]
	public void NotFindForeignType()
	{
		var objectGraph = new MyObjectGraph();
		Assert.IsNull(objectGraph.Find<Address>(0));
	}
}
