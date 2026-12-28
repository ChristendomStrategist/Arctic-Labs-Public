using System;
using System.Collections;
using System.Reflection;
using PlagueIncAccess.Plugin.Binders;

namespace PlagueIncAccess.Plugin;

public static class MpInfo
{
	private const BindingFlags Stat = BindingFlags.Static | BindingFlags.Public;

	public static bool IsMultiplayer => StaticFlag("IsMultiplayerGame");

	public static bool IsVersus => StaticFlag("IsVersusMPGame");

	public static bool IsCoop => StaticFlag("IsCoopMPGame");

	public static string OtherWord
	{
		get
		{
			if (!IsCoop)
			{
				return "opponent";
			}
			return "ally";
		}
	}

	public static object Game()
	{
		try
		{
			return TypeCache.Resolve("CGameManager")?.GetField("game", BindingFlags.Static | BindingFlags.Public)?.GetValue(null);
		}
		catch
		{
			return null;
		}
	}

	public static object MyDisease()
	{
		try
		{
			object obj = ReflCache.ReadMember(TypeCache.Resolve("CGameManager")?.GetField("localPlayerInfo", BindingFlags.Static | BindingFlags.Public)?.GetValue(null), "disease");
			if (obj != null)
			{
				return obj;
			}
		}
		catch
		{
		}
		object obj3 = CallNoArg(Game(), "GetMyDisease");
		if (obj3 != null)
		{
			return obj3;
		}
		return FirstWorldDisease(null);
	}

	public static object TheirDisease()
	{
		object obj = CallNoArg(Game(), "GetTheirDisease");
		if (obj != null)
		{
			return obj;
		}
		if (!IsMultiplayer)
		{
			return null;
		}
		return FirstWorldDisease(MyDisease());
	}

	public static string DiseaseName(object disease)
	{
		try
		{
			string text = ReflCache.ReadMember(disease, "name") as string;
			if (!string.IsNullOrEmpty(text))
			{
				return text;
			}
		}
		catch
		{
		}
		return null;
	}

	public static bool IsLocalPlayer(object playerInfo)
	{
		if (playerInfo == null)
		{
			return false;
		}
		try
		{
			object obj = ReflCache.ReadMember(playerInfo, "disease");
			return obj != null && obj == MyDisease();
		}
		catch
		{
			return false;
		}
	}

	public static string ActorName(object playerInfo)
	{
		if (IsLocalPlayer(playerInfo))
		{
			return "You";
		}
		try
		{
			string text = ReflCache.ReadMember(playerInfo, "name") as string;
			if (!string.IsNullOrEmpty(text))
			{
				return text;
			}
		}
		catch
		{
		}
		return Capitalise(OtherWord);
	}

	// The other player goes by their own name; the computer only has its plague's.
	public static string ActorForDisease(object disease)
	{
		if (disease != null && disease == MyDisease())
		{
			return "You";
		}
		try
		{
			if (!(GameRef.Static("CGameManager", "IsAIGame") is bool ai && ai) && ReflCache.ReadMember(GameRef.Static("CNetworkManager", "network"), "PlayerInfos") is IEnumerable players)
			{
				foreach (object player in players)
				{
					if (disease != null && DiseaseOf(player) == disease && ReflCache.ReadMember(player, "name") is string name && name.Length > 0)
					{
						return name;
					}
				}
			}
		}
		catch
		{
		}
		return DiseaseName(disease) ?? Capitalise(OtherWord);
	}

	public static object DiseaseOf(object playerInfo)
	{
		try
		{
			return ReflCache.ReadMember(playerInfo, "disease");
		}
		catch
		{
			return null;
		}
	}

	public static object CallNoArg(object target, string method)
	{
		try
		{
			if (target == null)
			{
				return null;
			}
			return ReflCache.Method(target.GetType(), method, 0)?.Invoke(target, null);
		}
		catch
		{
			return null;
		}
	}

	public static float Ratio(object o, string member)
	{
		try
		{
			object obj = ReflCache.ReadMember(o, member);
			return (obj == null) ? 0f : Convert.ToSingle(obj);
		}
		catch
		{
			return 0f;
		}
	}

	public static long Count(object o, string member)
	{
		try
		{
			object obj = ReflCache.ReadMember(o, member);
			return (obj == null) ? 0 : Convert.ToInt64(obj);
		}
		catch
		{
			return 0L;
		}
	}

	public static string Localise(string key)
	{
		if (string.IsNullOrEmpty(key))
		{
			return key;
		}
		try
		{
			Type type = TypeCache.Resolve("CLocalisationManager");
			if (type == null)
			{
				return key;
			}
			MethodInfo[] methods = type.GetMethods(BindingFlags.Static | BindingFlags.Public);
			foreach (MethodInfo methodInfo in methods)
			{
				if (methodInfo.Name != "GetText")
				{
					continue;
				}
				ParameterInfo[] parameters = methodInfo.GetParameters();
				if (parameters.Length != 0 && !(parameters[0].ParameterType != typeof(string)))
				{
					object[] array = new object[parameters.Length];
					array[0] = key;
					for (int j = 1; j < parameters.Length; j++)
					{
						array[j] = (parameters[j].ParameterType.IsValueType ? Activator.CreateInstance(parameters[j].ParameterType) : null);
					}
					string text = methodInfo.Invoke(null, array) as string;
					if (!string.IsNullOrEmpty(text))
					{
						return text;
					}
				}
			}
		}
		catch
		{
		}
		return key;
	}

	public static string Capitalise(string s)
	{
		if (string.IsNullOrEmpty(s))
		{
			return s;
		}
		return char.ToUpperInvariant(s[0]) + s.Substring(1);
	}

	private static object FirstWorldDisease(object exclude)
	{
		try
		{
			if (!(ReflCache.ReadMember(TypeCache.Resolve("World")?.GetField("instance", BindingFlags.Static | BindingFlags.Public)?.GetValue(null), "diseases") is IList list))
			{
				return null;
			}
			foreach (object item in list)
			{
				if (item != null && (exclude == null || item != exclude))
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

	private static bool StaticFlag(string propertyName)
	{
		try
		{
			object obj = TypeCache.Resolve("CGameManager")?.GetProperty(propertyName, BindingFlags.Static | BindingFlags.Public)?.GetValue(null, null);
			if (obj is bool)
			{
				return (bool)obj;
			}
		}
		catch
		{
		}
		return false;
	}
}
