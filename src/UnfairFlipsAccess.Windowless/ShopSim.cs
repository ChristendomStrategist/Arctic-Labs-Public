using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

namespace UnfairFlipsAccess.Windowless;

internal static class ShopSim
{
	private static FieldInfo _fButton;

	public static ShopSnapshot Capture()
	{
		ShopSnapshot shopSnapshot = new ShopSnapshot();
		try
		{
			if (!GameBinding.Ready)
			{
				shopSnapshot.Problem = "The game is not loaded yet.";
				return shopSnapshot;
			}
			shopSnapshot.Money = GameBinding.MoneyInCents();
			ShopButton[] array = null;
			MetaManager meta = GameBinding.Meta;
			if (meta != null)
			{
				try
				{
					array = meta.shopButtons;
				}
				catch
				{
				}
			}
			if (array == null || array.Length == 0)
			{
				try
				{
					array = UnityEngine.Object.FindObjectsOfType<ShopButton>();
				}
				catch
				{
				}
			}
			if (array == null || array.Length == 0)
			{
				shopSnapshot.Problem = "The shop is not open.";
				return shopSnapshot;
			}
			ShopButton[] array2 = array;
			foreach (ShopButton shopButton in array2)
			{
				if (shopButton == null)
				{
					continue;
				}
				ShopEntry shopEntry = new ShopEntry
				{
					Button = shopButton
				};
				try
				{
					shopEntry.Name = shopButton.purchaseText;
				}
				catch
				{
				}
				try
				{
					shopEntry.AllOutText = shopButton.allOutText;
				}
				catch
				{
				}
				try
				{
					shopEntry.Level = shopButton.GetShopLevel();
				}
				catch
				{
				}
				try
				{
					shopEntry.MaxLevel = ((shopButton.costs != null) ? shopButton.costs.Length : 0);
				}
				catch
				{
				}
				shopEntry.Maxed = shopEntry.MaxLevel > 0 && shopEntry.Level >= shopEntry.MaxLevel;
				if (!shopEntry.Maxed)
				{
					try
					{
						if (shopButton.costs != null && shopEntry.Level >= 0 && shopEntry.Level < shopButton.costs.Length)
						{
							shopEntry.Cost = shopButton.costs[shopEntry.Level];
						}
					}
					catch
					{
					}
					shopEntry.Affordable = shopEntry.Cost.HasValue && shopSnapshot.Money >= shopEntry.Cost.Value;
				}
				if (string.IsNullOrEmpty(shopEntry.Name))
				{
					shopEntry.Name = "Upgrade";
				}
				shopSnapshot.Entries.Add(shopEntry);
			}
			shopSnapshot.Ready = shopSnapshot.Entries.Count > 0;
			if (!shopSnapshot.Ready)
			{
				shopSnapshot.Problem = "No upgrades were found.";
			}
		}
		catch (Exception e)
		{
			ModLog.Error("ShopSim.Capture", e);
			shopSnapshot.Problem = "The shop could not be read.";
		}
		return shopSnapshot;
	}

	private static Button ResolveButton(ShopButton sb)
	{
		if (sb == null)
		{
			return null;
		}
		try
		{
			if (_fButton == null)
			{
				_fButton = typeof(ShopButton).GetField("button", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				if (_fButton == null)
				{
					ModLog.Warn("ShopButton.button not found");
				}
			}
			return (_fButton != null) ? (_fButton.GetValue(sb) as Button) : null;
		}
		catch (Exception e)
		{
			ModLog.Error("ResolveButton", e);
			return null;
		}
	}

	public static void Buy(ShopEntry e)
	{
		if (e == null || e.Button == null)
		{
			Speech.Say("That upgrade is not available.");
			return;
		}
		if (e.Maxed)
		{
			Speech.Say(e.Name + " is fully upgraded" + (string.IsNullOrEmpty(e.AllOutText) ? "." : (". " + e.AllOutText)));
			return;
		}
		if (!e.Cost.HasValue)
		{
			Speech.Say(e.Name + " has no readable price, so it was not bought.");
			return;
		}
		long num = GameBinding.MoneyInCents();
		if (num < e.Cost.Value)
		{
			Speech.Say("Cannot afford " + e.Name + ". It costs " + Fmt.Money(e.Cost.Value) + " and you have " + Fmt.Money(num) + ".");
			return;
		}
		int level = e.Level;
		long num2 = num;
		try
		{
			Button button = ResolveButton(e.Button);
			if (button == null)
			{
				Speech.Say(e.Name + " has no button to press.");
				return;
			}
			button.onClick.Invoke();
		}
		catch (Exception e2)
		{
			ModLog.Error("ShopSim.Buy", e2);
			Speech.Say(e.Name + " could not be bought.");
			return;
		}
		int num3 = level;
		long num4 = num2;
		try
		{
			num3 = e.Button.GetShopLevel();
		}
		catch
		{
		}
		num4 = GameBinding.MoneyInCents();
		if (num3 > level)
		{
			long num5 = num2 - num4;
			string text = ((e.MaxLevel > 0) ? (" Level " + num3 + " of " + e.MaxLevel + ".") : (" Level " + num3 + "."));
			Speech.Say("Bought " + e.Name + "." + text + ((num5 > 0) ? (" Spent " + Fmt.Money(num5) + ".") : "") + " Balance " + Fmt.Money(num4) + ".");
		}
		else
		{
			ModLog.Warn("buy did not raise level for " + e.Name + " (level " + level + ", money " + num2 + "->" + num4 + ")");
			Speech.Say(e.Name + " was not bought. Balance " + Fmt.Money(num4) + ".");
		}
	}
}
