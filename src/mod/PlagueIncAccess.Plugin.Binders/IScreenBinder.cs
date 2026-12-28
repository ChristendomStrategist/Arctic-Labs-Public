using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

public interface IScreenBinder
{
	string TargetTypeName { get; }

	void Bind(AccessibilityCore core, MonoBehaviour gameScreen);

	void Unbind();

	void Refresh();
}
