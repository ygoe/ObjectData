using Unclassified.ObjectData.Lys;

namespace Unclassified.ObjectData.UnitTests.Lys;

/// <summary>
/// Shows how LysException builds its message from the message and position.
/// </summary>
[TestClass]
public class LysExceptionShould
{
	/// <summary>
	/// Checks that an exception with only a message keeps the message and has no position.
	/// </summary>
	[TestMethod]
	public void ConstructWithMessage()
	{
		var ex = new LysException("My message");

		Assert.AreEqual("My message", ex.Message);
		Assert.IsNull(ex.LineNumber);
		Assert.IsNull(ex.BytePositionInLine);
		Assert.IsNull(ex.InnerException);
	}

	/// <summary>
	/// Checks that an exception with a position appends the line and column to its message.
	/// </summary>
	[TestMethod]
	public void ConstructWithMessageAndPosition()
	{
		var ex = new LysException("My message", 2, 5);

		Assert.AreEqual("My message (line 2, col 5)", ex.Message);
		Assert.AreEqual(2, ex.LineNumber);
		Assert.AreEqual(5, ex.BytePositionInLine);
		Assert.IsNull(ex.InnerException);
	}

	/// <summary>
	/// Checks that an exception with an inner exception keeps it and has no position.
	/// </summary>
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

	/// <summary>
	/// Checks that an exception with a position and an inner exception keeps both and appends the
	/// position to its message.
	/// </summary>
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
