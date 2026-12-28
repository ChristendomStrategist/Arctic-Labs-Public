using System;
using System.Collections.Generic;

namespace UnfairFlipsAccess.Windowless;

internal sealed class WindowlessCoinScreen : WindowlessScreen
{
	private const string TagEnding = "row.ending";

	private const string TagFlip = "row.flip";

	private const string TagShop = "row.shop";

	private const string TagLast = "row.last";

	private const string TagStreak = "row.streak";

	private const string TagMoney = "row.money";

	private const string TagOdds = "row.odds";

	private const string TagPayout = "row.payout";

	private const string TagFlips = "row.flips";

	private const string TagSettings = "row.settings";

	private const string GrpOver = "Game over";

	private const string GrpAction = "Actions";

	private const string GrpResult = "Last flip";

	private const string GrpNumbers = "Your numbers";

	private const string GrpMore = "More";

	private readonly WindowlessHost _host;

	private readonly WindowlessShopScreen _shop = new WindowlessShopScreen();

	private readonly WindowlessSettingsScreen _settings = new WindowlessSettingsScreen();

	public override string Title => "Coin";

	public WindowlessCoinScreen(WindowlessHost host)
	{
		_host = host;
	}

	protected override void BuildRows(List<ModRow> rows)
	{
		CoinSnapshot s = CoinSim.Capture();
		if (!s.Valid)
		{
			rows.Add(new ModRow
			{
				Tag = "row.flip",
				Label = "Coin not loaded",
				Group = "Actions",
				Detail = () => "The mod cannot find the CoinFlip object. If you are on the title screen this is normal. The self test is on the Settings screen.",
				Unavailable = () => "the game scene is not ready"
			});
			AppendSettingsOpener(rows);
			return;
		}
		if (s.PanelArrangement >= 4)
		{
			AppendEndingRow(rows);
		}
		rows.Add(new ModRow
		{
			Tag = "row.flip",
			Group = "Actions",
			Label = "Flip the coin",
			Unavailable = CoinSim.FlipUnavailableReasonLive,
			Detail = () => "Flips once. Heads pays " + Fmt.Money(s.NextHeadsPayout) + " at your current streak of " + s.Streak + ", tails pays nothing and resets the streak. Odds of heads are " + Fmt.Percent(s.HeadsChance) + ". Space does the same thing -- that is the game's own key.",
			Commit = CoinSim.CommitFlip
		});
		string text = null;
		try
		{
			text = WindowlessShopScreen.Summary();
		}
		catch (Exception e)
		{
			ModLog.Error("shop summary", e);
		}
		rows.Add(new ModRow
		{
			Tag = "row.shop",
			Group = "Actions",
			Label = "Upgrades" + ((text != null) ? (", " + text) : ""),
			Detail = () => "Enter opens the upgrade list. Backspace comes back here. The upgrades raise your heads chance, your payout, and the speed of the coin.",
			Commit = delegate
			{
				_host.Push(_shop);
			}
		});
		rows.Add(new ModRow
		{
			Tag = "row.last",
			Group = "Last flip",
			Label = "Last result: " + LastResultText(s),
			Detail = delegate
			{
				if (s.IsFlipping)
				{
					return "The coin is in the air. The result is not decided yet.";
				}
				if (!s.FlippedThisSession)
				{
					return "You have not flipped since the game started, so there is no last result to report. The game does not save it.";
				}
				return (!s.PrevWasHeads) ? "The last flip was tails, which reset the streak to zero." : ("The last flip was heads, and your streak is now " + s.Streak + ".");
			}
		});
		rows.Add(new ModRow
		{
			Tag = "row.money",
			Group = "Your numbers",
			Label = "Money: " + Fmt.Money(s.MoneyCents),
			Detail = () => "You have " + Fmt.Money(s.MoneyCents) + ". Heads on the next flip would bring that to " + Fmt.Money(s.MoneyCents + s.NextHeadsPayout) + "."
		});
		rows.Add(new ModRow
		{
			Tag = "row.streak",
			Group = "Your numbers",
			Label = "Streak: " + Fmt.Plural(s.Streak, "head", "heads") + " in a row",
			Detail = delegate
			{
				string text2 = "Ten heads in a row ends the game. You are " + (10 - s.Streak) + " away.";
				if (s.AtEnding)
				{
					return "You reached ten. The game is over.";
				}
				return s.BigMoment ? ("Nine in a row. The next heads ends the game. " + text2) : ("Each heads adds one and multiplies the payout. A tails resets it to zero. " + text2);
			}
		});
		rows.Add(new ModRow
		{
			Tag = "row.odds",
			Group = "Your numbers",
			Label = "Odds of heads: " + Fmt.Percent(s.HeadsChance),
			Detail = () => "Every flip rolls a fresh random number against " + Fmt.Percent(s.HeadsChance) + ". The streak does not change the odds, only the payout. Heads chance upgrades raise this."
		});
		rows.Add(new ModRow
		{
			Tag = "row.payout",
			Group = "Your numbers",
			Label = "Next heads pays: " + Fmt.Money(s.NextHeadsPayout),
			Detail = () => "Base payout is " + Fmt.Money(s.BaseWorthCents) + ", multiplied by " + Fmt.Multiplier(s.ComboMult) + " for each heads already in the streak. At a streak of " + s.Streak + " the next heads pays " + Fmt.Money(s.NextHeadsPayout) + "."
		});
		rows.Add(new ModRow
		{
			Tag = "row.flips",
			Group = "Your numbers",
			Label = "Total flips: " + s.NumFlips,
			Detail = () => "You have flipped " + Fmt.Plural(s.NumFlips, "time", "times") + " in total. This counter includes the flip in progress."
		});
		AppendSettingsOpener(rows);
	}

