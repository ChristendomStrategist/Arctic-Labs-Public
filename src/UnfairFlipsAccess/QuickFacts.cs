using System;
using UnfairFlipsAccess.Windowless;

namespace UnfairFlipsAccess;

internal static class QuickFacts
{
	public static bool Handle(int digit)
	{
		if (!GameBinding.Ready)
		{
			Speech.Say("The game is not loaded yet.");
			return true;
		}
		switch (digit)
		{
		case 1:
			Say(Money());
			return true;
		case 2:
			Say(Streak());
			return true;
		case 3:
			Say(Odds());
			return true;
		case 4:
			Say(NextPayout());
			return true;
		case 5:
			Say(TotalFlips());
			return true;
		case 6:
			Say(LastResult());
			return true;
		case 7:
			Say(ShopSummary());
			return true;
		default:
			return false;
		}
	}

	private static void Say(string s)
	{
		if (!string.IsNullOrEmpty(s))
		{
			Speech.Say(s);
		}
	}

	private static string Money()
	{
		return "Money " + Fmt.Money(GameBinding.MoneyInCents()) + ".";
	}

	private static string Streak()
	{
		int num = GameBinding.Streak();
		if (num <= 0)
		{
			return "No streak. The last flip was tails.";
		}
		if (num >= 10)
		{
			return "Streak ten. That is the ending.";
		}
		return "Streak " + num + ". " + (10 - num) + " more heads to win.";
	}

	private static string Odds()
	{
		return "Heads chance " + (int)Math.Round(GameBinding.HeadsChance() * 100f) + " percent.";
	}

	private static string NextPayout()
	{
		long cents = GameBinding.NextHeadsPayout();
		return "The next heads pays " + Fmt.Money(cents) + ".";
	}

	private static string TotalFlips()
	{
		return "Total flips " + GameBinding.NumFlips() + ".";
	}

	private static string LastResult()
	{
		if (!GameBinding.FlippedThisSession())
		{
			return "Nothing has been flipped yet this session.";
		}
		if (GameBinding.IsFlipping())
		{
			return "The coin is still in the air.";
		}
		if (!GameBinding.PrevWasHeads())
		{
			return "The last flip was tails.";
		}
		return "The last flip was heads.";
	}

	private static string ShopSummary()
	{
		ShopSnapshot shopSnapshot = ShopSim.Capture();
		if (!shopSnapshot.Ready)
		{
			return shopSnapshot.Problem ?? "The shop is not available.";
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
		if (num == 0 && num2 == shopSnapshot.Entries.Count)
		{
			return "Every upgrade is fully bought.";
		}
		string text = "";
		if (num == 0)
		{
			long num3 = long.MaxValue;
			string text2 = null;
			foreach (ShopEntry entry2 in shopSnapshot.Entries)
			{
				if (!entry2.Maxed && entry2.Cost.HasValue && entry2.Cost.Value < num3)
				{
					num3 = entry2.Cost.Value;
					text2 = entry2.Name;
				}
			}
			if (text2 != null)
			{
				text = " Cheapest is " + text2 + " at " + Fmt.Money(num3) + ".";
			}
		}
		return "Money " + Fmt.Money(shopSnapshot.Money) + ". " + num + " of " + shopSnapshot.Entries.Count + " upgrades affordable, " + num2 + " fully bought." + text + " Down arrow to Upgrades and press Enter to open them.";
	}

	public static string HelpLine()
	{
		return "Number keys: 1 money, 2 streak, 3 heads chance, 4 next payout, 5 total flips, 6 last result, 7 shop summary.";
	}
}
