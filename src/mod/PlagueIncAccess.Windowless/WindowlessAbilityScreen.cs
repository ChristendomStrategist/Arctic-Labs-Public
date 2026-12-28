using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Accessibility;
using PlagueIncAccess.Plugin.Binders;
using UnityEngine;

namespace PlagueIncAccess.Windowless;

public sealed class WindowlessAbilityScreen : WindowlessScreen
{
	private const BindingFlags BF = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

	public override string Title => "Active abilities";

	private static object Disease()
	{
		try
		{
			Type type = TypeCache.Resolve("CGameManager");
			object obj = type?.GetProperty("localPlayerInfo", BindingFlags.Static | BindingFlags.Public)?.GetValue(null, null) ?? type?.GetField("localPlayerInfo", BindingFlags.Static | BindingFlags.Public)?.GetValue(null);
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

	private static IEnumerable Abilities(object disease)
	{
		try
		{
			return disease?.GetType().GetField("activeAbilities", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(disease) as IEnumerable;
		}
		catch
		{
			return null;
		}
	}

	private static string Str(object o, string field)
	{
		try
		{
			return o?.GetType().GetField(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(o) as string;
		}
		catch
		{
			return null;
		}
	}

	private static int Int(object o, string field)
	{
		try
		{
			object obj = o?.GetType().GetField(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(o);
			return (obj != null) ? Convert.ToInt32(obj) : 0;
		}
		catch
		{
			return 0;
		}
	}

	private static string Localise(string key)
	{
		if (string.IsNullOrEmpty(key))
		{
			return null;
		}
		string text = AccessibilityMgr.LocaliseGameKey(key);
		if (!string.IsNullOrEmpty(text))
		{
			return text;
		}
		return key;
	}

	private static int Dna(object disease)
	{
		try
		{
			PropertyInfo propertyInfo = disease?.GetType().GetProperty("evoPoints", BindingFlags.Instance | BindingFlags.Public);
			return (propertyInfo != null) ? Convert.ToInt32(propertyInfo.GetValue(disease, null)) : (-1);
		}
		catch
		{
			return -1;
		}
	}

	private static int CostOf(object disease, object ability, object abilityType)
	{
		try
		{
			MethodInfo[] methods = disease.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			foreach (MethodInfo methodInfo in methods)
			{
				if (!(methodInfo.Name != "GetActiveAbilityCost") && methodInfo.GetParameters().Length == 2)
				{
					return Convert.ToInt32(methodInfo.Invoke(disease, new object[2] { ability, abilityType }));
				}
			}
		}
		catch
		{
		}
		return Int(ability, "aaCost");
	}

	protected override void BuildRows(List<ModelRow> rows)
	{
		object obj = Disease();
		if (obj == null)
		{
			return;
		}
		IEnumerable enumerable = Abilities(obj);
		if (enumerable == null)
		{
			return;
		}
		int num = Dna(obj);
		foreach (object item in enumerable)
		{
			if (item == null)
			{
				continue;
			}
			object captured = item;
			string name = Localise(Str(item, "aaTitle")) ?? "Ability";
			object abilityType = AbilityTypeOf(item);
			int cost = CostOf(obj, item, abilityType);
			StringBuilder stringBuilder = new StringBuilder();
			stringBuilder.Append(name);
			if (cost > 0)
			{
				stringBuilder.Append(", ");
				stringBuilder.Append(cost);
				stringBuilder.Append(" DNA");
			}
			if (Int(item, "aaLimited") != 0)
			{
				int num2 = Int(item, "aaLimitedUsesAvailable");
				int num3 = Int(item, "aaLimitedMaxCount");
				stringBuilder.Append(", ");
				stringBuilder.Append(num2);
				if (num3 > 0)
				{
					stringBuilder.Append(" of ");
					stringBuilder.Append(num3);
				}
				stringBuilder.Append((num2 == 1) ? " use left" : " uses left");
				if (num2 <= 0)
				{
					stringBuilder.Append(", none remaining");
				}
			}
			if (cost > 0 && num >= 0 && num < cost)
			{
				stringBuilder.Append(", cannot afford");
			}
			string value = Str(item, "aaKeyPc");
			if (!string.IsNullOrEmpty(value))
			{
				stringBuilder.Append(", key ");
				stringBuilder.Append(value);
			}
			rows.Add(new ModelRow
			{
				Label = stringBuilder.ToString(),
				Tag = captured,
				Detail = delegate
				{
					object obj2 = Disease();
					List<string> list = new List<string> { name };
					int num4 = ((obj2 != null) ? CostOf(obj2, captured, AbilityTypeOf(captured)) : cost);
					if (num4 > 0)
					{
						list.Add(num4 + " DNA");
					}
					string text = Localise(Str(captured, "aaDescription"));
					if (!string.IsNullOrEmpty(text))
					{
						list.Add(text);
					}
					return string.Join(". ", list.ToArray());
				},
				Commit = delegate
				{
					Fire(captured, name);
				}
			});
		}
	}

	private static object AbilityTypeOf(object ability)
	{
		try
		{
			if (SlotOf(ability, out var button) < 0 || button == null)
			{
				return null;
			}
			return button.GetType().GetField("abilityType", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(button);
		}
		catch
		{
			return null;
		}
	}

	private static int SlotOf(object ability, out object button)
	{
		button = null;
		try
		{
			Type type = TypeCache.Resolve("CHUDScreen");
			if (type == null)
			{
				return -1;
			}
			UnityEngine.Object @object = PlagueIncAccess.SceneFind.First(type);
			if (@object == null)
			{
				return -1;
			}
			object obj = null;
			FieldInfo[] fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			foreach (FieldInfo fieldInfo in fields)
			{
				if (fieldInfo.FieldType != null && fieldInfo.FieldType.Name == "CHUDAbilitySubScreen")
				{
					obj = fieldInfo.GetValue(@object);
					if (obj != null)
					{
						break;
					}
				}
			}
			if (obj == null)
			{
				return -1;
			}
			if (!(obj.GetType().GetField("abilityButtons", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj) is IList list))
			{
				return -1;
			}
			for (int j = 0; j < list.Count; j++)
			{
				object obj2 = list[j];
				if (obj2 != null && obj2.GetType().GetField("ability", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj2) == ability)
				{
					button = obj2;
					return j;
				}
			}
		}
		catch
		{
		}
		return -1;
	}

	private void Fire(object ability, string name)
	{
		object button;
		int num = SlotOf(ability, out button);
		if (num < 0)
		{
			Say(name + " is not ready yet. Wait for the ability bar to appear.", interrupt: true);
			return;
		}
		try
		{
			AccessibilityMgr.FireAbility(num);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			Say(name + " failed to fire.", interrupt: true);
		}
	}
}
