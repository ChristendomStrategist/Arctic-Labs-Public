using System;
using System.Collections;
using System.Reflection;
using UnityEngine;

namespace PlagueIncAccess.Plugin;

internal static class NguiClick
{
	private static MethodInfo _notifyCache;

	private static bool _notifyResolved;

	private static MethodInfo _executeCache;

	private static bool _executeResolved;

	public static bool Click(object buttonObject)
	{
		if (buttonObject == null)
		{
			return false;
		}
		Component component = (Component)((buttonObject is Component) ? buttonObject : null);
		if (component == null)
		{
			return false;
		}
		GameObject gameObject = component.gameObject;
		if (gameObject == null || !gameObject.activeInHierarchy)
		{
			return false;
		}
		try
		{
			AccessibleInputMgr.Instance?.MoveMouseTo(component);
		}
		catch
		{
		}
		// One route only. The game's own handlers run the onClick list themselves, so sending the
		// message and then running the list as well pressed every button twice.
		if (HasClickResponder(gameObject))
		{
			if (TryUICameraNotify(gameObject, "OnClick", null))
			{
				return true;
			}
			gameObject.SendMessage("OnClick", SendMessageOptions.DontRequireReceiver);
			return true;
		}
		bool flag = TryFireOnClickList(component);
		if (!flag)
		{
			flag = TryFireUIButtonMessages(gameObject);
		}
		if (flag)
		{
			PIALog.Info("NguiClick: " + gameObject.name + " would not answer a click, ran its action directly");
		}
		if (!flag)
		{
			try
			{
				gameObject.SendMessage("OnClick", SendMessageOptions.DontRequireReceiver);
				flag = true;
			}
			catch
			{
			}
		}
		return flag;
	}

	// True when a component on this object acts on the game's own OnClick message.
	private static bool HasClickResponder(GameObject go)
	{
		foreach (MonoBehaviour behaviour in go.GetComponents<MonoBehaviour>())
		{
			if (behaviour == null || !behaviour.enabled)
			{
				continue;
			}
			try
			{
				Type type = behaviour.GetType();
				MethodInfo method = null;
				for (Type t = type; t != null && t != typeof(MonoBehaviour) && method == null; t = t.BaseType)
				{
					method = t.GetMethod("OnClick", BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
				}
				if (method == null)
				{
					continue;
				}
				if (type.GetField("onClick", BindingFlags.Instance | BindingFlags.Public)?.GetValue(behaviour) is IList list)
				{
					object enabled = type.GetProperty("isEnabled", BindingFlags.Instance | BindingFlags.Public)?.GetValue(behaviour, null);
					if (list.Count == 0 || (enabled is bool && !(bool)enabled))
					{
						continue;
					}
				}
				else if (type.Name == "UIButtonMessage")
				{
					object trigger = type.GetField("trigger", BindingFlags.Instance | BindingFlags.Public)?.GetValue(behaviour);
					if (trigger != null && trigger.ToString() != "OnClick")
					{
						continue;
					}
				}
				return true;
			}
			catch
			{
			}
		}
		return false;
	}

	private static bool TryUICameraNotify(GameObject go, string fnName, object obj)
	{
		if (!_notifyResolved)
		{
			_notifyResolved = true;
			Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
			foreach (Assembly assembly in assemblies)
			{
				Type type;
				try
				{
					type = assembly.GetType("UICamera");
				}
				catch
				{
					continue;
				}
				if (type == null)
				{
					continue;
				}
				MethodInfo[] methods = type.GetMethods(BindingFlags.Static | BindingFlags.Public);
				foreach (MethodInfo methodInfo in methods)
				{
					if (!(methodInfo.Name != "Notify"))
					{
						ParameterInfo[] parameters = methodInfo.GetParameters();
						if (parameters.Length == 3 && parameters[0].ParameterType == typeof(GameObject) && parameters[1].ParameterType == typeof(string))
						{
							_notifyCache = methodInfo;
							break;
						}
					}
				}
				if (_notifyCache != null)
				{
					break;
				}
			}
		}
		if (_notifyCache == null)
		{
			return false;
		}
		try
		{
			_notifyCache.Invoke(null, new object[3] { go, fnName, obj });
			return true;
		}
		catch
		{
			return false;
		}
	}

	private static bool TryFireUIButtonMessages(GameObject go)
	{
		bool result = false;
		Component[] components = go.GetComponents<Component>();
		foreach (Component component in components)
		{
			if (component == null || component.GetType().Name != "UIButtonMessage")
			{
				continue;
			}
			try
			{
				Type type = component.GetType();
				FieldInfo field = type.GetField("target", BindingFlags.Instance | BindingFlags.Public);
				FieldInfo field2 = type.GetField("functionName", BindingFlags.Instance | BindingFlags.Public);
				object obj = field?.GetValue(component);
				GameObject gameObject = (GameObject)((obj is GameObject) ? obj : null);
				string text = field2?.GetValue(component) as string;
				if (!(gameObject == null) && !string.IsNullOrEmpty(text))
				{
					gameObject.SendMessage(text, SendMessageOptions.DontRequireReceiver);
					result = true;
				}
			}
			catch
			{
			}
		}
		return result;
	}

	private static bool TryFireOnClickList(Component component)
	{
		try
		{
			if (!(component.GetType().GetField("onClick", BindingFlags.Instance | BindingFlags.Public)?.GetValue(component) is IList { Count: not 0 } list))
			{
				return false;
			}
			if (!_executeResolved)
			{
				_executeResolved = true;
				Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
				foreach (Assembly assembly in assemblies)
				{
					Type type;
					try
					{
						type = assembly.GetType("EventDelegate");
					}
					catch
					{
						continue;
					}
					if (type == null)
					{
						continue;
					}
					MethodInfo[] methods = type.GetMethods(BindingFlags.Static | BindingFlags.Public);
					foreach (MethodInfo methodInfo in methods)
					{
						if (!(methodInfo.Name != "Execute"))
						{
							ParameterInfo[] parameters = methodInfo.GetParameters();
							if (parameters.Length == 1 && typeof(IList).IsAssignableFrom(parameters[0].ParameterType))
							{
								_executeCache = methodInfo;
								break;
							}
						}
					}
					if (_executeCache != null)
					{
						break;
					}
				}
			}
			if (_executeCache == null)
			{
				return false;
			}
			_executeCache.Invoke(null, new object[1] { list });
			return true;
		}
		catch
		{
			return false;
		}
	}
}
