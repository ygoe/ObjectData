namespace Unclassified.ObjectData.UnitTests;

/// <summary>
/// Shows what the constructor that ObjectGraphGenerator generates for an object graph sets up.
/// </summary>
[TestClass]
public class GeneratedConstructorShould
{
	/// <summary>
	/// Checks that the generated constructor calls the graph's private Initialize method.
	/// </summary>
	[TestMethod]
	public void CallInitialize()
	{
		var objectGraph = new MyObjectGraph();

		Assert.IsTrue(objectGraph.IsInitialized);
	}

	/// <summary>
	/// Checks that CollectionInfo lists every collection with its key field, whether it has derived
	/// types, and its reference fields with their target collections.
	/// </summary>
	[TestMethod]
	public void DescribeCollectionsInCollectionInfo()
	{
		var objectGraph = new MyObjectGraph();

		Assert.AreSequenceEqual(
			["universities", "students", "courses"],
			objectGraph.CollectionInfo.Keys,
			SequenceOrder.InAnyOrder);
		var students = objectGraph.CollectionInfo["students"];
		Assert.AreEqual("id", students.KeyField);
		Assert.IsTrue(students.HasDerivedTypes);
		Assert.AreSequenceEqual(
			new Dictionary<string, string>
			{
				["university"] = "universities",
				["bestCourse"] = "courses"
			},
			students.ReferenceFields,
			SequenceOrder.InAnyOrder);
		var courses = objectGraph.CollectionInfo["courses"];
		Assert.AreEqual("courseId", courses.KeyField);
		Assert.IsFalse(courses.HasDerivedTypes);
		Assert.IsEmpty(courses.ReferenceFields);
	}

	/// <summary>
	/// Checks that a graph with a collection compiles without errors, with or without a file-scoped
	/// namespace.
	/// </summary>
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
