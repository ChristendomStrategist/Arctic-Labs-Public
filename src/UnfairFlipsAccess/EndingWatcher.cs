using System;
using System.Reflection;
using HarmonyLib;

namespace UnfairFlipsAccess;

internal static class EndingWatcher
{
	private static Harmony _harmony;

	private static bool _endingSeen;

	public static string LastEndingFate { get; private set; }

	public static void Install()
	{
		try
		{
			_harmony = new Harmony("com.julianlee.unfairflipsaccess");
			MethodInfo methodInfo = AccessTools.Method(typeof(CoinFlip), "UnlockCheevo", new Type[1] { typeof(string) });
			if (methodInfo == null)
			{
				ModLog.Warn("CoinFlip.UnlockCheevo not found -- endings will not be announced.");
			}
			else
			{
				_harmony.Patch(methodInfo, new HarmonyMethod(typeof(EndingWatcher), "OnCheevo"));
				ModLog.Info("patched CoinFlip.UnlockCheevo");
			}
			MethodInfo methodInfo2 = AccessTools.Method(typeof(MetaManager), "WipeGame");
			if (methodInfo2 == null)
			{
				ModLog.Warn("MetaManager.WipeGame not found -- wipes will not be announced.");
				return;
			}
			_harmony.Patch(methodInfo2, new HarmonyMethod(typeof(EndingWatcher), "OnWipe"));
			ModLog.Info("patched MetaManager.WipeGame");
		}
		catch (Exception e)
		{
			ModLog.Error("EndingWatcher.Install", e);
		}
	}

	public static void Uninstall()
	{
		try
		{
			if (_harmony != null)
			{
				_harmony.UnpatchSelf();
			}
		}
		catch (Exception e)
		{
			ModLog.Error("EndingWatcher.Uninstall", e);
		}
		_harmony = null;
	}

	public static void Reset()
	{
		_endingSeen = false;
		LastEndingFate = null;
	}

	private static void OnCheevo(string __0)
	{
		try
		{
			if (!string.IsNullOrEmpty(__0))
			{
				ModLog.Info("cheevo: " + __0);
				string text = EndingFate(__0);
				if (text != null)
				{
					_endingSeen = true;
					LastEndingFate = text;
					Speech.Say(text + " That is the ending. Ten heads in a row, and the save has been reset.", interrupt: false);
				}
			}
		}
		catch (Exception e)
		{
			ModLog.Error("EndingWatcher.OnCheevo", e);
		}
	}

	private static void OnWipe()
	{
		try
		{
			ModLog.Info("MetaManager.WipeGame() called");
			int num = GameBinding.Streak();
			if (num >= 10 || _endingSeen)
			{
				ModLog.Info("wipe attributed to the ending (streak " + num + ")");
			}
			else
			{
				Speech.Say("Warning. The save file has been wiped and the game reset.");
			}
		}
		catch (Exception e)
		{
			ModLog.Error("EndingWatcher.OnWipe", e);
		}
	}

	private static string EndingFate(string id)
	{
		return id switch
		{
			"ENDING_ROLL" => "Your coin rolled off the table and away.", 
			"ENDING_EGGBUG" => "Your coin turned into a bug and left.", 
			"ENDING_UP" => "Your coin went up and never came back down.", 
			"ENDING_BOOM" => "Your coin exploded.", 
			"ENDING_10FLIP" => "Your coin landed heads, and you got a good job sticker.", 
			_ => null, 
		};
	}

	public static bool EndingOnScreen()
	{
		try
		{
			int num = GameBinding.PanelArrangement();
			return num == 4 || num == 5;
		}
		catch
		{
			return false;
		}
	}
}
