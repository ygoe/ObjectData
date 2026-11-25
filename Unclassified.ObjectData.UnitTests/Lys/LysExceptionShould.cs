using Unclassified.ObjectData.Lys;

namespace Unclassified.ObjectData.UnitTests.Lys;

[TestClass]
public class LysExceptionShould
{
	[TestMethod]
	public void Construct()
	{
		var ex = new LysException();

		Assert.IsNotNull(ex.Message);
		Assert.IsNull(ex.LineNumber);
		Assert.IsNull(ex.BytePositionInLine);
		Assert.IsNull(ex.InnerException);
	}

	[TestMethod]
	public void ConstructWithMessage()
	{
		var ex = new LysException("My message");

		Assert.AreEqual("My message", ex.Message);
		Assert.IsNull(ex.LineNumber);
		Assert.IsNull(ex.BytePositionInLine);
		Assert.IsNull(ex.InnerException);
	}

	[TestMethod]
	public void ConstructWithMessageAndPosition()
	{
		var ex = new LysException("My message", 2, 5);

		Assert.AreEqual("My message (line 2, col 5)", ex.Message);
		Assert.AreEqual(2, ex.LineNumber);
		Assert.AreEqual(5, ex.BytePositionInLine);
		Assert.IsNull(ex.InnerException);
	}

	[TestMethod]
	public void ConstructWithMessageAndInner()
	{
		var innerEx = new NotImplementedException();
		var ex = new LysException("My message", innerEx);

		Assert.AreEqual("My message", ex.Message);
		Assert.IsNull(ex.LineNumber);
		Assert.IsNull(ex.BytePositionInLine);
		Assert.AreEqual(innerEx, ex.InnerException);
	}

	[TestMethod]
	public void ConstructWithMessageAndPositionAndInner()
	{
		var innerEx = new NotImplementedException();
		var ex = new LysException("My message", 2, 5, innerEx);

		Assert.AreEqual("My message (line 2, col 5)", ex.Message);
		Assert.AreEqual(2, ex.LineNumber);
		Assert.AreEqual(5, ex.BytePositionInLine);
		Assert.AreEqual(innerEx, ex.InnerException);
	}
}
