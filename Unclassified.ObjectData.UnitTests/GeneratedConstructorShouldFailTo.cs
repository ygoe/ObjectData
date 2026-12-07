namespace Unclassified.ObjectData.UnitTests;

/// <summary>
/// Shows which object graph declarations ObjectGraphGenerator rejects.
/// </summary>
[TestClass]
public class GeneratedConstructorShouldFailTo
{
	/// <summary>
	/// Checks that a graph that declares a parameterless constructor gets an #error from the
	/// generated code.
	/// </summary>
	[TestMethod]
	public void AcceptDeclaredParameterlessConstructor()
	{
		string source = """
			using Unclassified.ObjectData;
			using Unclassified.ObjectData.Attributes;

			namespace TestNamespace;

			[GenerateInitialization]
			public partial class TestGraph : ObjectGraph
			{
				public TestGraph()
				{
				}
			}
			""";

		var errors = GeneratorRunner.GetErrors(source);

		string messages = string.Join("\n", errors.Select(e => $"{e.Id}: {e.GetMessage()}"));
		Assert.Contains(
			"CS1029: #error: \"The class TestGraph cannot have a parameterless constructor",
			messages);
	}
}
