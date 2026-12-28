using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Accessibility;
using PlagueIncAccess.Plugin.Binders;

namespace PlagueIncAccess.Windowless;

public sealed class WindowlessCheatScreen : WindowlessScreen
{
	private const BindingFlags BF = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

	private const BindingFlags SF = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

	private readonly Dictionary<string, object> _tags = new Dictionary<string, object>(StringComparer.Ordinal);

	private static readonly object AcceptTag = new object();

	private static readonly object WarningTag = new object();

	private static readonly object EmptyTag = new object();

	public object Overlay { get; set; }

	public override string Title => "Cheats";

	private object TagFor(string name)
	{
		if (!_tags.TryGetValue(name, out var value))
		{
			value = new object();
			_tags[name] = value;
		}
		return value;
	}

	protected override void BuildRows(List<ModelRow> rows)
	{
		object overlay = Overlay;
		if (overlay == null)
		{
			return;
		}
		IList list = Get(overlay, "toggles") as IList;
		IList list2 = Get(overlay, "selectedCheats") as IList;
		if (list == null || list.Count == 0)
		{
			rows.Add(new ModelRow
			{
				Label = "No cheats available",
				Tag = EmptyTag,
				Detail = () => "This build of the game lists no cheats on this screen."
			});
			return;
		}
		int num = list2?.Count ?? 0;
		if (num > 0)
		{
			rows.Add(new ModelRow
			{
				Label = num + ((num == 1) ? " cheat is on" : " cheats are on") + ". " + CheatsActiveWarning(),
				Group = "Warning",
				Tag = WarningTag,
				Detail = () => CheatsActiveWarning() + " Turn every cheat off to play for a score again."
			});
		}
		foreach (object item in list)
		{
			if (item == null)
			{
				continue;
			}
			object obj = Get(item, "cheatType");
			if (obj == null)
			{
				continue;
			}
			string text = obj.ToString();
			if (!string.Equals(text, "NONE", StringComparison.Ordinal))
			{
				bool flag = Flag(item, "isLocked");
				bool flag2 = list2 != null && Contains(list2, obj);
				string text2 = PrettyName(text);
				object capturedCheat = obj;
				object capturedLink = item;
				bool capturedLocked = flag;
				string capturedName = text2;
				rows.Add(new ModelRow
				{
					Label = text2 + ", " + (flag ? "locked" : (flag2 ? "on" : "off")),
					Group = (flag ? "Locked" : "Cheats"),
					Tag = TagFor(text),
					Detail = () => Describe(capturedCheat, capturedName, capturedLocked),
					Commit = delegate
					{
						Toggle(capturedLink, capturedCheat, capturedName, capturedLocked);
					}
				});
			}
		}
		rows.Add(new ModelRow
		{
			Label = ((num > 0) ? ("Accept and close, " + num + ((num == 1) ? " cheat on" : " cheats on")) : "Accept and close, no cheats"),
			Group = "Actions",
			Tag = AcceptTag,
			Detail = () => "Saves this selection to the game setup and closes the cheats panel, returning you to the difficulty screen.",
			Commit = Accept
		});
	}