	private void AppendSettingsOpener(List<ModRow> rows)
	{
		rows.Add(new ModRow
		{
			Tag = "row.settings",
			Group = "More",
			Label = "Settings",
			Detail = () => "Enter opens sound, save, the key list, the self test and quit. Backspace comes back here.",
			Commit = delegate
			{
				_host.Push(_settings);
			}
		});
	}

	private static void AppendEndingRow(List<ModRow> rows)
	{
		string fate = EndingWatcher.LastEndingFate;
		rows.Add(new ModRow
		{
			Tag = "row.ending",
			Group = "Game over",
			Label = ((fate != null) ? ("The game is over. " + fate) : "The game is over. Ten heads in a row."),
			Detail = () => (fate == null) ? "You reached ten heads in a row and the game ended, but the mod did not catch which of the five endings played. Your save has been reset." : (fate + " That is one of five endings, chosen at random when you hit ten heads in a row. Your save has been reset, so the next flip starts a new game.")
		});
	}

	private static string LastResultText(CoinSnapshot s)
	{
		if (s.IsFlipping)
		{
			return "still in the air";
		}
		if (!s.FlippedThisSession)
		{
			return "none yet this session";
		}
		if (!s.PrevWasHeads)
		{
			return "tails";
		}
		return "heads";
	}

	public string StatusLine()
	{
		CoinSnapshot coinSnapshot = CoinSim.Capture();
		if (!coinSnapshot.Valid)
		{
			return "The coin is not loaded.";
		}
		string text = (coinSnapshot.IsFlipping ? "Coin in the air" : ((!coinSnapshot.FlippedThisSession) ? "No flips yet" : (coinSnapshot.PrevWasHeads ? "Last was heads" : "Last was tails")));
		return text + ". Money " + Fmt.Money(coinSnapshot.MoneyCents) + ". Streak " + coinSnapshot.Streak + ". Odds " + Fmt.Percent(coinSnapshot.HeadsChance) + ". Next heads pays " + Fmt.Money(coinSnapshot.NextHeadsPayout) + ".";
	}
}
