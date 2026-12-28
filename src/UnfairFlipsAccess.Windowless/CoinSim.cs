using System;
using UnityEngine;

namespace UnfairFlipsAccess.Windowless;

internal static class CoinSim
{
	private static bool _pending;

	private static long _preMoney;

	private static int _preStreak;

	private static int _preFlips;

	private static int _postStreak;

	private static bool _syncHeads;

	private static float _armedAt;

	private static bool _cacheValid;

	private static int _seenFlips;

	private static int _seenStreak;

	private static long _seenMoney;

	private const float SettleTimeoutSeconds = 25f;

	public static bool Pending => _pending;

	public static CoinSnapshot Capture()
	{
		CoinSnapshot coinSnapshot = new CoinSnapshot();
		try
		{
			if (!GameBinding.Resolve())
			{
				return coinSnapshot;
			}
			coinSnapshot.MoneyCents = GameBinding.MoneyInCents();
			coinSnapshot.HeadsChance = GameBinding.HeadsChance();
			coinSnapshot.BaseWorthCents = GameBinding.BaseWorth();
			coinSnapshot.ComboMult = GameBinding.ComboMult();
			coinSnapshot.Streak = GameBinding.Streak();
			coinSnapshot.NumFlips = GameBinding.NumFlips();
			coinSnapshot.IsFlipping = GameBinding.IsFlipping();
			coinSnapshot.FlipBlocked = GameBinding.FlipBlocked();
			coinSnapshot.FlippedThisSession = GameBinding.FlippedThisSession();
			coinSnapshot.PrevWasHeads = GameBinding.PrevWasHeads();
			coinSnapshot.NextHeadsPayout = GameBinding.PayoutForStreak(coinSnapshot.Streak + 1);
			coinSnapshot.PanelArrangement = GameBinding.PanelArrangement();
			coinSnapshot.AtEnding = coinSnapshot.PanelArrangement == 4;
			coinSnapshot.BigMoment = coinSnapshot.PanelArrangement == 3;
			coinSnapshot.Valid = true;
		}
		catch (Exception e)
		{
			ModLog.Error("CoinSim.Capture", e);
			coinSnapshot.Valid = false;
		}
		return coinSnapshot;
	}

	public static string FlipUnavailableReasonLive()
	{
		if (!GameBinding.Ready)
		{
			return "the coin is not loaded yet";
		}
		if (GameBinding.PanelArrangement() >= 4)
		{
			return "the game has ended";
		}
		if (GameBinding.FlipBlocked())
		{
			return "the game is blocking flips right now";
		}
		if (GameBinding.IsFlipping())
		{
			return "the coin is still in the air";
		}
		return null;
	}

	public static void CommitFlip()
	{
		string text = FlipUnavailableReasonLive();
		if (text != null)
		{
			Speech.Say("Cannot flip: " + text + ".");
			return;
		}
		_preMoney = GameBinding.MoneyInCents();
		_preStreak = GameBinding.Streak();
		_preFlips = GameBinding.NumFlips();
		try
		{
			GameBinding.DoFlip();
		}
		catch (Exception e)
		{
			ModLog.Error("DoFlip threw", e);
			Speech.Say("The flip failed. See the log.");
			return;
		}
		int num = GameBinding.NumFlips();
		_postStreak = GameBinding.Streak();
		if (num == _preFlips)
		{
			ModLog.Warn("DoFlip did not advance numFlips (" + _preFlips + ") -- no flip started");
			Speech.Say("The flip did not start.");
			return;
		}
		_syncHeads = _postStreak > _preStreak;
		ModLog.Info("flip stage1 (mod): flips " + _preFlips + "->" + num + ", streak " + _preStreak + "->" + _postStreak + ", heads=" + _syncHeads);
		_pending = true;
		_armedAt = Time.realtimeSinceStartup;
		_seenFlips = num;
		_seenStreak = _postStreak;
		_seenMoney = _preMoney;
		_cacheValid = true;
	}

