using Unclassified.ObjectData.Attributes;

namespace Unclassified.ObjectData.UnitTests.Models;

public struct SimpleForeignModel
{
	public string? Value { get; set; }
}

[SerializerFor<SimpleForeignModel>]
internal static class SimpleForeignModelSerializer
{
	public static string? Serialize(SimpleForeignModel model)
	{
		return model.Value;
	}

	public static SimpleForeignModel Deserialize(string? value)
	{
		return new()
		{
			Value = value
		};
	}
}

internal class AltSimpleForeignModelSerializer
{
	public static string? Serialize(SimpleForeignModel model)
	{
		return "alt:" + model.Value;
	}

	public static SimpleForeignModel Deserialize(string? value)
	{
		return new()
		{
			Value = value?[4..]
		};
	}
}
