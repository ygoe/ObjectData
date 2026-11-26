using System.Text;
using Unclassified.ObjectData.Lys;

namespace Unclassified.ObjectData.UnitTests.Lys;

/// <summary>
/// Shows how Utf8LysWriter rejects writes that would produce invalid Lys.
/// </summary>
[TestClass]
public class Utf8LysWriterShouldFailTo
{
	[TestMethod]
	public void WriteCommentWithInvalidSpacePrefix()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, new());

		writer.StartObject();
		Assert.ThrowsExactly<ArgumentException>(() => writer.WriteComment("abc", " x"));
	}

	[TestMethod]
	public void StartObjectNestingTooDeep()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, new() { MaxDepth = 3 });

		writer.StartObject();
		writer.WritePropertyName("a");
		writer.StartObject();
		writer.WritePropertyName("a");
		writer.StartObject();
		writer.WritePropertyName("a");
		Assert.ThrowsExactly<InvalidOperationException>(writer.StartObject);
	}

	[TestMethod]
	[DataRow(nameof(Utf8LysWriter.StartObject))]
	[DataRow(nameof(Utf8LysWriter.StartList))]
	public void StartObjectOrListWithoutPropertyName(string methodName)
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, new());

		writer.StartObject();
		Assert.ThrowsExactly<InvalidOperationException>(() => CallStartMethod(writer, methodName));
	}

	[TestMethod]
	[DataRow(nameof(Utf8LysWriter.StartObject))]
	[DataRow(nameof(Utf8LysWriter.StartList))]
	public void StartObjectOrListAfterValue(string methodName)
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, new());

		writer.StartObject();
		writer.WriteStringProperty("a", "b");
		Assert.ThrowsExactly<InvalidOperationException>(() => CallStartMethod(writer, methodName));
	}

	[TestMethod]
	public void StartListNestingTooDeep()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, new() { MaxDepth = 3 });

		writer.StartList();
		writer.StartList();
		writer.StartList();
		Assert.ThrowsExactly<InvalidOperationException>(writer.StartList);
	}

	[TestMethod]
	public void EndObjectOrListTooOften()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, new());

		writer.StartObject();
		writer.WriteStringProperty("a", "b");
		writer.EndObjectOrList();
		Assert.ThrowsExactly<InvalidOperationException>(writer.EndObjectOrList);
	}

	[TestMethod]
	public void WritePropertyNameOutsideObject()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, new());

		Assert.ThrowsExactly<InvalidOperationException>(() => writer.WritePropertyName("a"));
	}

	[TestMethod]
	[DataRow(" a")]
	[DataRow("a\t")]
	public void WritePropertyNameWithSurroundingWhitespace(string propertyName)
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, new());

		writer.StartObject();
		Assert.ThrowsExactly<ArgumentException>(() => writer.WritePropertyName(propertyName));
	}

	[TestMethod]
	[DataRow("a:b")]
	[DataRow("a\"b")]
	[DataRow("a|b")]
	[DataRow("a#b")]
	[DataRow("a\nb")]
	[DataRow("a\rb")]
	public void WritePropertyNameWithReservedCharacter(string propertyName)
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, new());

		writer.StartObject();
		Assert.ThrowsExactly<ArgumentException>(() => writer.WritePropertyName(propertyName));
	}

	[TestMethod]
	public void WritePropertyNameTwice()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, new());

		writer.StartObject();
		writer.WritePropertyName("a");
		Assert.ThrowsExactly<InvalidOperationException>(() => writer.WritePropertyName("b"));
	}

	[TestMethod]
	[DataRow("a\nb: 1")]
	[DataRow("a\r\nb: 1")]
	[DataRow("a\rb")]
	public void WriteCommentWithLineBreak(string comment)
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, new());

		writer.StartObject();
		Assert.ThrowsExactly<ArgumentException>(() => writer.WriteComment(comment));
	}

	[TestMethod]
	public void WriteValueOutsideObjectOrList()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, new());

		Assert.ThrowsExactly<InvalidOperationException>(() => writer.WriteStringValue("x"));
	}

	[TestMethod]
	public void WriteValueWithoutPropertyName()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, new());

		writer.StartObject();
		Assert.ThrowsExactly<InvalidOperationException>(() => writer.WriteStringValue("x"));
	}

	[TestMethod]
	[DataRow("x")]
	[DataRow("line 1\nline 2")]
	public void WriteSecondValueForProperty(string firstValue)
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, new() { WriteMultiLineAsRawString = true });

		writer.StartObject();
		writer.WriteStringProperty("a", firstValue);
		Assert.ThrowsExactly<InvalidOperationException>(() => writer.WriteStringValue("y"));
	}

	private static void CallStartMethod(Utf8LysWriter writer, string methodName)
	{
		switch (methodName)
		{
			case nameof(Utf8LysWriter.StartObject):
				writer.StartObject();
				break;
			case nameof(Utf8LysWriter.StartList):
				writer.StartList();
				break;
			default:
				throw new ArgumentOutOfRangeException(
					nameof(methodName),
					methodName,
					"Unknown method name.");
		}
	}
}