	private static void OnExternalFlip(int postFlips, int postStreak)
	{
		_preMoney = _seenMoney;
		_preStreak = _seenStreak;
		_preFlips = _seenFlips;
		_postStreak = postStreak;
		_syncHeads = postStreak > _seenStreak;
		ModLog.Info("flip stage1 (external): flips " + _seenFlips + "->" + postFlips + ", streak " + _seenStreak + "->" + postStreak + ", heads=" + _syncHeads);
		_pending = true;
		_armedAt = Time.realtimeSinceStartup;
	}

	private static string Stage1Line(bool heads, int preStreak, int postStreak)
	{
		if (heads)
		{
			if (postStreak >= 10)
			{
				return "Heads. Ten in a row. That is the ending.";
			}
			if (postStreak == 9)
			{
				return "Heads. Streak nine. One more wins it.";
			}
			return "Heads. Streak " + postStreak + ".";
		}
		if (preStreak >= 3)
		{
			return "Tails. Streak of " + preStreak + " lost.";
		}
		return "Tails.";
	}

	public static void Poll()
	{
		if (!GameBinding.Ready)
		{
			return;
		}
		try
		{
			int num = GameBinding.NumFlips();
			int num2 = GameBinding.Streak();
			long seenMoney = GameBinding.MoneyInCents();
			if (!_cacheValid)
			{
				_seenFlips = num;
				_seenStreak = num2;
				_seenMoney = seenMoney;
				_cacheValid = true;
			}
			else if (_pending)
			{
				if (GameBinding.IsFlipping())
				{
					if (Time.realtimeSinceStartup - _armedAt > 25f)
					{
						_pending = false;
						ModLog.Warn("flip settle timed out after " + 25f + "s");
						Speech.Say("The coin has not settled. Payout not confirmed.", interrupt: false);
					}
				}
				else
				{
					_pending = false;
					Settle();
					_seenFlips = GameBinding.NumFlips();
					_seenStreak = GameBinding.Streak();
					_seenMoney = GameBinding.MoneyInCents();
				}
			}
			else if (num > _seenFlips)
			{
				OnExternalFlip(num, num2);
				_seenFlips = num;
				_seenStreak = num2;
			}
			else
			{
				_seenFlips = num;
				_seenStreak = num2;
				_seenMoney = seenMoney;
			}
		}
		catch (Exception e)
		{
			_pending = false;
			ModLog.Error("CoinSim.Poll", e);
		}
	}

	private static void Settle()
	{
		bool flag = GameBinding.PrevWasHeads();
		long num = GameBinding.MoneyInCents();
		long num2 = num - _preMoney;
		ModLog.Info("flip stage2: prevWasHeads=" + flag + " (stage1 said " + _syncHeads + "), money " + _preMoney + "->" + num + " (delta " + num2 + ")");
		if (flag != _syncHeads)
		{
			ModLog.Error("VERIFY MISMATCH: streak delta said heads=" + _syncHeads + " but prevWasHeads=" + flag);
			Speech.Say("Result unclear. The game says " + (flag ? "heads" : "tails") + ". Balance " + Fmt.Money(num) + ".", interrupt: false);
			return;
		}
		string text = Stage1Line(flag, _preStreak, _postStreak);
		if (!flag)
		{
			if (num2 != 0L)
			{
				text = text + " Balance changed by " + Fmt.Money(num2) + ". Now " + Fmt.Money(num) + ".";
			}
			Speech.Say(text);
			return;
		}
		if (num2 > 0)
		{
			text = text + " Paid " + Fmt.Money(num2) + ". Balance " + Fmt.Money(num) + ".";
		}
		else
		{
			ModLog.Warn("heads with no positive money delta (" + num2 + ")");
			text = text + " No payout was recorded. Balance " + Fmt.Money(num) + ".";
		}
		Speech.Say(text);
	}

	public static void Reset()
	{
		_pending = false;
		_cacheValid = false;
	}
}
