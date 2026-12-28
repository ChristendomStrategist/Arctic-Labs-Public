using System;
using System.Collections.Generic;
using System.Reflection;

namespace PlagueIncAccess.Plugin.Binders;

internal static class TypeCache
{
	private static readonly Dictionary<string, Type> _cache = new Dictionary<string, Type>(StringComparer.Ordinal);

	// The game first, so a Unity or library type that happens to share a name never wins.
	private static int Rank(Assembly a)
	{
		string name = a.GetName().Name;
		return (name == "Assembly-CSharp") ? 0 : ((name == "Assembly-CSharp-firstpass") ? 1 : 2);
	}

	public static Type Resolve(string typeName)
	{
		if (_cache.TryGetValue(typeName, out var value))
		{
			return value;
		}
		Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
		Array.Sort(assemblies, (a, b) => Rank(a).CompareTo(Rank(b)));
		foreach (Assembly assembly in assemblies)
		{
			Type[] types;
			try
			{
				types = assembly.GetTypes();
			}
			catch (ReflectionTypeLoadException ex)
			{
				types = ex.Types;
			}
			catch
			{
				continue;
			}
			if (types == null)
			{
				continue;
			}
			Type[] array = types;
			foreach (Type type in array)
			{
				if (type != null && type.Name == typeName)
				{
					_cache[typeName] = type;
					return type;
				}
			}
		}
		_cache[typeName] = null;
		return null;
	}
}
