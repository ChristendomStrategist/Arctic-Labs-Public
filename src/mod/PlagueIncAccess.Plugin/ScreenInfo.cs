using System;
using System.Reflection;
using UnityEngine;

namespace PlagueIncAccess.Plugin;

public static class ScreenInfo
{
	public static int Width => Screen.width;

	public static int Height => Screen.height;

	public static Vector2 Center => new Vector2((float)Screen.width * 0.5f, (float)Screen.height * 0.5f);

	public static bool IsFullScreen => Screen.fullScreen;

	public static Vector2 NativeResolution
	{
		get
		{
			try
			{
				Resolution currentResolution = Screen.currentResolution;
				return new Vector2(currentResolution.width, currentResolution.height);
			}
			catch
			{
				return new Vector2(Width, Height);
			}
		}
	}

	public static Camera FindNguiCamera()
	{
		Type type = ResolveType("UICamera");
		if (type == null)
		{
			return Camera.main;
		}
		Component[] array = (Component[])PlagueIncAccess.SceneFind.All(type);
		for (int i = 0; i < array.Length; i++)
		{
			Camera component = array[i].GetComponent<Camera>();
			if (component != null && component.isActiveAndEnabled)
			{
				return component;
			}
		}
		return Camera.main;
	}

	public static Camera FindWorldCamera()
	{
		if (Camera.main != null)
		{
			return Camera.main;
		}
		Camera[] array = PlagueIncAccess.SceneFind.All<Camera>();
		foreach (Camera camera in array)
		{
			if (camera.isActiveAndEnabled)
			{
				bool flag = false;
				Type type = ResolveType("UICamera");
				if (type != null && camera.GetComponent(type) != null)
				{
					flag = true;
				}
				if (!flag)
				{
					return camera;
				}
			}
		}
		return null;
	}

	public static bool TryWorldToScreen(Vector3 worldPos, out Vector2 screenPos)
	{
		Camera camera = FindWorldCamera() ?? FindNguiCamera();
		if (camera == null)
		{
			screenPos = Vector2.zero;
			return false;
		}
		Vector3 vector = camera.WorldToScreenPoint(worldPos);
		if (vector.z < 0f)
		{
			screenPos = new Vector2(vector.x, vector.y);
			return false;
		}
		screenPos = new Vector2(vector.x, vector.y);
		return true;
	}

	public static bool IsOnScreen(Vector2 screenPos)
	{
		if (screenPos.x >= 0f && screenPos.x < (float)Screen.width && screenPos.y >= 0f)
		{
			return screenPos.y < (float)Screen.height;
		}
		return false;
	}

	private static Type ResolveType(string name)
	{
		Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
		foreach (Assembly assembly in assemblies)
		{
			Type type;
			try
			{
				type = assembly.GetType(name);
			}
			catch
			{
				continue;
			}
			if (type != null)
			{
				return type;
			}
		}
		return null;
	}
}
