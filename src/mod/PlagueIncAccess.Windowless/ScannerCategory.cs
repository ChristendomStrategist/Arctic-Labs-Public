using System;

namespace PlagueIncAccess.Windowless;

public sealed class ScannerCategory
{
	public readonly string Name;

	public readonly Func<object, bool> Match;

	public readonly Func<object, string> Annotate;

	public ScannerCategory(string name, Func<object, bool> match, Func<object, string> annotate = null)
	{
		Name = name;
		Match = match;
		Annotate = annotate;
	}
}
