using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using PlagueIncAccess;
using PlagueIncAccess.Windowless;
using UnityEngine;

namespace Accessibility;

/// <summary>
/// Active abilities and everything else the game has you aim at the map: hordes, flights,
/// vampires, worm planes and nuclear strikes. Some take two countries, where from and where to.
/// The game takes the second one from the mouse, so this puts the chosen country under it.
/// </summary>
public static class AbilityTargeting
{
	private static readonly Dictionary<object, Vector3[]> s_land = new Dictionary<object, Vector3[]>();

	private static readonly Dictionary<object, Vector3> s_centre = new Dictionary<object, Vector3>();

	private static object s_world;

	internal static bool SuppressStartHook { get; private set; }

	private static object Hud => GameRef.Static("CHUDScreen", "instance");

	private static object Map => GameRef.Static("CInterfaceManager", "instance");

	private static object Button => GameRef.Get(Hud, "abilitySubscreen.currentAbility");

	private static object Source => GameRef.Get(Map, "mpTargetBubbleStart");

	private static string Mode => GameRef.Get(Hud, "HudInterfaceMode")?.ToString() ?? "";

	private static bool IsSecondStep(string mode)
	{
		switch (mode)
		{
		case "Neurax":
		case "NukeStrike":
		case "SendHorde":
		case "SendApeHorde":
		case "SendApeColony":
		case "SendUnscheduledFlight":
		case "SendVampire":
			return true;
		}
		return false;
	}

	public static bool IsArmed => !IsGone(Button) || IsSecondStep(Mode);

	/// <summary>Changes whenever the countries that can be chosen do.</summary>
	public static string State => IsArmed ? (Mode + " " + ArmedName) : "";

	public static string ArmedName
	{
		get
		{
			string name = NameOfButton(Button);
			if (name != null)
			{
				return name;
			}
			switch (Mode)
			{
			case "Neurax":
				return "Worm plane";
			case "SendHorde":
				return "Zombie horde";
			case "NukeStrike":
				return "Nuclear strike";
			}
			return "Ability";
		}
	}

	private static bool IsGone(object o)
	{
		return o == null || (o is UnityEngine.Object unity && unity == null);
	}

	internal static string NameOfButton(object button)
	{
		return IsGone(button) ? null : TitleOf(GameRef.Get(button, "ability"));
	}

	internal static string TitleOf(object ability)
	{
		string key = GameRef.Get(ability, "aaTitle") as string;
		return string.IsNullOrEmpty(key) ? null : GameRef.Clean(AccessibilityMgr.LocaliseGameKey(key) ?? key);
	}

	internal static string TitleOf(int abilityType)
	{
		if (GameRef.Get(GameRef.Static("CGameManager", "game"), "Abilities") is IDictionary abilities)
		{
			foreach (DictionaryEntry entry in abilities)
			{
				if (Convert.ToInt32(entry.Key) == abilityType)
				{
					return TitleOf(entry.Value) ?? "Ability";
				}
			}
		}
		return "Ability";
	}

	private static int Cost(object button)
	{
		Type type = PlagueIncAccess.Plugin.Binders.TypeCache.Resolve("CGameManager");
		object disease = WindowlessCountryScanner.PlayerDisease();
		object kind = GameRef.Get(button, "abilityType");
		if (type == null || disease == null || kind == null)
		{
			return -1;
		}
		return Convert.ToInt32(type.GetMethods().First(m => m.Name == "GetActiveAbilityCost" && m.GetParameters().Length == 2).Invoke(null, new object[2] { kind, disease }));
	}

	private static string CostWords(object button)
	{
		int cost = Cost(button);
		string text = (cost > 0) ? (", " + cost + " DNA") : ((cost == 0) ? ", free" : "");
		if (GameRef.Int(button, "ability.aaLimited") == 1)
		{
			int left = GameRef.Int(button, "ability.aaLimitedUsesAvailable");
			int days = GameRef.Int(button, "ability.aaLimitedTurnsUntilIncrease");
			text += ", " + GameRef.Count(left, "use") + " left";
			if (left < GameRef.Int(button, "ability.aaLimitedMaxCount") && days > 0)
			{
				text += ", another in " + GameRef.Count(days, "day");
			}
		}
		return text;
	}

