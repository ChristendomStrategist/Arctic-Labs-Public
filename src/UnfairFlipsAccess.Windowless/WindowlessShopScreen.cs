using System.Collections.Generic;
using System.Text;

namespace UnfairFlipsAccess.Windowless;

internal sealed class WindowlessShopScreen : WindowlessScreen
{
	private const string TagNone = "row.shop.none";

	private static readonly Dictionary<int, object> _shopTags = new Dictionary<int, object>();

	public override string Title => "Upgrades";

	protected override void BuildRows(List<ModRow> rows)
	{
		ShopSnapshot shopSnapshot = ShopSim.Capture();
		if (!shopSnapshot.Ready)
		{
			rows.Add(new ModRow
			{
				Tag = "row.shop.none",
				Label = (shopSnapshot.Problem ?? "Upgrades unavailable"),
				Detail = () => "The upgrades appear once the game scene is loaded. Press Backspace to go back to the coin.",
				Unavailable = () => "the upgrades are not loaded"
			});
			return;
		}
		for (int i = 0; i < shopSnapshot.Entries.Count; i++)
		{
			ShopEntry captured = shopSnapshot.Entries[i];
			string text;
			if (captured.Maxed)
			{
				text = captured.Name + ", fully upgraded";
			}
			else
			{
				text = captured.Name + ", " + (captured.Cost.HasValue ? Fmt.Money(captured.Cost.Value) : "price unknown");
				if (captured.MaxLevel > 0)
				{
					text = text + ", level " + captured.Level + " of " + captured.MaxLevel;
				}
			}
			rows.Add(new ModRow
			{
				Tag = ShopTag(i),
				Label = text,
				Detail = () => ShopDetail(captured),
				Unavailable = delegate
				{
					if (captured.Maxed)
					{
						return "it is fully upgraded";
					}
					if (!captured.Cost.HasValue)
					{
						return "its price cannot be read";
					}
					long num = GameBinding.MoneyInCents();
					return (num < captured.Cost.Value) ? ("you need " + Fmt.Money(captured.Cost.Value - num) + " more") : null;
				},
				Commit = delegate
				{
					ShopSim.Buy(captured);
				}
			});
		}
	}

	private static string ShopDetail(ShopEntry e)
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append(e.Name).Append(". ");
		if (e.Maxed)
		{
			stringBuilder.Append("Fully upgraded.");
			if (!string.IsNullOrEmpty(e.AllOutText))
			{
				stringBuilder.Append(' ').Append(MessageWatcher.Strip(e.AllOutText));
			}
			return stringBuilder.ToString();
		}
		if (e.Cost.HasValue)
		{
			stringBuilder.Append("Costs ").Append(Fmt.Money(e.Cost.Value)).Append(". ");
		}
		if (e.MaxLevel > 0)
		{
			stringBuilder.Append("Level ").Append(e.Level).Append(" of ")
				.Append(e.MaxLevel)
				.Append(". ");
		}
		if (!e.Affordable && e.Cost.HasValue)
		{
			long num = e.Cost.Value - GameBinding.MoneyInCents();
			if (num > 0)
			{
				stringBuilder.Append("You need ").Append(Fmt.Money(num)).Append(" more.");
			}
		}
		return stringBuilder.ToString();
	}

	private static object ShopTag(int i)
	{
		if (!_shopTags.TryGetValue(i, out var value))
		{
			value = new object();
			_shopTags[i] = value;
		}
		return value;
	}

	public static string Summary()
	{
		ShopSnapshot shopSnapshot = ShopSim.Capture();
		if (!shopSnapshot.Ready)
		{
			return null;
		}
		int num = 0;
		int num2 = 0;
		foreach (ShopEntry entry in shopSnapshot.Entries)
		{
			if (entry.Maxed)
			{
				num2++;
			}
			else if (entry.Affordable)
			{
				num++;
			}
		}
		if (num2 == shopSnapshot.Entries.Count)
		{
			return "all fully bought";
		}
		if (num == 0)
		{
			return "none affordable yet";
		}
		return num + " affordable of " + shopSnapshot.Entries.Count;
	}
}
