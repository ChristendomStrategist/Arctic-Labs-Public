using System;

namespace UnfairFlipsAccess.Windowless;

internal sealed class ModRow
{
	public string Label;

	public Func<string> Detail;

	public Action Commit;

	public string Group;

	public object Tag;

	public Func<string> Unavailable;
}
