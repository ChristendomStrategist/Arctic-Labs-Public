using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Accessibility;
using PlagueIncAccess.Plugin;
using PlagueIncAccess.Plugin.Binders;
using PlagueIncAccess.Speech;
using UnityEngine;

namespace PlagueIncAccess.Windowless;

public sealed class WindowlessStartCountryScreen : WindowlessScreen
{
	private struct Gate
	{
		public bool Ok;

		public string Reason;

		public static Gate Yes()
		{
			Gate result = default(Gate);
			result.Ok = true;
			result.Reason = null;
			return result;
		}

		public static Gate No(string why)
		{
			Gate result = default(Gate);
			result.Ok = false;
			result.Reason = why;
			return result;
		}
	}

	private const BindingFlags BF = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

	private const BindingFlags PubStatic = BindingFlags.Static | BindingFlags.Public;

	private MonoBehaviour _screen;

	private bool _fixedResolved;

	private bool _isFixed;

	private string _fixedId;

	private string _fixedName;

	public override string Title => "Select starting country";

	public void UseScreen(MonoBehaviour screen)
	{
		if (screen != null)
		{
			_screen = screen;
		}
	}

	private MonoBehaviour Screen()
	{
		if (_screen != null)
		{
			return _screen;
		}
		try
		{
			Type type = TypeOf("CCountrySelect");
			object obj = type?.GetField("instance", BindingFlags.Static | BindingFlags.Public)?.GetValue(null);
			MonoBehaviour monoBehaviour = (MonoBehaviour)((obj is MonoBehaviour) ? obj : null);
			if (monoBehaviour != null)
			{
				return monoBehaviour;
			}
			UnityEngine.Object @object = PlagueIncAccess.SceneFind.First(type);
			return (MonoBehaviour)((@object is MonoBehaviour) ? @object : null);
		}
		catch
		{
			return null;
		}
	}

	protected override void BuildRows(List<ModelRow> rows)
	{
		_fixedResolved = false;
		IEnumerable enumerable = Countries();
		if (enumerable == null)
		{
			return;
		}
		List<object> list = new List<object>();
		foreach (object item in enumerable)
		{
			if (item != null)
			{
				list.Add(item);
			}
		}
		list.Sort(delegate(object a, object b)
		{
			int num = CountryContinentMap.ContinentRank(ContinentOf(a));
			int num2 = CountryContinentMap.ContinentRank(ContinentOf(b));
			return (num != num2) ? num.CompareTo(num2) : string.Compare(WindowlessCountryScanner.NameOf(a), WindowlessCountryScanner.NameOf(b), StringComparison.Ordinal);
		});
		foreach (object item2 in list)
		{
			object c = item2;
			rows.Add(new ModelRow
			{
				Label = SpokenName(c),
				Group = ContinentOf(c),
				Tag = c,
				Detail = () => WindowlessCountryScanner.Dossier(c),
				Commit = delegate
				{
					CommitCountry(c);
				}
			});
		}
	}

	public string Header()
	{
		int count = base.Count;
		if (count == 0)
		{
			return "Select a starting country. The country list is not ready yet. Wait a moment and press Escape then re-enter, or use the mouse.";
		}
		StringBuilder stringBuilder = new StringBuilder();
		if (IsFixedStart())
		{
			string value = FixedCountryName();
			if (!string.IsNullOrEmpty(value))
			{
				stringBuilder.Append("Select a starting country. This scenario starts the plague in ").Append(value).Append(", which is already chosen and focused. Press Enter on it to begin. The other countries are listed but cannot be picked. ");
			}
			else
			{
				stringBuilder.Append("Select a starting country. This scenario fixes where the plague starts, but the map has not named the country yet. Wait a moment, then press Escape and re-enter. ");
			}
		}
		else
		{
			stringBuilder.Append(WindowlessCountryScanner.IsCureGame() ? "Select a country for your headquarters. " : "Select a starting country. ").Append(count).Append(" countries. ");
		}
		Gate gate = ScreenGate();
		if (!gate.Ok)
		{
			stringBuilder.Append(Capitalise(gate.Reason)).Append(". ");
		}
		stringBuilder.Append("Tab cycles continents, type a letter to jump, Space reads the country's routes and population.");
		return stringBuilder.ToString();
	}

