using System;
using System.Reflection;
using UnityEngine;

namespace PlagueIncAccess.Plugin;

public sealed class AccessibleInputMgr : MonoBehaviour
{
	private Action<string> _log;

	private Vector3 _virtualMousePosition;

	private readonly bool[] _buttonIsDown = new bool[3];

	private readonly bool[] _buttonPendingPress = new bool[3];

	private static Type _uiCameraType;

	private static FieldInfo _hoveredObjectField;

	private static FieldInfo _selectedObjectField;

	private static MethodInfo _notifyMethod;

	private static bool _resolvedNgui;

	public static AccessibleInputMgr Instance { get; private set; }

	public void Init(Action<string> log)
	{
		Instance = this;
		_log = log;
		ResolveNguiOnce();
		_log?.Invoke($"AccessibleInputMgr ready. UICamera resolved: {_uiCameraType != null}, screen: {Screen.width}x{Screen.height}");
	}

	private void LateUpdate()
	{
		for (int i = 0; i < _buttonPendingPress.Length; i++)
		{
			if (_buttonPendingPress[i])
			{
				_buttonPendingPress[i] = false;
				if (i == 0)
				{
					DispatchLeftClickToHovered();
				}
			}
		}
		for (int j = 0; j < _buttonIsDown.Length; j++)
		{
			_buttonIsDown[j] = false;
		}
	}

	public void MoveMouseTo(Component component)
	{
		if (!(component == null))
		{
			MoveMouseToTransform(component.transform);
		}
	}

	public void MoveMouseToTransform(Transform t)
	{
		if (!(t == null))
		{
			MoveMouseToWorldPosition(t.position);
			UpdateHoveredObject(t.gameObject);
		}
	}

	public void MoveMouseToWorldPosition(Vector3 worldPos)
	{
		Camera camera = Camera.main;
		if (camera == null)
		{
			camera = FindNguiCamera();
		}
		if (camera == null)
		{
			_virtualMousePosition = worldPos;
			return;
		}
		Vector3 virtualMousePosition = camera.WorldToScreenPoint(worldPos);
		virtualMousePosition.z = 0f;
		_virtualMousePosition = virtualMousePosition;
	}

	public Vector3 GetVirtualMousePosition()
	{
		return _virtualMousePosition;
	}

	public Vector3 GetScreenPosition(Transform t)
	{
		if (t == null)
		{
			return Vector3.zero;
		}
		Camera camera = Camera.main ?? FindNguiCamera();
		if (camera == null)
		{
			return Vector3.zero;
		}
		Vector3 result = camera.WorldToScreenPoint(t.position);
		result.z = 0f;
		return result;
	}

	public void HideMouse()
	{
		_virtualMousePosition = Vector3.zero;
		UpdateHoveredObject(null);
	}

	public void MoveMouseToCenterOfScreen()
	{
		_virtualMousePosition = new Vector3((float)Screen.width * 0.5f, (float)Screen.height * 0.5f, 0f);
	}

	public bool Click(Transform t)
	{
		if (t == null)
		{
			return false;
		}
		MoveMouseToTransform(t);
		return ClickLeftMouseButton();
	}

	public bool Click(Component component)
	{
		if (component == null)
		{
			return false;
		}
		return Click(component.transform);
	}

	public bool ClickLeftMouseButton()
	{
		_buttonIsDown[0] = true;
		_buttonPendingPress[0] = true;
		return DispatchLeftClickToHovered();
	}

	public void RightClick(Transform t)
	{
		if (!(t == null))
		{
			MoveMouseToTransform(t);
			_buttonIsDown[1] = true;
			_buttonPendingPress[1] = true;
			DispatchHoveredNgui("OnPress", true);
			DispatchHoveredNgui("OnPress", false);
		}
	}

	private bool DispatchLeftClickToHovered()
	{
		GameObject gameObject = TryGetHoveredObject();
		if (gameObject == null)
		{
			return false;
		}
		DispatchNgui(gameObject, "OnHover", true);
		DispatchNgui(gameObject, "OnPress", true);
		DispatchNgui(gameObject, "OnPress", false);
		DispatchNgui(gameObject, "OnClick", null);
		return true;
	}

	private void UpdateHoveredObject(GameObject go)
	{
		ResolveNguiOnce();
		GameObject gameObject = TryGetHoveredObject();
		if (gameObject == go)
		{
			return;
		}
		if (gameObject != null)
		{
			DispatchNgui(gameObject, "OnHover", false);
		}
		if (_hoveredObjectField != null)
		{
			try
			{
				_hoveredObjectField.SetValue(null, go);
			}
			catch
			{
			}
		}
		if (go != null)
		{
			DispatchNgui(go, "OnHover", true);
		}
	}

	private GameObject TryGetHoveredObject()
	{
		ResolveNguiOnce();
		if (_hoveredObjectField == null)
		{
			return null;
		}
		try
		{
			object value = _hoveredObjectField.GetValue(null);
			return (GameObject)((value is GameObject) ? value : null);
		}
		catch
		{
			return null;
		}
	}

	private void DispatchHoveredNgui(string fnName, object arg)
	{
		GameObject gameObject = TryGetHoveredObject();
		if (!(gameObject == null))
		{
			DispatchNgui(gameObject, fnName, arg);
		}
	}

	private static void DispatchNgui(GameObject go, string fnName, object arg)
	{
		if (go == null)
		{
			return;
		}
		ResolveNguiOnce();
		if (_notifyMethod != null)
		{
			try
			{
				_notifyMethod.Invoke(null, new object[3] { go, fnName, arg });
				return;
			}
			catch
			{
			}
		}
		try
		{
			go.SendMessage(fnName, arg, SendMessageOptions.DontRequireReceiver);
		}
		catch
		{
		}
	}

	private static void ResolveNguiOnce()
	{
		if (_resolvedNgui)
		{
			return;
		}
		_resolvedNgui = true;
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
			_uiCameraType = type;
			_hoveredObjectField = type.GetField("hoveredObject", BindingFlags.Static | BindingFlags.Public);
			_selectedObjectField = type.GetField("selectedObject", BindingFlags.Static | BindingFlags.Public);
			MethodInfo[] methods = type.GetMethods(BindingFlags.Static | BindingFlags.Public);
			foreach (MethodInfo methodInfo in methods)
			{
				if (!(methodInfo.Name != "Notify"))
				{
					ParameterInfo[] parameters = methodInfo.GetParameters();
					if (parameters.Length == 3 && parameters[0].ParameterType == typeof(GameObject) && parameters[1].ParameterType == typeof(string))
					{
						_notifyMethod = methodInfo;
						break;
					}
				}
			}
			if (_uiCameraType != null)
			{
				break;
			}
		}
	}

	private static Camera FindNguiCamera()
	{
		ResolveNguiOnce();
		if (_uiCameraType == null)
		{
			return null;
		}
		Component[] array = (Component[])PlagueIncAccess.SceneFind.All(_uiCameraType);
		for (int i = 0; i < array.Length; i++)
		{
			Camera component = array[i].GetComponent<Camera>();
			if (component != null)
			{
				return component;
			}
		}
		return null;
	}
}