	private static string Describe(object cheat, string name, bool locked)
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append(name).Append(". ");
		string value = AuthoredDescription(cheat);
		if (!string.IsNullOrEmpty(value))
		{
			stringBuilder.Append(value).Append(". ");
		}
		else
		{
			stringBuilder.Append("The game ships no description for this cheat. ");
		}
		if (locked)
		{
			stringBuilder.Append("Locked. ");
			int num = CheatCompletion(cheat);
			if (num > 0)
			{
				stringBuilder.Append("Progress towards unlocking it: ").Append(num).Append(". ");
			}
			stringBuilder.Append("Cheats unlock by completing the game; this one is not available yet, so Enter will not turn it on.");
		}
		else
		{
			stringBuilder.Append("Press Enter to turn it on or off. ").Append(CheatsActiveWarning());
		}
		return stringBuilder.ToString();
	}

	private static string AuthoredDescription(object cheat)
	{
		try
		{
			if (!(TypeCache.Resolve("CGameManager")?.GetField("CheatDescriptions", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null) is IDictionary dictionary) || !dictionary.Contains(cheat))
			{
				return null;
			}
			return dictionary[cheat] as string;
		}
		catch
		{
			return null;
		}
	}

	private static string CheatsActiveWarning()
	{
		try
		{
			string text = AccessibilityMgr.LocaliseGameKey("IG_Cheats_Warning_Text");
			if (!string.IsNullOrEmpty(text) && !string.Equals(text, "IG_Cheats_Warning_Text", StringComparison.Ordinal))
			{
				return text;
			}
		}
		catch
		{
		}
		return "Cheats active: you will not get a score or earn XP.";
	}

	private static int CheatCompletion(object cheat)
	{
		try
		{
			object obj = StaticValue("CGameManager", "localPlayerInfo");
			if (obj == null)
			{
				return 0;
			}
			MethodInfo[] methods = obj.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			foreach (MethodInfo methodInfo in methods)
			{
				if (!(methodInfo.Name != "GetCheatCompletion"))
				{
					ParameterInfo[] parameters = methodInfo.GetParameters();
					if (parameters.Length == 1 && parameters[0].ParameterType.IsInstanceOfType(cheat))
					{
						object obj2 = methodInfo.Invoke(obj, new object[1] { cheat });
						return (obj2 != null) ? Convert.ToInt32(obj2) : 0;
					}
				}
			}
		}
		catch
		{
		}
		return 0;
	}

	private static string PrettyName(string raw)
	{
		if (string.IsNullOrEmpty(raw))
		{
			return "Cheat";
		}
		string[] array = raw.Split('_');
		for (int i = 0; i < array.Length; i++)
		{
			if (array[i].Length != 0)
			{
				array[i] = char.ToUpperInvariant(array[i][0]) + array[i].Substring(1).ToLowerInvariant();
			}
		}
		return string.Join(" ", array);
	}

	private void Toggle(object link, object cheat, string name, bool locked)
	{
		try
		{
			object overlay = Overlay;
			if (overlay == null)
			{
				return;
			}
			if (locked)
			{
				int num = CheatCompletion(cheat);
				Say(name + " is locked and cannot be turned on." + ((num > 0) ? (" Progress towards unlocking it: " + num + ".") : ""), interrupt: true);
				return;
			}
			if (!(Get(overlay, "selectedCheats") is IList list))
			{
				Say("The cheat list could not be reached.", interrupt: true);
				return;
			}
			bool flag = !Contains(list, cheat);
			if (flag)
			{
				list.Add(cheat);
			}
			else
			{
				RemoveAll(list, cheat);
			}
			SetToggle(link, flag);
			Notify(overlay, list);
			bool flag2 = Contains(list, cheat);
			if (flag2 == flag)
			{
				Say(name + " " + (flag2 ? "on" : "off") + ".", interrupt: true);
			}
			else
			{
				Say(name + " could not be changed. It is still " + (flag2 ? "on" : "off") + ".", interrupt: true);
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			Say("Changing that cheat failed.", interrupt: true);
		}
	}

	private void Accept()
	{
		try
		{
			object overlay = Overlay;
			if (overlay != null)
			{
				MethodInfo method = overlay.GetType().GetMethod("SaveSettings", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
				if (method == null)
				{
					Say("The accept button could not be reached.", interrupt: true);
					return;
				}
				int num = ((Get(overlay, "selectedCheats") is IList list) ? list.Count : 0);
				method.Invoke(overlay, null);
				Say((num > 0) ? ("Cheats saved, " + num + ((num == 1) ? " cheat on." : " cheats on.")) : "Closed with no cheats on.", interrupt: true);
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			Say("Saving the cheat selection failed.", interrupt: true);
		}
	}

	private static void Notify(object ov, IList selected)
	{
		try
		{
			if (Get(ov, "cheatSelected") is Delegate @delegate)
			{
				object obj = selected.GetType().GetMethod("ToArray", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null)?.Invoke(selected, null);
				if (obj != null)
				{
					@delegate.DynamicInvoke(obj);
				}
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private static void SetToggle(object link, bool value)
	{
		try
		{
			object obj = Get(link, "toggle");
			if (obj != null)
			{
				PropertyInfo property = obj.GetType().GetProperty("value", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				if (property != null && property.CanWrite)
				{
					property.SetValue(obj, value, null);
				}
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private static bool Contains(IList list, object item)
	{
		try
		{
			return list.Contains(item);
		}
		catch
		{
			return false;
		}
	}

	private static void RemoveAll(IList list, object item)
	{
		try
		{
			for (int num = list.Count - 1; num >= 0; num--)
			{
				object obj = list[num];
				if (obj != null && obj.Equals(item))
				{
					list.RemoveAt(num);
				}
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private static object Get(object o, string member)
	{
		if (o == null)
		{
			return null;
		}
		try
		{
			Type type = o.GetType();
			FieldInfo field = type.GetField(member, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (field != null)
			{
				return field.GetValue(o);
			}
			PropertyInfo property = type.GetProperty(member, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			return (property != null && property.CanRead) ? property.GetValue(o, null) : null;
		}
		catch
		{
			return null;
		}
	}

	private static bool Flag(object o, string member)
	{
		try
		{
			object obj = Get(o, member);
			bool flag = false;
			int num;
			if (obj is bool)
			{
				flag = (bool)obj;
				num = 1;
			}
			else
			{
				num = 0;
			}
			return (byte)(num & (flag ? 1 : 0)) != 0;
		}
		catch
		{
			return false;
		}
	}

	private static object StaticValue(string typeName, string member)
	{
		try
		{
			Type type = TypeCache.Resolve(typeName);
			if (type == null)
			{
				return null;
			}
			return type.GetField(member, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null) ?? type.GetProperty(member, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null, null);
		}
		catch
		{
			return null;
		}
	}
}
