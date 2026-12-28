using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace UnfairFlipsAccess;

internal static class GameBinding
{
	private static CoinFlip _coin;

	private static PlayerMoney _money;

	private static PanelManager _panels;

	private static MessageManager _messages;

	private static MetaManager _meta;

	private static FieldInfo _fIsFlipping;

	private static FieldInfo _fPrevWasHeads;

	private static FieldInfo _fFlipBlocked;

	private static FieldInfo _fCurrentCoin;

	private static bool _reflectionBound;

	public static readonly List<string> MissingMembers = new List<string>();

	private const BindingFlags PRIV = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

	public static CoinFlip Coin => _coin;

	public static MetaManager Meta => _meta;

	public static MessageManager Messages => _messages;

	public static bool Ready => _coin != null;

	public static bool Resolve()
	{
		try
		{
			if (_coin == null)
			{
				_coin = UnityEngine.Object.FindObjectOfType<CoinFlip>();
			}
			if (_coin == null)
			{
				return false;
			}
			if (_money == null)
			{
				_money = UnityEngine.Object.FindObjectOfType<PlayerMoney>();
			}
			if (_panels == null)
			{
				_panels = UnityEngine.Object.FindObjectOfType<PanelManager>();
			}
			if (_messages == null)
			{
				_messages = UnityEngine.Object.FindObjectOfType<MessageManager>();
			}
			if (_meta == null)
			{
				_meta = _coin.metaManager;
			}
			if (_meta == null)
			{
				_meta = UnityEngine.Object.FindObjectOfType<MetaManager>();
			}
			BindReflection();
			return true;
		}
		catch (Exception e)
		{
			ModLog.Error("GameBinding.Resolve failed", e);
			return false;
		}
	}

	private static void BindReflection()
	{
		if (!_reflectionBound)
		{
			_reflectionBound = true;
			MissingMembers.Clear();
			Type typeFromHandle = typeof(CoinFlip);
			_fIsFlipping = Bind(typeFromHandle, "isFlipping");
			_fPrevWasHeads = Bind(typeFromHandle, "prevWasHeads");
			_fFlipBlocked = Bind(typeFromHandle, "flipBlocked");
			_fCurrentCoin = Bind(typeFromHandle, "currentCoin");
		}
	}

	private static FieldInfo Bind(Type t, string name)
	{
		try
		{
			FieldInfo field = t.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (field == null)
			{
				MissingMembers.Add(t.Name + "." + name);
				ModLog.Warn("could not bind private field " + t.Name + "." + name);
			}
			return field;
		}
		catch (Exception e)
		{
			MissingMembers.Add(t.Name + "." + name);
			ModLog.Error("binding " + t.Name + "." + name, e);
			return null;
		}
	}

	public static bool IsFlipping()
	{
		try
		{
			return _fIsFlipping != null && _coin != null && (bool)_fIsFlipping.GetValue(_coin);
		}
		catch (Exception e)
		{
			ModLog.Error("read isFlipping", e);
			return false;
		}
	}

	public static bool PrevWasHeads()
	{
		try
		{
			return _fPrevWasHeads != null && _coin != null && (bool)_fPrevWasHeads.GetValue(_coin);
		}
		catch (Exception e)
		{
			ModLog.Error("read prevWasHeads", e);
			return false;
		}
	}

	public static bool FlipBlocked()
	{
		try
		{
			return _fFlipBlocked != null && _coin != null && (bool)_fFlipBlocked.GetValue(_coin);
		}
		catch (Exception e)
		{
			ModLog.Error("read flipBlocked", e);
			return false;
		}
	}

	public static int CurrentCoin()
	{
		try
		{
			return (_fCurrentCoin != null && _coin != null) ? ((int)_fCurrentCoin.GetValue(_coin)) : 0;
		}
		catch (Exception e)
		{
			ModLog.Error("read currentCoin", e);
			return 0;
		}
	}

	public static long MoneyInCents()
	{
		if (!(_money != null))
		{
			return 0L;
		}
		return _money.moneyInCents;
	}

	public static int Streak()
	{
		if (!(_coin != null))
		{
			return 0;
		}
		return _coin.GetHeadsStreak();
	}

	public static int NumFlips()
	{
		if (!(_coin != null))
		{
			return 0;
		}
		return _coin.GetNumFlips();
	}

	public static float HeadsChance()
	{
		if (!(_coin != null))
		{
			return 0f;
		}
		return _coin.flipHeadsChance;
	}

	public static int BaseWorth()
	{
		if (!(_coin != null))
		{
			return 0;
		}
		return _coin.baseFlipWorthInCents;
	}

	public static float ComboMult()
	{
		if (!(_coin != null))
		{
			return 1f;
		}
		return _coin.flipComboMultiplier;
	}

	public static float FlipDuration()
	{
		if (!(_coin != null))
		{
			return 1f;
		}
		return _coin.flipDuration;
	}

	public static int PanelArrangement()
	{
		if (!(_panels != null))
		{
			return -1;
		}
		return _panels.GetCurrentArrangement();
	}

	public static bool FlippedThisSession()
	{
		if (_coin != null)
		{
			return _coin.flippedThisSession;
		}
		return false;
	}

	public static long PayoutForStreak(int streakAfterFlip)
	{
		try
		{
			if (streakAfterFlip < 1)
			{
				return 0L;
			}
			float f = Mathf.Pow(ComboMult(), streakAfterFlip - 1);
			return BaseWorth() * Mathf.CeilToInt(f);
		}
		catch (Exception e)
		{
			ModLog.Error("PayoutForStreak", e);
			return 0L;
		}
	}

	public static long NextHeadsPayout()
	{
		return PayoutForStreak(Streak() + 1);
	}

	public static void DoFlip()
	{
		if (_coin == null)
		{
			throw new InvalidOperationException("CoinFlip not resolved");
		}
		_coin.DoFlip();
	}

	public static void SaveGame()
	{
		if (_meta == null)
		{
			throw new InvalidOperationException("MetaManager not resolved");
		}
		_meta.SaveGame();
	}

	public static string[] VisibleMessages()
	{
		try
		{
			return (_messages != null) ? _messages.GetVisibleMessages() : new string[0];
		}
		catch (Exception e)
		{
			ModLog.Error("GetVisibleMessages", e);
			return new string[0];
		}
	}

	public static void Invalidate()
	{
		_coin = null;
		_money = null;
		_panels = null;
		_messages = null;
		_meta = null;
	}
}
