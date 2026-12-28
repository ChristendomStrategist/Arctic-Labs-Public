using System.Reflection;
using PlagueIncAccess.Menu;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

public sealed class DiseaseStatsBinder : IScreenBinder
{
	private AccessibleScreen _screen;

	private MonoBehaviour _gameScreen;

	public string TargetTypeName => "CDiseaseStatsSubScreen";

	public void Bind(AccessibilityCore core, MonoBehaviour gameScreen)
	{
		_gameScreen = gameScreen;
		_screen = new AccessibleScreen("Disease Stats", core.Speech, core.Input);
		DefaultKeyMap.Apply(_screen, gameScreen);
		AddLabel("Plague type", "plagueType");
		AddLabel("Difficulty", "difficulty");
		AddLabel("Start date", "startDate");
		AddLabel("Start location", "startLocation");
		AddLabel("Genetic complexity", "geneticComplexity");
		AddLabel("DNA used", "dnaUsed");
		AddLabel("Daily infections", "dailyInfections");
		AddLabel("Average infection", "averageInfection");
		AddLabel("Daily deaths", "dailyDeaths");
		AddLabel("Average deaths", "averageDeaths");
		core.SetActiveScreen(_screen);
	}

	public void Refresh()
	{
	}

	public void Unbind()
	{
		_screen = null;
		_gameScreen = null;
	}

	private void AddLabel(string display, string fieldName)
	{
		FieldInfo f = _gameScreen.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public);
		if (f == null)
		{
			return;
		}
		_screen.AddItem(new AccessibleItem(display, ItemRole.StaticText)
		{
			ValueProvider = delegate
			{
				try
				{
					object value = f.GetValue(_gameScreen);
					Component component = (Component)((value is Component) ? value : null);
					return (component?.GetType().GetProperty("text")?.GetValue(component, null) as string) ?? "";
				}
				catch
				{
					return "";
				}
			}
		});
	}
}
