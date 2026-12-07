using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Unclassified.ObjectData.Generators;

namespace Unclassified.ObjectData.UnitTests.TestSupport;

/// <summary>
/// Compiles C# source with the ObjectData generators, for tests of what the generators reject.
/// </summary>
/// <remarks>
/// The test project references the generator assembly as an analyzer and as a normal reference;
/// the normal reference is what lets this helper create the generators.
/// </remarks>
internal static class GeneratorRunner
{
	private const string GlobalUsings = """
		global using System;
		global using System.Collections.Generic;
		global using System.Linq;
		""";

	/// <summary>
	/// Suppresses the warnings about a reference to an older assembly version than the platform's,
	/// like the .NET SDK does by default.
	/// </summary>
	/// <remarks>
	/// On net9.0 the trusted platform assemblies of the test process can include a newer
	/// System.Text.Json than the one the library references.
	/// </remarks>
	private static readonly Dictionary<string, ReportDiagnostic> unifiedReferenceWarnings = new()
	{
		["CS1701"] = ReportDiagnostic.Suppress,
		["CS1702"] = ReportDiagnostic.Suppress,
	};

	/// <summary>
	/// Returns the errors of compiling <paramref name="source"/> together with the generated code.
	/// </summary>
	public static IReadOnlyList<Diagnostic> GetErrors(string source)
	{
		var compilation = CSharpCompilation.Create(
			"GeneratorTest",
			[CSharpSyntaxTree.ParseText(GlobalUsings), CSharpSyntaxTree.ParseText(source)],
			GetReferences(),
			new CSharpCompilationOptions(
				OutputKind.DynamicallyLinkedLibrary,
				nullableContextOptions: NullableContextOptions.Enable)
				.WithSpecificDiagnosticOptions(unifiedReferenceWarnings));
		GeneratorDriver driver = CSharpGeneratorDriver.Create(
			new ObjectGraphGenerator(),
			new LysSerializationGenerator(),
			new JsonSerializationGenerator(),
			new SerializationGenerator());

		driver.RunGeneratorsAndUpdateCompilation(
			compilation,
			out var outputCompilation,
			out var generatorDiagnostics);

		// A generator that throws is reported only as a warning
		return generatorDiagnostics
			.Concat(outputCompilation.GetDiagnostics())
			.Where(d => d.Severity >= DiagnosticSeverity.Warning)
			.ToList();
	}

	private static IEnumerable<MetadataReference> GetReferences()
	{
		string platformAssemblies = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!;
		return platformAssemblies
			.Split(Path.PathSeparator)
			.Select(path => MetadataReference.CreateFromFile(path))
			.Append(MetadataReference.CreateFromFile(
				Path.Combine(AppContext.BaseDirectory, "Unclassified.ObjectData.dll")));
	}
}
