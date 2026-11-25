using System.Text;

namespace Unclassified.ObjectData.Generators.Extensions;

internal static class StringBuilderExtensions
{
	public static StringBuilder AppendIndent(this StringBuilder sb, int tabCount)
	{
		sb.Append(GetTabs(tabCount));
		return sb;
	}

	public static StringBuilder AppendIndented(this StringBuilder sb, int tabCount, string value)
	{
		sb.Append(GetTabs(tabCount));
		sb.Append(value);
		return sb;
	}

	public static StringBuilder AppendLineIndented(this StringBuilder sb, int tabCount, string value)
	{
		sb.Append(GetTabs(tabCount));
		sb.AppendLine(value);
		return sb;
	}

	private static string GetTabs(int count) => count switch
	{
		0 => "",
		1 => "\t",
		2 => "\t\t",
		3 => "\t\t\t",
		4 => "\t\t\t\t",
		5 => "\t\t\t\t\t",
		6 => "\t\t\t\t\t\t",
		7 => "\t\t\t\t\t\t\t",
		8 => "\t\t\t\t\t\t\t\t",
		_ => new('\t', count)
	};
}
