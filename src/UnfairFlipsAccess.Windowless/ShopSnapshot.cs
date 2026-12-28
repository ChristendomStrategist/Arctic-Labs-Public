using System.Collections.Generic;

namespace UnfairFlipsAccess.Windowless;

internal sealed class ShopSnapshot
{
	public bool Ready;

	public long Money;

	public readonly List<ShopEntry> Entries = new List<ShopEntry>();

	public string Problem;
}
