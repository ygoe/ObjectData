using System.Text;

namespace Unclassified.ObjectData.Lys.UnitTests;

[TestClass]
public class Utf8LysWriterShouldFailTo
{
	[TestMethod]
	public void WriteCommentWithInvalidSpacePrefix()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, new());

		writer.StartObject();
		Assert.ThrowsException<ArgumentException>(() => writer.WriteComment("abc", " x"));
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
		Assert.ThrowsException<InvalidOperationException>(writer.StartObject);
	}

	[TestMethod]
	public void StartObjectWithoutPropertyName()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, new());

		writer.StartObject();
		Assert.ThrowsException<InvalidOperationException>(writer.StartObject);
	}

	[TestMethod]
	public void StartObjectAfterValue()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, new());

		writer.StartObject();
		writer.WriteStringProperty("a", "b");
		Assert.ThrowsException<InvalidOperationException>(writer.StartObject);
	}

	[TestMethod]
	public void StartListNestingTooDeep()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, new() { MaxDepth = 3 });

		writer.StartList();
		writer.StartList();
		writer.StartList();
		Assert.ThrowsException<InvalidOperationException>(writer.StartList);
	}

	[TestMethod]
	public void StartListWithoutPropertyName()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, new());

		writer.StartObject();
		Assert.ThrowsException<InvalidOperationException>(writer.StartList);
	}

	[TestMethod]
	public void StartListAfterValue()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, new());

		writer.StartObject();
		writer.WriteStringProperty("a", "b");
		Assert.ThrowsException<InvalidOperationException>(writer.StartList);
	}

	[TestMethod]
	public void EndObjectOrStartTooOften()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, new());

		writer.StartObject();
		writer.WriteStringProperty("a", "b");
		writer.EndObjectOrList();
		Assert.ThrowsException<InvalidOperationException>(writer.EndObjectOrList);
	}

	[TestMethod]
	public void WritePropertyNameOutsideObject()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, new());

		Assert.ThrowsException<InvalidOperationException>(() => writer.WritePropertyName("a"));
	}

	[TestMethod]
	public void WritePropertyNameWithLeadingSpace()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, new());

		writer.StartObject();
		Assert.ThrowsException<ArgumentException>(() => writer.WritePropertyName(" a"));
	}

	[TestMethod]
	public void WritePropertyNameWithTrailingTab()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, new());

		writer.StartObject();
		Assert.ThrowsException<ArgumentException>(() => writer.WritePropertyName("a\t"));
	}

	[TestMethod]
	public void WritePropertyNameTwice()
	{
		var stream = new MemoryStream();
		var writer = new Utf8LysWriter(stream, new());

		writer.StartObject();
		writer.WritePropertyName("a");
		Assert.ThrowsException<InvalidOperationException>(() => writer.WritePropertyName("b"));
	}
}
