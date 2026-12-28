using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;

namespace UnfairFlipsAccess;

internal static class SelfTest
{
	private sealed class Check
	{
		public string Type;

		public string Member;

		public char Kind;

		public bool Required;

		public Check(string t, string m, char k, bool required = true)
		{
			Type = t;
			Member = m;
			Kind = k;
			Required = required;
		}
	}

	private static readonly Check[] Checks = new Check[36]
	{
		new Check("CoinFlip", "DoFlip", 'M'),
		new Check("CoinFlip", "GetHeadsStreak", 'M'),
		new Check("CoinFlip", "GetNumFlips", 'M'),
		new Check("CoinFlip", "flipHeadsChance", 'F'),
		new Check("CoinFlip", "baseFlipWorthInCents", 'F'),
		new Check("CoinFlip", "flipComboMultiplier", 'F'),
		new Check("CoinFlip", "flipDuration", 'F'),
		new Check("CoinFlip", "flippedThisSession", 'F'),
		new Check("CoinFlip", "metaManager", 'F'),
		new Check("CoinFlip", "isFlipping", 'F'),
		new Check("CoinFlip", "prevWasHeads", 'F'),
		new Check("CoinFlip", "flipBlocked", 'F'),
		new Check("CoinFlip", "currentCoin", 'F'),
		new Check("CoinFlip", "headsComboNum", 'F'),
		new Check("CoinFlip", "numFlips", 'F'),
		new Check("PlayerMoney", "moneyInCents", 'F'),
		new Check("PanelManager", "GetCurrentArrangement", 'M'),
		new Check("PanelManager", "SetPanelArrangement", 'M', required: false),
		new Check("MessageManager", "GetVisibleMessages", 'M'),
		new Check("MessageManager", "ShowMessage", 'M', required: false),
		new Check("MetaManager", "SaveGame", 'M'),
		new Check("MetaManager", "shopButtons", 'F', required: false),
		new Check("MetaManager", "ResetGame", 'M', required: false),
		new Check("ShopButton", "Buy", 'M', required: false),
		new Check("ShopButton", "GetShopLevel", 'M'),
		new Check("ShopButton", "costs", 'F'),
		new Check("ShopButton", "upgradeLevel", 'F', required: false),
		new Check("ShopButton", "upgradeType", 'F', required: false),
		new Check("ShopButton", "purchaseText", 'F'),
		new Check("ShopButton", "allOutText", 'F', required: false),
		new Check("ShopButton", "button", 'F'),
		new Check("CoinFlip", "UnlockCheevo", 'M'),
		new Check("MetaManager", "WipeGame", 'M'),
		new Check("AudioButton", "Click", 'M'),
		new Check("AudioButton", "audioEnabled", 'F'),
		new Check("QuitButton", "Click", 'M')
	};

	private const BindingFlags ANY = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

	public static bool RunAndSpeak()
	{
		List<string> list = new List<string>();
		List<string> list2 = new List<string>();
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.AppendLine("---- SelfTest ----");
		Assembly assembly = null;
		try
		{
			assembly = typeof(CoinFlip).Assembly;
		}
		catch (Exception e)
		{
			ModLog.Error("SelfTest: cannot reach Assembly-CSharp", e);
			Speech.Say("Self test failed. The mod cannot see the game's code at all. The game has probably been updated.");
			return false;
		}
		stringBuilder.AppendLine("assembly: " + assembly.FullName);
		Dictionary<string, List<Check>> dictionary = new Dictionary<string, List<Check>>();
		Check[] checks = Checks;
		foreach (Check check in checks)
		{
			if (!dictionary.ContainsKey(check.Type))
			{
				dictionary[check.Type] = new List<Check>();
			}
			dictionary[check.Type].Add(check);
		}
		foreach (KeyValuePair<string, List<Check>> item in dictionary)
		{
			Type type = null;
			try
			{
				type = assembly.GetType(item.Key, throwOnError: false);
			}
			catch
			{
			}
			if (type == null)
			{
				stringBuilder.AppendLine("  TYPE MISSING: " + item.Key);
				foreach (Check item2 in item.Value)
				{
					(item2.Required ? list : list2).Add(item2.Type + "." + item2.Member);
				}
				continue;
			}
			foreach (Check item3 in item.Value)
			{
				bool flag = false;
				try
				{
					flag = ((item3.Kind == 'F') ? (type.GetField(item3.Member, BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic) != null) : (type.GetMethod(item3.Member, BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic) != null));
				}
				catch (Exception e2)
				{
					ModLog.Error("SelfTest probe " + item3.Type + "." + item3.Member, e2);
				}
				stringBuilder.AppendLine("  " + (flag ? "ok   " : "MISS ") + item3.Kind + " " + item3.Type + "." + item3.Member + (item3.Required ? "" : "  (optional)"));
				if (!flag)
				{
					(item3.Required ? list : list2).Add(item3.Type + "." + item3.Member);
				}
			}
		}
		bool flag2 = false;
		try
		{
			flag2 = GameBinding.Resolve();
		}
		catch
		{
		}
		stringBuilder.AppendLine("  scene roots resolved: " + flag2);
		stringBuilder.AppendLine("------------------");
		ModLog.Info(stringBuilder.ToString());
		if (list.Count > 0)
		{
			string text = string.Join(", ", list.ToArray());
			ModLog.Error("SelfTest FAILED. Missing required: " + text);
			Speech.Say("Self test failed. " + list.Count + " required game members are missing, including " + list[0] + ". The game has probably been updated and this mod needs a rebuild. Details are in UnfairFlipsAccess dot log.");
			return false;
		}
		if (list2.Count > 0)
		{
			ModLog.Warn("SelfTest passed with " + list2.Count + " optional members missing: " + string.Join(", ", list2.ToArray()));
			Speech.Say("Self test passed for the coin screen, but " + list2.Count + " members used by later screens are missing. " + (flag2 ? "" : "The game scene is not loaded yet. "));
			return true;
		}
		Speech.Say("Self test passed. All " + Checks.Length + " game members found. " + (flag2 ? "The coin scene is loaded and ready." : "The coin scene is not loaded yet, which is normal on the title screen."));
		return true;
	}
}