	private static IList Buttons()
	{
		return GameRef.Get(Hud, "abilitySubscreen.abilityButtons") as IList;
	}

	/// <summary>Every ability there is so far, with its key.</summary>
	public static string List()
	{
		IList buttons = Buttons();
		if (buttons == null || buttons.Count == 0)
		{
			return "No abilities yet. Some traits bring one.";
		}
		StringBuilder text = new StringBuilder(GameRef.Count(buttons.Count, "ability", "abilities") + ". ");
		for (int i = 0; i < buttons.Count; i++)
		{
			object ability = GameRef.Get(buttons[i], "ability");
			// Not the PC one next to it: there the game has the texts of two abilities swapped.
			string about = GameRef.Get(ability, "aaDescription") as string;
			about = string.IsNullOrEmpty(about) ? null : GameRef.Clean((AccessibilityMgr.LocaliseGameKey(about) ?? about).Replace("%s", Cost(buttons[i]).ToString()));
			text.Append(GameRef.Sentence((i + 1) + ", " + (NameOfButton(buttons[i]) ?? "Ability") + CostWords(buttons[i]), about)).Append(' ');
		}
		return text.ToString().Trim();
	}

	// ---- countries ----

	private static object ViewOf(object country)
	{
		return GameRef.TryCall(Map, "GetCountryView", GameRef.Get(country, "id"));
	}

	private static string NameOfView(object view)
	{
		return WindowlessCountryScanner.DisplayNameOf(GameRef.TryCall(view, "GetCountry"));
	}

	/// <summary>Points spread over the country's land.</summary>
	private static Vector3[] Land(object view)
	{
		object world = GameRef.Static("World", "instance");
		if (world != s_world)
		{
			s_world = world;
			s_land.Clear();
			s_centre.Clear();
		}
		if (!s_land.TryGetValue(view, out Vector3[] points))
		{
			points = new Vector3[0];
			if (GameRef.Get(view, "colliderMesh") is MeshFilter filter && filter != null)
			{
				Vector3[] corners = filter.mesh.vertices;
				int[] triangles = filter.mesh.triangles;
				points = new Vector3[triangles.Length / 3];
				for (int i = 0; i < points.Length; i++)
				{
					points[i] = filter.transform.TransformPoint((corners[triangles[i * 3]] + corners[triangles[i * 3 + 1]] + corners[triangles[i * 3 + 2]]) / 3f);
				}
			}
			s_land[view] = points;
		}
		return points;
	}

	private static float Flat(Vector3 a, Vector3 b)
	{
		return Vector2.Distance(a, b);
	}

	private static Vector3 Nearest(Vector3[] land, Vector3 to)
	{
		Vector3 best = land[0];
		foreach (Vector3 point in land)
		{
			if (Flat(point, to) < Flat(best, to))
			{
				best = point;
			}
		}
		return best;
	}

	/// <summary>A point on land, as near the middle of the country as there is.</summary>
	private static Vector3 Centre(object view)
	{
		Vector3[] land = Land(view);
		if (land.Length == 0)
		{
			return ((Component)view).transform.position;
		}
		if (!s_centre.TryGetValue(view, out Vector3 centre))
		{
			Vector3 low = land[0];
			Vector3 high = land[0];
			foreach (Vector3 point in land)
			{
				low = Vector3.Min(low, point);
				high = Vector3.Max(high, point);
			}
			centre = s_centre[view] = Nearest(land, (low + high) / 2f);
		}
		return centre;
	}

