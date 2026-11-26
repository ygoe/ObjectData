namespace Unclassified.ObjectData.UnitTests;

/// <summary>
/// Shows what the constructor that ObjectGraphGenerator generates for an object graph sets up.
/// </summary>
[TestClass]
public class GeneratedConstructorShould
{
	[TestMethod]
	public void CallInitialize()
	{
		var objectGraph = new MyObjectGraph();

		Assert.IsTrue(objectGraph.IsInitialized);
	}

	[TestMethod]
	public void DescribeCollectionsInCollectionInfo()
	{
		var objectGraph = new MyObjectGraph();

		CollectionAssert.AreEquivalent(
			new[] { "universities", "students", "courses" },
			objectGraph.CollectionInfo.Keys.ToArray());
		var students = objectGraph.CollectionInfo["students"];
		Assert.AreEqual("id", students.KeyField);
		Assert.IsTrue(students.HasDerivedTypes);
		CollectionAssert.AreEquivalent(
			new Dictionary<string, string>
			{
				["university"] = "universities",
				["bestCourse"] = "courses"
			},
			students.ReferenceFields);
		var courses = objectGraph.CollectionInfo["courses"];
		Assert.AreEqual("courseId", courses.KeyField);
		Assert.IsFalse(courses.HasDerivedTypes);
		Assert.IsEmpty(courses.ReferenceFields);
	}

	[TestMethod]
	[DataRow("namespace TestNamespace;")]
	[DataRow("")]
	public void CompileGraphWithCollection(string namespaceDeclaration)
	{
		string source = $$"""
			using System.ComponentModel.DataAnnotations;
			using Unclassified.ObjectData;
			using Unclassified.ObjectData.Attributes;

			{{namespaceDeclaration}}

			[GenerateInitialization]
			public partial class TestGraph : ObjectGraph
			{
				public ObjectCollection<Item, int> Items { get; }
			}

			[GenerateLysSerialization, GenerateJsonSerialization]
			public partial class Item
			{
				[Key]
				public int Id { get; set; }
			}
			""";

		var errors = GeneratorRunner.GetErrors(source);

		Assert.IsEmpty(errors);
	}
}
