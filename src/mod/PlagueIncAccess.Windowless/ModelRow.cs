using System;

namespace PlagueIncAccess.Windowless;

public sealed class ModelRow
{
	public string Label;

	/// <summary>What changes while the list is open, read when the row is spoken.</summary>
	public Func<string> Live;

	public Func<string> Detail;

	public Action Commit;

	public string Group;

	public object Tag;
}