	/// <summary>Where in the country a vampire can land, which has only so much range.</summary>
	private static bool InReach(object view, object country, out Vector3 point)
	{
		point = Centre(view);
		object disease = WindowlessCountryScanner.PlayerDisease();
		Vector3 start = (Vector3)GameRef.Get(Map, "splineStartPosition");
		float range = Convert.ToSingle(GameRef.Call(disease, "GetMaxVampireFlightDistance"));
		if (Flat(point, start) <= range)
		{
			return true;
		}
		if (Convert.ToSingle(GameRef.Get(disease, "castleReturnSpeed")) > 0f && GameRef.Get(GameRef.Call(country, "GetLocalDisease", disease), "castleState")?.ToString() == "CASTLE_ALIVE")
		{
			return true;
		}
		Vector3[] land = Land(view);
		if (land.Length > 0)
		{
			point = Nearest(land, start);
		}
		return Flat(point, start) <= range;
	}

	/// <summary>A horde walks into the first country on its way.</summary>
	private static object HordeStops(object mode, object view)
	{
		return GameRef.Call(Hud, "GetHoverCountry", mode, Source, view, GameRef.Get(Map, "splineStartPosition"), Centre(view), false);
	}

	public static bool IsValidTarget(object country)
	{
		try
		{
			object view = ViewOf(country);
			if (IsGone(view) || !IsArmed)
			{
				return false;
			}
			object mode = GameRef.Get(Hud, "HudInterfaceMode");
			string name = mode.ToString();
			if (!IsSecondStep(name))
			{
				return GameRef.Call(Map, "IsValidHoverState", mode, view, null) is bool valid && valid;
			}
			if (view == Source)
			{
				return false;
			}
			switch (name)
			{
			case "SendVampire":
				return InReach(view, country, out _);
			case "SendHorde":
				return HordeStops(mode, view) == view;
			}
			return true;
		}
		catch (Exception e)
		{
			PIALog.Warn("IsValidTarget: " + (e.InnerException ?? e).Message);
			return false;
		}
	}

	private static int ValidTargetCount()
	{
		int count = 0;
		foreach (object country in GameRef.Get(GameRef.Static("World", "instance"), "countries") as IEnumerable ?? new object[0])
		{
			if (IsValidTarget(country))
			{
				count++;
			}
		}
		return count;
	}

	// ---- what is said ----

	private static string Prompt()
	{
		switch (Mode)
		{
		case "SelectHorde":
			return "Choose the country the horde leaves from";
		case "SelectApeHorde":
			return "Choose the country the apes leave from";
		case "SelectUnscheduledFlight":
			return "Choose the country the flight leaves from";
		case "SelectVampire":
			return "Choose the country of the vampire to send";
		case "NukeStrike":
			return "Choose the country to strike";
		}
		return IsSecondStep(Mode) ? "Choose where it goes" : "Choose a country";
	}

	private static string Advice()
	{
		int count = ValidTargetCount();
		if (count == 0)
		{
			return "No country can be chosen right now. Backspace cancels.";
		}
		return Prompt() + ". The list now holds only the " + ((count == 1) ? "one country" : (count + " countries")) + " that will do. Enter chooses, Backspace cancels.";
	}

	public static void Describe()
	{
		AccessibilityMgr.Say(IsArmed ? (ArmedName + CostWords(Button) + ". " + Advice()) : "No ability chosen. F9 lists yours, 1 to 5 use them.", interrupt: true);
	}

	internal static void DescribeBubble(string before)
	{
		AccessibilityMgr.Say(GameRef.Sentence(before, ArmedName + " from " + NameOfView(Source)) + " " + Advice(), interrupt: true);
	}

	/// <summary>", key 2", for the place an ability has on the bar.</summary>
	internal static string KeyFor(object ability)
	{
		IList buttons = Buttons();
		for (int i = 0; buttons != null && i < buttons.Count; i++)
		{
			if (GameRef.Get(buttons[i], "ability") == ability)
			{
				return CostWords(buttons[i]) + ", key " + (i + 1);
			}
		}
		return "";
	}

	internal static void AnnounceArmed(object button)
	{
		AccessibilityMgr.Say((NameOfButton(button) ?? "Ability") + ". " + Advice(), interrupt: true);
	}