	private static IEnumerable Countries()
	{
		try
		{
			object obj = WorldObj();
			if (obj == null)
			{
				return null;
			}
			return (obj.GetType().GetField("countries", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj) ?? obj.GetType().GetProperty("countries", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj, null)) as IEnumerable;
		}
		catch
		{
			return null;
		}
	}

	private static object WorldObj()
	{
		try
		{
			Type type = TypeOf("World");
			return type?.GetField("instance", BindingFlags.Static | BindingFlags.Public)?.GetValue(null) ?? type?.GetProperty("instance", BindingFlags.Static | BindingFlags.Public)?.GetValue(null, null);
		}
		catch
		{
			return null;
		}
	}

	private static string ContinentOf(object country)
	{
		return WindowlessCountryScanner.ContinentOf(country);
	}

	private static string IdOf(object country)
	{
		try
		{
			string text = country.GetType().GetProperty("id", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(country, null) as string;
			if (!string.IsNullOrEmpty(text))
			{
				return text;
			}
			return country.GetType().GetField("id", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(country) as string;
		}
		catch
		{
			return null;
		}
	}

	private string SpokenName(object country)
	{
		string text = WindowlessCountryScanner.DisplayNameOf(country);
		Gate gate = Evaluate(country);
		if (!gate.Ok)
		{
			return text + ", unavailable, " + (gate.Reason ?? "cannot be chosen");
		}
		return text;
	}

	private Gate Evaluate(object country)
	{
		try
		{
			Gate result = ScreenGate();
			if (!result.Ok)
			{
				return result;
			}
			if (IsFixedStart() && (OurNexus() == null || !AwaitingSecondNexus()))
			{
				string text = FixedCountryId();
				if (string.IsNullOrEmpty(text))
				{
					return Gate.No("this scenario fixes where the plague starts, and the map has not named the country yet");
				}
				if (!string.Equals(IdOf(country), text, StringComparison.OrdinalIgnoreCase))
				{
					return Gate.No("this scenario starts the plague in " + (FixedCountryName() ?? "another country"));
				}
				return Gate.Yes();
			}
			if (IsOpponentsPick(country))
			{
				return Gate.No("the other player has picked it");
			}
			if (IsNexusTaken(country))
			{
				return Gate.No("another plague already starts there");
			}
			return Gate.Yes();
		}
		catch (Exception e)
		{
			PIALog.Error("WindowlessStartCountry gate", e);
			return Gate.Yes();
		}
	}

	private Gate ScreenGate()
	{
		if (OurNexus() != null && !AwaitingSecondNexus())
		{
			return Gate.No("a starting country has already been chosen");
		}
		if (IsMultiplayer())
		{
			object game = GameObj();
			if (ReflCache.ReadMember(game, "WantRandomGame") is bool random && random)
			{
				return Gate.No("one of your genes makes the game choose your country at random");
			}
			if (ReflCache.ReadMember(game, "IsAlowedToPickNexus") is bool allowed && !allowed)
			{
				return Gate.No("you have already chosen, and the other player has not finished choosing yet");
			}
		}
		return Gate.Yes();
	}

	public bool IsFixedStart()
	{
		ResolveFixedStart();
		return _isFixed;
	}

	public string FixedCountryId()
	{
		ResolveFixedStart();
		return _fixedId;
	}

	public string FixedCountryName()
	{
		ResolveFixedStart();
		return _fixedName;
	}

	public string FixedCountryLabel()
	{
		object obj = FixedCountry();
		if (obj == null)
		{
			return null;
		}
		return SpokenName(obj);
	}

	private void ResolveFixedStart()
	{
		if (_fixedResolved)
		{
			return;
		}
		_fixedResolved = true;
		_isFixed = false;
		_fixedId = null;
		_fixedName = null;
		object obj = SetupParameters();
		if (obj == null)
		{
			return;
		}
		try
		{
			object obj2 = obj.GetType().GetField("fixedStartCountry", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj);
			_isFixed = obj2 is bool && (bool)obj2;
		}
		catch
		{
		}
		if (!_isFixed)
		{
			return;
		}
		try
		{
			MonoBehaviour monoBehaviour = Screen();
			if (monoBehaviour != null)
			{
				object obj4 = monoBehaviour.GetType().GetField("mpSelectedCountry", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(monoBehaviour);
				Component component = (Component)((obj4 is Component) ? obj4 : null);
				if (component != null && component != null)
				{
					_fixedId = ReflCache.ReadMember(obj4, "countryID") as string;
				}
			}
		}
		catch
		{
		}
		if (string.IsNullOrEmpty(_fixedId))
		{
			try
			{
				string text = obj.GetType().GetField("startCountryID", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj) as string;
				if (!string.IsNullOrEmpty(text) && !string.Equals(text, "random", StringComparison.OrdinalIgnoreCase))
				{
					_fixedId = text;
				}
			}
			catch
			{
			}
		}
		object obj7 = FixedCountry();
		if (obj7 != null)
		{
			_fixedName = WindowlessCountryScanner.NameOf(obj7);
		}
	}

	private object FixedCountry()
	{
		if (string.IsNullOrEmpty(_fixedId))
		{
			return null;
		}
		try
		{
			IEnumerable enumerable = Countries();
			if (enumerable == null)
			{
				return null;
			}
			foreach (object item in enumerable)
			{
				if (item != null && string.Equals(IdOf(item), _fixedId, StringComparison.OrdinalIgnoreCase))
				{
					return item;
				}
			}
		}
		catch
		{
		}
		return null;
	}

	private static object SetupParameters()
	{
		try
		{
			object obj = GameObj();
			if (obj == null)
			{
				return null;
			}
			return obj.GetType().GetProperty("SetupParameters", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj, null) ?? obj.GetType().GetField("SetupParameters", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj);
		}
		catch
		{
			return null;
		}
	}

	private static bool IsOpponentsPick(object country)
	{
		if (!IsMultiplayer())
		{
			return false;
		}
		object views = TypeOf("CInterfaceManager")?.GetField("instance", BindingFlags.Static | BindingFlags.Public)?.GetValue(null);
		string id = IdOf(country);
		foreach (string member in new string[2] { "P2SelectedCountryView", "P2IntentSelectedCountryView" })
		{
			if (ReflCache.ReadMember(views, member) is UnityEngine.Object view && view != null && string.Equals(ReflCache.ReadMember(view, "countryID") as string, id, StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
		}
		return false;
	}

	private static bool IsNexusTaken(object country)
	{
		try
		{
			object obj = WorldObj();
			if (!(obj?.GetType().GetField("nexusCountries", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj) is IEnumerable enumerable))
			{
				return false;
			}
			foreach (object item in enumerable)
			{
				if (item == country)
				{
					return true;
				}
			}
		}
		catch
		{
		}
		return false;
	}

	private static object OurNexus()
	{
		try
		{
			return ReflCache.ReadMember(OurDisease(), "nexus");
		}
		catch
		{
			return null;
		}
	}

	private static object OurDisease()
	{
		try
		{
			object obj = LocalPlayerInfo();
			if (obj == null)
			{
				return null;
			}
			return obj.GetType().GetField("disease", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj) ?? obj.GetType().GetProperty("disease", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj, null);
		}
		catch
		{
			return null;
		}
	}

	private static bool AwaitingSecondNexus()
	{
		try
		{
			object obj = OurDisease();
			if (obj == null)
			{
				return false;
			}
			Type type = TypeOf("Disease")?.GetNestedType("ECheatType", BindingFlags.Public | BindingFlags.NonPublic);
			if (type == null || !Enum.IsDefined(type, "DOUBLE_STRAIN"))
			{
				return false;
			}
			object obj2 = Enum.Parse(type, "DOUBLE_STRAIN");
			MethodInfo method = obj.GetType().GetMethod("HasCheat", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[1] { type }, null);
			if (method == null || !Convert.ToBoolean(method.Invoke(obj, new object[1] { obj2 })))
			{
				return false;
			}
			return ReflCache.ReadMember(obj, "secondNexus") == null;
		}
		catch
		{
			return false;
		}
	}

	private void CommitCountry(object country)
	{
		if (country == null)
		{
			return;
		}
		string text = WindowlessCountryScanner.DisplayNameOf(country);
		Gate gate = Evaluate(country);
		if (!gate.Ok)
		{
			Say(text + " cannot be chosen. " + Capitalise(gate.Reason ?? "It is not available") + ".", SpeechPriority.Critical, null);
			return;
		}
		MonoBehaviour monoBehaviour = Screen();
		if (monoBehaviour == null)
		{
			Say("The country map is not ready yet.", SpeechPriority.Critical, null);
			return;
		}
		Type type = TypeOf("CountryView");
		if (type == null)
		{
			Say("Cannot find the country map data.", SpeechPriority.Critical, null);
			return;
		}
		Component component = ResolveCountryView(country, type);
		if (component == null)
		{
			Say("Cannot map " + text + " to the world map. Try clicking it with the mouse instead.", SpeechPriority.Critical, null);
			return;
		}
		Vector3 position = component.transform.position;
		// Against another player the match waits for both choices; the game then says what happens next.
		Say(IsMultiplayer() ? (text + " chosen.") : (text + (WindowlessCountryScanner.IsCureGame() ? " is your headquarters." : " selected. Starting plague.")), SpeechPriority.Critical, "country-select");
		object nexusBefore = OurNexus();
		Type type2 = monoBehaviour.GetType();
		Vector3 vector = position;
		PIALog.Info("Country commit chain for " + text + " at pos=" + vector);
		try
		{
			type2.GetMethod("AllowInteraction", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null)?.Invoke(monoBehaviour, null);
			PIALog.Info("  AllowInteraction() invoked");
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
		try
		{
			type2.GetMethod("SetContextCountry", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[1] { country.GetType() }, null)?.Invoke(monoBehaviour, new object[1] { country });
			PIALog.Info("  SetContextCountry invoked");
		}
		catch (Exception e2)
		{
			AccessibilityUtils.LogFatalError(e2);
		}
		try
		{
			type2.GetField("mpSelectedCountry", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.SetValue(monoBehaviour, component);
			PIALog.Info("  mpSelectedCountry assigned");
		}
		catch (Exception e3)
		{
			AccessibilityUtils.LogFatalError(e3);
		}
		try
		{
			MethodInfo method = type2.GetMethod("OnCountryClick", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[3]
			{
				type,
				typeof(Vector3),
				typeof(bool)
			}, null);
			if (method != null)
			{
				method.Invoke(monoBehaviour, new object[3] { component, position, true });
				PIALog.Info("  OnCountryClick invoked");
			}
		}
		catch (Exception e4)
		{
			AccessibilityUtils.LogFatalError(e4);
		}
		try
		{
			MethodInfo method2 = type2.GetMethod("CountrySelected", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[2]
			{
				type,
				typeof(Vector3)
			}, null);
			if (method2 != null)
			{
				method2.Invoke(monoBehaviour, new object[2] { component, position });
				PIALog.Info("  CountrySelected invoked");
			}
		}
		catch (Exception e5)
		{
			AccessibilityUtils.LogFatalError(e5);
		}
		if (monoBehaviour == null)
		{
			PIALog.Info("  CCountrySelect destroyed after CountrySelected — chain done");
			Verify(country, text, nexusBefore);
			return;
		}
		Verify(country, text, nexusBefore);
	}

	private void Verify(object country, string name, object nexusBefore)
	{
		AccessibilityMgr.RunAfterDelay(0.75f, delegate
		{
			VerifyNow(country, name, nexusBefore);
		});
	}

	private void VerifyNow(object country, string name, object nexusBefore)
	{
		try
		{
			// In cure mode the nexus is where the outbreak began, which the player has yet to find.
			if (IsMultiplayer() || WindowlessCountryScanner.IsCureGame())
			{
				return;
			}
			object obj = OurNexus();
			if (obj == null)
			{
				if (nexusBefore == null)
				{
					Say(name + " did not start the plague. Try again, or use the mouse.", SpeechPriority.Critical, null);
				}
			}
			else if (obj != country)
			{
				string text = IdOf(country);
				string text2 = IdOf(obj);
				if (string.IsNullOrEmpty(text) || !(text == text2))
				{
					string text3 = WindowlessCountryScanner.NameOf(obj);
					Say("The plague started in " + text3 + ", not " + name + ".", SpeechPriority.Critical, null);
				}
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private static Component ResolveCountryView(object country, Type cvType)
	{
		string text = IdOf(country);
		if (!string.IsNullOrEmpty(text))
		{
			try
			{
				Type type = TypeOf("CInterfaceManager");
				object obj = type?.GetField("instance", BindingFlags.Static | BindingFlags.Public)?.GetValue(null) ?? type?.GetProperty("instance", BindingFlags.Static | BindingFlags.Public)?.GetValue(null, null);
				if (obj != null)
				{
					object obj2 = obj.GetType().GetMethod("GetCountryView", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[1] { typeof(string) }, null)?.Invoke(obj, new object[1] { text });
					Component component = (Component)((obj2 is Component) ? obj2 : null);
					if (component != null)
					{
						return component;
					}
				}
			}
			catch (Exception e)
			{
				AccessibilityUtils.LogFatalError(e);
			}
		}
		try
		{
			UnityEngine.Object[] array = PlagueIncAccess.SceneFind.All(cvType);
			foreach (UnityEngine.Object @object in array)
			{
				Component component2 = (Component)((@object is Component) ? @object : null);
				if (component2 == null)
				{
					continue;
				}
				try
				{
					FieldInfo field = component2.GetType().GetField("country", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
					if (field != null && field.GetValue(component2) == country)
					{
						return component2;
					}
				}
				catch
				{
				}
				if (string.IsNullOrEmpty(text))
				{
					continue;
				}
				try
				{
					if (component2.GetType().GetProperty("countryID", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(component2, null) as string == text)
					{
						return component2;
					}
				}
				catch
				{
				}
			}
		}
		catch (Exception e2)
		{
			AccessibilityUtils.LogFatalError(e2);
		}
		return null;
	}

	private static bool IsMultiplayer()
	{
		try
		{
			PropertyInfo propertyInfo = TypeOf("CGameManager")?.GetProperty("IsMultiplayerGame", BindingFlags.Static | BindingFlags.Public);
			return propertyInfo != null && Convert.ToBoolean(propertyInfo.GetValue(null, null));
		}
		catch
		{
			return false;
		}
	}

	private static object GameObj()
	{
		try
		{
			object obj = TypeOf("CGameManager")?.GetField("game", BindingFlags.Static | BindingFlags.Public)?.GetValue(null);
			if (obj == null)
			{
				return null;
			}
			UnityEngine.Object @object = (UnityEngine.Object)((obj is UnityEngine.Object) ? obj : null);
			if (@object != null && @object == null)
			{
				return null;
			}
			return obj;
		}
		catch
		{
			return null;
		}
	}

	private static object LocalPlayerInfo()
	{
		try
		{
			object obj = TypeOf("CGameManager")?.GetField("localPlayerInfo", BindingFlags.Static | BindingFlags.Public)?.GetValue(null);
			if (obj != null)
			{
				return obj;
			}
		}
		catch
		{
		}
		try
		{
			object obj3 = TypeOf("CNetworkManager")?.GetField("network", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null);
			if (obj3 == null)
			{
				return null;
			}
			UnityEngine.Object @object = (UnityEngine.Object)((obj3 is UnityEngine.Object) ? obj3 : null);
			if (@object != null && @object == null)
			{
				return null;
			}
			return obj3.GetType().GetProperty("LocalPlayerInfo", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj3, null);
		}
		catch
		{
			return null;
		}
	}

	private static Type TypeOf(string name)
	{
		try
		{
			return TypeCache.Resolve(name);
		}
		catch
		{
			return null;
		}
	}

	private static string Capitalise(string s)
	{
		if (string.IsNullOrEmpty(s))
		{
			return s;
		}
		return char.ToUpperInvariant(s[0]) + s.Substring(1);
	}

	private void Say(string text, SpeechPriority priority, string coalesceKey)
	{
		try
		{
			Core?.Output(text, priority, coalesceKey, interrupt: true);
		}
		catch
		{
		}
	}
}
