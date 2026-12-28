using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Accessibility;
using PlagueIncAccess.Plugin.Binders;
using UnityEngine;

namespace PlagueIncAccess.Windowless;

public sealed class WindowlessGameModeScreen : WindowlessScreen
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

	private sealed class ModeDescriptor
	{
		public string EnumName;

		public string FallbackName;

		public string DescKey;

		public string FallbackDesc;

		public Func<Gate> Available;

		public Func<string> Note;

		public bool CreatesGameInline;

		public object Boxed;

		public bool BoxedResolved;
	}

	private const BindingFlags BF = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

	private const BindingFlags SF = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

	private readonly List<ModeDescriptor> _modes = new List<ModeDescriptor>();

	private MonoBehaviour _sub;

	public override string Title => "Game mode";

	public WindowlessGameModeScreen()
	{
		_modes.Add(new ModeDescriptor
		{
			EnumName = "Classic",
			FallbackName = "Classic",
			DescKey = "FE_Game_Mode_Classic_Text",
			FallbackDesc = "The standard game. Evolve a plague and wipe out humanity before a cure is finished.",
			Available = Gate.Yes,
			CreatesGameInline = true
		});
		_modes.Add(new ModeDescriptor
		{
			EnumName = "SpeedRun",
			FallbackName = "Speed run",
			DescKey = "FE_Game_Mode_Speed_Run_Text",
			FallbackDesc = "Classic rules against the clock. How fast you finish is what counts.",
			Available = Gate.Yes,
			CreatesGameInline = false
		});
		_modes.Add(new ModeDescriptor
		{
			EnumName = "Cure",
			FallbackName = "The Cure",
			DescKey = null,
			FallbackDesc = "You play the other side. Run the world's health response and finish a cure before the plague wins.",
			Available = CureGate,
			CreatesGameInline = true
		});
		_modes.Add(new ModeDescriptor
		{
			EnumName = "Outbreak",
			FallbackName = "Outbreak",
			DescKey = null,
			FallbackDesc = "Mission based games. Contain an outbreak against a set objective, choosing a loadout before you start.",
			Available = Gate.Yes,
			CreatesGameInline = true
		});
		_modes.Add(new ModeDescriptor
		{
			EnumName = "Official",
			FallbackName = "Official scenarios",
			DescKey = "FE_Game_Mode_Official_Scenarios_Text",
			FallbackDesc = "Hand made scenarios from the developers, each with its own rules and setting.",
			Available = Gate.Yes,
			Note = OfficialScenarioNote,
			CreatesGameInline = false
		});
		_modes.Add(new ModeDescriptor
		{
			EnumName = "Custom",
			FallbackName = "Custom scenarios",
			DescKey = "FE_Game_Mode_Custom_Scenarios_Text",
			FallbackDesc = "Scenarios made by other players, browsed and subscribed through the Steam Workshop.",
			Available = Gate.Yes,
			CreatesGameInline = false
		});
	}

	public void UseSubScreen(MonoBehaviour sub)
	{
		if (Alive(sub))
		{
			_sub = sub;
		}
	}

	private object SubScreen()
	{
		if (Alive(_sub))
		{
			return _sub;
		}
		try
		{
			Type type = TypeCache.Resolve("CMainNewSubScreen");
			if (type == null)
			{
				return null;
			}
			UnityEngine.Object @object = PlagueIncAccess.SceneFind.First(type);
			return (@object == null) ? null : @object;
		}
		catch
		{
			return null;
		}
	}

	private bool CureTheWorld()
	{
		try
		{
			object obj = SubScreen();
			if (obj == null)
			{
				return false;
			}
			object obj2 = obj.GetType().GetField("cureTheWorld", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj);
			return obj2 is bool && (bool)obj2;
		}
		catch
		{
			return false;
		}
	}

	protected override void BuildRows(List<ModelRow> rows)
	{
		foreach (ModeDescriptor mode in _modes)
		{
			ModeDescriptor m = mode;
			if (BoxedType(m) != null)
			{
				rows.Add(new ModelRow
				{
					Label = SpokenName(m),
					Tag = m,
					Detail = () => Describe(m),
					Commit = delegate
					{
						CommitMode(m);
					}
				});
			}
		}
	}

	public void RefreshFromGame()
	{
		Refresh();
		SyncCursorFromGame();
	}

	private void SyncCursorFromGame()
	{
		if (!TryReadGameType(out var value))
		{
			return;
		}
		for (int i = 0; i < base.Rows.Count; i++)
		{
			if (base.Rows[i].Tag is ModeDescriptor m && TryValueOf(m, out var value2) && value2 == value)
			{
				MoveTo(i);
				return;
			}
		}
		string text = (CureTheWorld() ? "Cure" : "Classic");
		for (int j = 0; j < base.Rows.Count; j++)
		{
			if (base.Rows[j].Tag is ModeDescriptor modeDescriptor && modeDescriptor.EnumName == text)
			{
				MoveTo(j);
				break;
			}
		}
	}

	public string Header()
	{
		int count = base.Count;
		if (count == 0)
		{
			return "Game mode. No modes available.";
		}
		return "Game mode. " + count + " modes. Left and right arrows change the mode, Enter starts it, Space reads the details.";
	}

	public new string Current()
	{
		ModelRow current = base.Current;
		ModeDescriptor modeDescriptor = ((current == null) ? null : (current.Tag as ModeDescriptor));
		if (modeDescriptor != null)
		{
			return SpokenName(modeDescriptor);
		}
		if (current != null)
		{
			return current.Label;
		}
		return "no modes";
	}

	public string Slide(int direction)
	{
		if (direction == 0)
		{
			return null;
		}
		if (!Move((direction > 0) ? 1 : (-1)))
		{
			return null;
		}
		ModelRow current = base.Current;
		ModeDescriptor modeDescriptor = ((current == null) ? null : (current.Tag as ModeDescriptor));
		if (modeDescriptor == null)
		{
			return null;
		}
		string value = SelectInGame(modeDescriptor);
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append(SpokenName(modeDescriptor));
		string value2 = DescriptionOf(modeDescriptor);
		if (!string.IsNullOrEmpty(value2))
		{
			stringBuilder.Append(". ");
			stringBuilder.Append(value2);
		}
		if (!string.IsNullOrEmpty(value))
		{
			stringBuilder.Append(". ");
			stringBuilder.Append(value);
		}
		return stringBuilder.ToString();
	}

	public string Detail()
	{
		ModelRow current = base.Current;
		ModeDescriptor modeDescriptor = ((current == null) ? null : (current.Tag as ModeDescriptor));
		if (modeDescriptor != null)
		{
			return Describe(modeDescriptor);
		}
		return null;
	}

	public void Commit()
	{
		Activate();
	}

	private static string SpokenName(ModeDescriptor m)
	{
		string text = NameOf(m);
		Gate gate = Evaluate(m);
		if (!gate.Ok)
		{
			return text + ", unavailable, " + (gate.Reason ?? "not available right now");
		}
		return text;
	}

	private static string Describe(ModeDescriptor m)
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append(NameOf(m)).Append(". ");
		Gate gate = Evaluate(m);
		if (!gate.Ok)
		{
			stringBuilder.Append("Unavailable: ").Append(gate.Reason ?? "not available right now").Append(". ");
			if (m.EnumName == "Cure")
			{
				stringBuilder.Append("Enter opens the store page for The Cure. ");
			}
		}
		string value = DescriptionOf(m);
		if (!string.IsNullOrEmpty(value))
		{
			stringBuilder.Append(value);
		}
		if (m.Note != null)
		{
			string value2 = null;
			try
			{
				value2 = m.Note();
			}
			catch
			{
			}
			if (!string.IsNullOrEmpty(value2))
			{
				stringBuilder.Append(' ');
				stringBuilder.Append(value2);
			}
		}
		return stringBuilder.ToString();
	}

	private static string NameOf(ModeDescriptor m)
	{
		return Localise(NameKeyFromGame(m), m.FallbackName);
	}

	private static string DescriptionOf(ModeDescriptor m)
	{
		if (string.IsNullOrEmpty(m.DescKey))
		{
			return m.FallbackDesc;
		}
		return Localise(m.DescKey, m.FallbackDesc);
	}

	private static string NameKeyFromGame(ModeDescriptor m)
	{
		try
		{
			object obj = BoxedType(m);
			if (obj == null)
			{
				return null;
			}
			if (TypeOf("CGameManager")?.GetField("GameTypeNames", BindingFlags.Static | BindingFlags.Public)?.GetValue(null) is IDictionary dictionary && dictionary.Contains(obj))
			{
				string text = dictionary[obj] as string;
				if (!string.IsNullOrEmpty(text))
				{
					return text;
				}
			}
		}
		catch
		{
		}
		return null;
	}

	private static string Localise(string key, string fallback)
	{
		if (string.IsNullOrEmpty(key))
		{
			return fallback;
		}
		string text = null;
		try
		{
			text = AccessibilityMgr.LocaliseGameKey(key);
		}
		catch
		{
		}
		if (string.IsNullOrEmpty(text))
		{
			return fallback;
		}
		if (text.IndexOf(' ') < 0 && text.IndexOf('_') >= 0)
		{
			return fallback;
		}
		return text;
	}

	private static Gate Evaluate(ModeDescriptor m)
	{
		if (m.Available == null)
		{
			return Gate.Yes();
		}
		try
		{
			return m.Available();
		}
		catch (Exception e)
		{
			PIALog.Error("WindowlessGameMode gate " + m.EnumName, e);
			return Gate.Yes();
		}
	}

	private static Gate CureGate()
	{
		try
		{
			MethodInfo methodInfo = GameType("Main")?.GetMethod("HasCureDLC", BindingFlags.Static | BindingFlags.Public, null, Type.EmptyTypes, null);
			if (methodInfo == null)
			{
				return Gate.Yes();
			}
			return Convert.ToBoolean(methodInfo.Invoke(null, null)) ? Gate.Yes() : Gate.No("requires The Cure expansion");
		}
		catch
		{
			return Gate.No("ownership of The Cure expansion could not be checked");
		}
	}

	private static string OfficialScenarioNote()
	{
		try
		{
			if (!(TypeOf("CGameManager")?.GetProperty("OfficialScenarios", BindingFlags.Static | BindingFlags.Public)?.GetValue(null, null) is ICollection { Count: var count } collection))
			{
				return null;
			}
			return count + ((collection.Count == 1) ? " scenario loaded." : " scenarios loaded.");
		}
		catch
		{
			return null;
		}
	}

	private string SelectInGame(ModeDescriptor m)
	{
		object obj = SubScreen();
		if (obj == null)
		{
			return "the new game screen is not ready yet";
		}
		object obj2 = BoxedType(m);
		if (obj2 == null)
		{
			return "this build does not have that mode";
		}
		try
		{
			Type type = GameTypeEnum();
			MethodInfo methodInfo = ((type == null) ? obj.GetType().GetMethod("SetGameType", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) : obj.GetType().GetMethod("SetGameType", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[1] { type }, null));
			if (methodInfo == null)
			{
				return "the game will not let us change mode";
			}
			methodInfo.Invoke(obj, new object[1] { obj2 });
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			return "the game refused that mode";
		}
		if (!TryReadGameType(out var value) || !TryValueOf(m, out var value2))
		{
			return null;
		}
		if (value != value2)
		{
			return "the game did not accept that mode";
		}
		return null;
	}

	private void CommitMode(ModeDescriptor m)
	{
		Gate gate = Evaluate(m);
		string text = NameOf(m);
		bool flag = !gate.Ok && m.EnumName == "Cure" && HasCureMethod();
		if (!gate.Ok && !flag)
		{
			Say(text + " is unavailable. " + (gate.Reason ?? "It cannot be started right now") + ".", interrupt: true);
			return;
		}
		object obj = SubScreen();
		if (obj == null)
		{
			Say("The new game screen is not ready yet.", interrupt: true);
			return;
		}
		string text2 = SelectInGame(m);
		if (text2 != null)
		{
			Say(text + " could not be selected: " + text2 + ".", interrupt: true);
			return;
		}
		if (flag)
		{
			Say("You do not own The Cure. Opening the store page.", interrupt: true);
		}
		else
		{
			Say("Starting " + text + ".", interrupt: true);
		}
		bool flag2 = GameExists();
		try
		{
			MethodInfo method = obj.GetType().GetMethod("Forward", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
			if (method == null)
			{
				Say(text + " could not be started.", interrupt: true);
				return;
			}
			method.Invoke(obj, null);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			Say(text + " failed to start.", interrupt: true);
			return;
		}
		if (!flag && m.CreatesGameInline && !flag2 && !GameExists())
		{
			Say(text + " did not start.", interrupt: true);
		}
	}

	public void StartTutorial()
	{
		object obj = SubScreen();
		if (obj == null)
		{
			Say("The new game screen is not ready yet.", interrupt: true);
			return;
		}
		object obj2 = BoxedNamed("Tutorial");
		if (obj2 == null)
		{
			Say("This build does not have a tutorial.", interrupt: true);
			return;
		}
		Say("Starting the tutorial.", interrupt: true);
		try
		{
			Type type = GameTypeEnum();
			MethodInfo methodInfo = ((type == null) ? obj.GetType().GetMethod("SetGameType", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) : obj.GetType().GetMethod("SetGameType", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[1] { type }, null));
			if (methodInfo == null)
			{
				Say("The tutorial could not be started.", interrupt: true);
				return;
			}
			methodInfo.Invoke(obj, new object[1] { obj2 });
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			Say("The tutorial failed to start.", interrupt: true);
			return;
		}
		PIALog.Info("StartTutorial: after SetGameType gameType=" + (CurrentGameTypeName() ?? "null") + " tutorialGameLoaded=" + TutorialGameLoaded());
		if (!TutorialGameLoaded())
		{
			try
			{
				obj.GetType().GetMethod("Forward", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null)?.Invoke(obj, null);
				PIALog.Info("StartTutorial: forwarded explicitly, tutorialGameLoaded=" + TutorialGameLoaded());
			}
			catch (Exception e2)
			{
				AccessibilityUtils.LogFatalError(e2);
			}
		}
		AnnounceTutorialOutcome();
	}

	private static bool TutorialGameLoaded()
	{
		try
		{
			object obj = GameObj();
			if (obj == null)
			{
				return false;
			}
			object obj2 = ReflCache.ReadMember(obj, "SetupParameters") ?? ReflCache.ReadMember(obj, "setupParameters");
			if (obj2 == null)
			{
				return false;
			}
			string text = ReflCache.ReadMember(obj2, "defaultDiseaseType")?.ToString();
			object obj3 = ReflCache.ReadMember(obj2, "lockDiseaseType");
			return obj3 is bool && (bool)obj3 && (text == "TUTORIAL" || text == "CURETUTORIAL");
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
			return Alive(obj) ? obj : null;
		}
		catch
		{
			return null;
		}
	}

	private void AnnounceTutorialOutcome()
	{
		AccessibilityMgr.RunAfterDelay(0.6f, delegate
		{
			try
			{
				string text = CurrentGameTypeName();
				bool flag = TutorialGameLoaded();
				PIALog.Info("Tutorial outcome: gameType=" + (text ?? "null") + " gameExists=" + GameExists() + " tutorialGameLoaded=" + flag);
				if (flag)
				{
					Say("Tutorial started. Name your disease and continue; the tutorial then plays Bacteria on Casual and asks you to start in China. The disease, the genes and the difficulty are chosen for you, so those setup steps are skipped.", interrupt: true);
				}
				else if (GameExists())
				{
					Say("The tutorial did not start. The game opened a normal " + (ModeNameFor(text) ?? "game") + " setup instead. Go back and try again, or use the mouse.", interrupt: true);
				}
				else
				{
					Say("The tutorial did not start.", interrupt: true);
				}
			}
			catch (Exception e)
			{
				AccessibilityUtils.LogFatalError(e);
			}
		});
	}

	private static string CurrentGameTypeName()
	{
		try
		{
			return GameTypeField()?.GetValue(null)?.ToString();
		}
		catch
		{
			return null;
		}
	}

	private string ModeNameFor(string enumName)
	{
		if (string.IsNullOrEmpty(enumName))
		{
			return null;
		}
		foreach (ModeDescriptor mode in _modes)
		{
			if (mode.EnumName == enumName)
			{
				return NameOf(mode);
			}
		}
		if (!(enumName == "Tutorial"))
		{
			if (enumName == "CureTutorial")
			{
				return "the Cure tutorial";
			}
			return enumName;
		}
		return "the tutorial";
	}

	private static object BoxedNamed(string memberName)
	{
		try
		{
			Type type = GameTypeEnum();
			if (type == null)
			{
				return null;
			}
			string[] names = Enum.GetNames(type);
			foreach (string text in names)
			{
				if (string.Equals(text, memberName, StringComparison.Ordinal))
				{
					return Enum.Parse(type, text);
				}
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
		return null;
	}

	private static bool HasCureMethod()
	{
		try
		{
			return GameType("Main")?.GetMethod("HasCureDLC", BindingFlags.Static | BindingFlags.Public, null, Type.EmptyTypes, null) != null;
		}
		catch
		{
			return false;
		}
	}

	private static bool GameExists()
	{
		try
		{
			return Alive(TypeOf("CGameManager")?.GetField("game", BindingFlags.Static | BindingFlags.Public)?.GetValue(null));
		}
		catch
		{
			return false;
		}
	}

	private static FieldInfo GameTypeField()
	{
		try
		{
			return TypeOf("CGameManager")?.GetField("gameType", BindingFlags.Static | BindingFlags.Public);
		}
		catch
		{
			return null;
		}
	}

	private static Type GameTypeEnum()
	{
		FieldInfo fieldInfo = GameTypeField();
		if (!(fieldInfo == null))
		{
			return fieldInfo.FieldType;
		}
		return null;
	}

	private static bool TryReadGameType(out int value)
	{
		value = -1;
		try
		{
			FieldInfo fieldInfo = GameTypeField();
			if (fieldInfo == null)
			{
				return false;
			}
			object value2 = fieldInfo.GetValue(null);
			if (value2 == null)
			{
				return false;
			}
			value = Convert.ToInt32(value2);
			return true;
		}
		catch
		{
			return false;
		}
	}

	private static object BoxedType(ModeDescriptor m)
	{
		if (m.BoxedResolved)
		{
			return m.Boxed;
		}
		m.BoxedResolved = true;
		try
		{
			Type type = GameTypeEnum();
			if (type != null && type.IsEnum && Enum.IsDefined(type, m.EnumName))
			{
				m.Boxed = Enum.Parse(type, m.EnumName);
			}
		}
		catch
		{
			m.Boxed = null;
		}
		return m.Boxed;
	}

	private static bool TryValueOf(ModeDescriptor m, out int value)
	{
		value = -1;
		object obj = BoxedType(m);
		if (obj == null)
		{
			return false;
		}
		try
		{
			value = Convert.ToInt32(obj);
			return true;
		}
		catch
		{
			return false;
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

	private static Type GameType(string name)
	{
		try
		{
			return (TypeOf("CMainNewSubScreen") ?? TypeOf("CGameManager"))?.Assembly.GetType(name, throwOnError: false);
		}
		catch
		{
			return null;
		}
	}

	private static bool Alive(object o)
	{
		if (o == null)
		{
			return false;
		}
		UnityEngine.Object @object = (UnityEngine.Object)((o is UnityEngine.Object) ? o : null);
		if (@object != null)
		{
			return @object != null;
		}
		return true;
	}
}