	public static void Cancel()
	{
		string name = IsArmed ? ArmedName : null;
		if (name != null)
		{
			// Gives a worm plane or a horde its bubble back.
			GameRef.TryCall(Map, "TargetBubbleCancel");
		}
		AccessibilityMgr.Say((name == null) ? "Nothing to cancel." : (name + " cancelled."), interrupt: true);
	}

	public static void Fire(int slot)
	{
		object bar = GameRef.Get(Hud, "abilitySubscreen");
		IList buttons = Buttons();
		if (buttons == null || buttons.Count == 0)
		{
			AccessibilityMgr.Say("No abilities yet. Some traits bring one.", interrupt: true);
			return;
		}
		if (slot >= buttons.Count)
		{
			AccessibilityMgr.Say("No ability " + (slot + 1) + ". You have " + buttons.Count + ".", interrupt: true);
			return;
		}
		object button = buttons[slot];
		string name = NameOfButton(button) ?? "Ability";
		if (!(button as Component).gameObject.activeInHierarchy)
		{
			AccessibilityMgr.Say("Abilities work from the map. Backspace goes back to it.", interrupt: true);
			return;
		}
		if (IsArmed && Equals(GameRef.Get(Button, "abilityType"), GameRef.Get(button, "abilityType")))
		{
			Cancel();
			return;
		}
		SuppressStartHook = true;
		try
		{
			object start = Enum.Parse(PlagueIncAccess.Plugin.Binders.TypeCache.Resolve("CActionManager").GetNestedType("ActionType"), "START");
			GameRef.Call(bar, "ActionAbility", start, slot);
		}
		finally
		{
			SuppressStartHook = false;
		}
		if (IsArmed)
		{
			AccessibilityMgr.Say(name + CostWords(button) + ". " + Advice(), interrupt: true);
			return;
		}
		int cost = Cost(button);
		int points = GameRef.Int(WindowlessCountryScanner.PlayerDisease(), "evoPoints");
		AccessibilityMgr.Say((cost > points) ? (name + " needs " + cost + " DNA, you have " + points + ".") : (name + " cannot be used right now."), interrupt: true);
	}

	/// <summary>Chooses a country for whatever is being aimed.</summary>
	public static void Choose(object country)
	{
		object view = ViewOf(country);
		object mode = GameRef.Get(Hud, "HudInterfaceMode");
		string name = ArmedName;
		string where = WindowlessCountryScanner.DisplayNameOf(country) ?? "that country";
		bool second = IsSecondStep(mode.ToString());
		string from = second ? NameOfView(Source) : null;
		if (!IsValidTarget(country))
		{
			AccessibilityMgr.Say(WhyNot(mode, view, where, from), interrupt: true);
			return;
		}
		Vector3 point = Centre(view);
		if (mode.ToString() == "SendVampire")
		{
			InReach(view, country, out point);
		}
		PutUnderMouse(view);
		GameRef.Call(Hud, "OnCountryClick", view, point, true);
		if (!IsArmed)
		{
			AccessibilityMgr.Say(second ? (name + " sent from " + from + " to " + where + ".") : (name + ", " + where + "."), interrupt: true);
		}
		else if (Mode != mode.ToString())
		{
			AccessibilityMgr.Say("From " + where + ". " + Advice(), interrupt: true);
		}
		else
		{
			PutUnderMouse(null);
			AccessibilityMgr.Say(name + " did not work on " + where + ". Enter tries again, Backspace cancels.", interrupt: true);
		}
	}

	private static void PutUnderMouse(object view)
	{
		object map = Map;
		ReflCache.Prop(map.GetType(), "HoverCountry").SetValue(map, view, null);
	}

	private static string WhyNot(object mode, object view, string where, string from)
	{
		if (from != null && view == Source)
		{
			return "It starts from " + where + ". Choose another country.";
		}
		if (mode.ToString() == "SendVampire")
		{
			return where + " is out of reach from " + from + ".";
		}
		if (mode.ToString() == "SendHorde")
		{
			string stop = NameOfView(HordeStops(mode, view));
			return "The way to " + where + " leads through " + (stop ?? "another country") + ", where the horde would stop.";
		}
		return ArmedName + " cannot be used on " + where + " now.";
	}
}
