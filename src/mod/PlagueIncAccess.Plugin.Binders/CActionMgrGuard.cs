using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

internal sealed class CActionMgrGuard
{
	private struct DetachedListener
	{
		public string ActionName;

		public GameObject GameObject;

		public Delegate Callback;

		public int Priority;
	}

	private readonly List<DetachedListener> _detached = new List<DetachedListener>();

	private bool _active;

	public int DetachedCount => _detached.Count;

	public void Detach(string[] actionNames, params GameObject[] guardedGameObjects)
	{
		if (_active)
		{
			return;
		}
		try
		{
			object obj = ResolveCActionManager();
			if (obj == null || !(obj.GetType().GetField("delegates", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj) is IDictionary dictionary))
			{
				return;
			}
			HashSet<GameObject> hashSet = new HashSet<GameObject>();
			foreach (GameObject gameObject in guardedGameObjects)
			{
				if (gameObject != null)
				{
					hashSet.Add(gameObject);
				}
			}
			foreach (string text in actionNames)
			{
				if (!dictionary.Contains(text) || !(dictionary[text] is IList list))
				{
					continue;
				}
				for (int num = list.Count - 1; num >= 0; num--)
				{
					object obj2 = list[num];
					if (obj2 != null)
					{
						Type type = obj2.GetType();
						FieldInfo field = type.GetField("gameObject", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
						FieldInfo field2 = type.GetField("callback", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
						FieldInfo field3 = type.GetField("priority", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
						object obj3 = field?.GetValue(obj2);
						GameObject gameObject2 = (GameObject)((obj3 is GameObject) ? obj3 : null);
						Delegate callback = field2?.GetValue(obj2) as Delegate;
						int priority = 0;
						try
						{
							priority = Convert.ToInt32(field3?.GetValue(obj2));
						}
						catch
						{
						}
						if (hashSet.Count <= 0 || (!(gameObject2 == null) && hashSet.Contains(gameObject2)))
						{
							_detached.Add(new DetachedListener
							{
								ActionName = text,
								GameObject = gameObject2,
								Callback = callback,
								Priority = priority
							});
							list.RemoveAt(num);
						}
					}
				}
			}
			_active = true;
			if (_detached.Count > 0)
			{
				PIALog.Info(string.Format("CActionMgrGuard: detached {0} listener(s) for [{1}]", _detached.Count, string.Join(", ", actionNames)));
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	public void Restore()
	{
		if (!_active)
		{
			return;
		}
		try
		{
			object obj = ResolveCActionManager();
			if (obj == null)
			{
				return;
			}
			MethodInfo method = obj.GetType().GetMethod("AddListener", BindingFlags.Instance | BindingFlags.Public);
			if (method == null)
			{
				return;
			}
			int num = method.GetParameters().Length;
			foreach (DetachedListener item in _detached)
			{
				try
				{
					method.Invoke(obj, (num < 4) ? new object[3] { item.ActionName, item.Callback, item.GameObject } : new object[4] { item.ActionName, item.Callback, item.GameObject, item.Priority });
				}
				catch (Exception e)
				{
					AccessibilityUtils.LogFatalError(e);
				}
			}
			_detached.Clear();
			_active = false;
		}
		catch (Exception e2)
		{
			AccessibilityUtils.LogFatalError(e2);
		}
	}

	private static object ResolveCActionManager()
	{
		try
		{
			Type type = ResolveType("CActionManager");
			if (type == null)
			{
				return null;
			}
			return type.GetField("instance", BindingFlags.Static | BindingFlags.Public)?.GetValue(null);
		}
		catch
		{
			return null;
		}
	}

	private static Type ResolveType(string name)
	{
		Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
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
				if (type != null && type.Name == name)
				{
					return type;
				}
			}
		}
		return null;
	}
}
