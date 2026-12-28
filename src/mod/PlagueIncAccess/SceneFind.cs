using System;
using System.Reflection;
using UnityEngine;

namespace PlagueIncAccess;

// Finds active objects in the scene through whichever call this Unity version has. The old
// FindObjectOfType family is deprecated and the Scenario Creator's Unity 2019 has only that one,
// so neither may be named directly: a call to a removed method takes its whole caller down.
public static class SceneFind
{
	private static Func<Type, UnityEngine.Object[]> s_all;

	public static UnityEngine.Object First(Type type)
	{
		UnityEngine.Object[] all = All(type);
		return (all.Length > 0) ? all[0] : null;
	}

	public static UnityEngine.Object[] All(Type type)
	{
		if (type == null)
		{
			return new UnityEngine.Object[0];
		}
		return (s_all ?? (s_all = Choose()))(type) ?? new UnityEngine.Object[0];
	}

	public static T[] All<T>() where T : UnityEngine.Object
	{
		return Array.ConvertAll(All(typeof(T)), (UnityEngine.Object o) => (T)o);
	}

	private static Func<Type, UnityEngine.Object[]> Choose()
	{
		const BindingFlags flags = BindingFlags.Static | BindingFlags.Public;
		MethodInfo old = typeof(UnityEngine.Object).GetMethod("FindObjectsOfType", flags, null, new Type[1] { typeof(Type) }, null);
		if (old != null)
		{
			return (Func<Type, UnityEngine.Object[]>)Delegate.CreateDelegate(typeof(Func<Type, UnityEngine.Object[]>), old);
		}
		// FindObjectsByType(Type) or FindObjectsByType(Type, FindObjectsSortMode), by Unity version.
		foreach (MethodInfo m in typeof(UnityEngine.Object).GetMethods(flags))
		{
			ParameterInfo[] p = m.GetParameters();
			if (m.Name != "FindObjectsByType" || m.IsGenericMethod || p.Length == 0 || p.Length > 2 || p[0].ParameterType != typeof(Type))
			{
				continue;
			}
			if (p.Length == 1)
			{
				return (Type t) => (UnityEngine.Object[])m.Invoke(null, new object[1] { t });
			}
			if (p[1].ParameterType.Name == "FindObjectsSortMode")
			{
				object sortByInstance = Enum.ToObject(p[1].ParameterType, 1);
				return (Type t) => (UnityEngine.Object[])m.Invoke(null, new object[2] { t, sortByInstance });
			}
		}
		PIALog.Error("SceneFind: this Unity version has no known way to list scene objects.");
		ModHealth.Report("NO SCENE SEARCH in Unity " + Application.unityVersion);
		return (Type t) => new UnityEngine.Object[0];
	}
}
