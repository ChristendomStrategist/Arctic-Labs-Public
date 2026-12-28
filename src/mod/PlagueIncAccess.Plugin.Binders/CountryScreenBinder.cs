using System;
using System.Collections;
using System.Collections.Generic;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Windowless;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

// One country in full. The figures come from the game's data; the report, the funding and the
// government's actions from the panel itself. Rows the mode leaves empty are not listed.
public sealed class CountryScreenBinder : SetupListBinder
{
	private readonly WindowlessCountryPanelScreen _model = new WindowlessCountryPanelScreen();

	private bool _hinted;

	public override string TargetTypeName => "CCountryScreen";

	public override string[] RequiredGameMembers => new string[]
	{
		"CCountryScreen.Country", "CCountryScreen.buttonCountryPrev", "CCountryScreen.buttonCountryNext", "CCountryScreen.buttonGraph", "CCountryScreen.buttonCureGraph", "CCountryScreen.cureFunding", "CCountryScreen.cureRank",
		"CCountryScreen.ciaText", "CCountryScreen.ciaTextExtended", "CCountryScreen.mpActions", "CCountryScreen.statsZombieObject", "CCountryScreen.statsZombieValue", "GovernmentActionObject.actionText", "GovernmentActionObject.background",
		"CUIManager.SetActiveScreen"
	};

	protected override string Title => "Country details";

	private object Country => GameRef.Get(Target, "Country");

	protected override bool Ready => Country != null;

	// The game leaves this screen for the map on Escape by itself.
	protected override string[] GuardedActions => new string[0];

	protected override Action ResolveBack()
	{
		return ToMap;
	}

	internal static void ToMap()
	{
		GameRef.Call(GameRef.Static("CUIManager", "instance"), "SetActiveScreen", "HUDScreen", 0f, 0f, null);
	}

	// "-" before the game has filled it in, "0th" while nobody works on a cure
	private bool RankKnown => GameRef.Text(Target, "cureRank.text") is string rank && rank.Length > 1 && !rank.StartsWith("0");

	protected override string Signature()
	{
		return GameRef.Get(Country, "id") + " " + Actions().Count + RankKnown;
	}

	protected override string Header()
	{
		_model.Country = Country;
		string text = PopWords.Adjust(_model.Summary());
		if (!_hinted)
		{
			_hinted = true;
			text += " Up and Down read the details, Left and Right change country, Backspace goes back to the map.";
		}
		return text;
	}

	protected override void OnRowsChanged()
	{
		Say(Header());
	}

	protected override void AddRows()
	{
		if (Country == null)
		{
			return;
		}
		_model.Attach(Core);
		_model.Country = Country;
		_model.Refresh();
		int n = 0;
		foreach (ModelRow found in _model.Rows)
		{
			Text("model " + found.Tag + n++, found.Label, found.Detail);
		}
		if (Target.GetType().Name == "CCountryScreenMP")
		{
			if (GameRef.Shown(Target, "statsDefaultObj"))
			{
				Shown("Your infected", "statsInfectedValueP1");
				Shown("Your dead", "statsDeadValueP1");
				Shown("Opponent infected", "statsInfectedValueP2");
				Shown("Opponent dead", "statsDeadValueP2");
			}
			if (GameRef.Shown(Target, "statsUnkownObj"))
			{
				Shown("No intel. Healthy or opponent infected", "statsUnknown");
				Shown("No intel. Total dead", "statsUnknownDead");
			}
		}
		if (WindowlessCountryScanner.Known(Country))
		{
			if (GameRef.Shown(Target, "statsZombieObject"))
			{
				Shown(ExtraPopulation(), "statsZombieValue");
			}
			Shown("Fatality rate", "fatalityRate");
			Shown("Non-compliance", "nonCompliance");
		}
		Shown("Wild apes", "apeStatsHealthyValue");
		Shown("Intelligent apes", "apeStatsInfectedValue");
		Shown("Dead apes", "apeStatsDeadValue");
		Shown("Apes here", "apeChartPopulation");
		Shown("Cure funding", "cureFunding");
		if (RankKnown)
		{
			Shown("Cure rank", "cureRank");
		}
		Shown("Country report", "ciaText");
		Shown("More about it", "ciaTextExtended");
		List<string> actions = Actions();
		if (actions.Count == 0)
		{
			Text("actions none", "Government actions, none");
		}
		for (int i = 0; i < actions.Count; i++)
		{
			Text("action " + i, ((i == 0) ? "Government actions, latest first: " : "") + actions[i]);
		}
		Row("next", "Next country", ItemRole.Button, () => Turn("buttonCountryNext"));
		Row("previous", "Previous country", ItemRole.Button, () => Turn("buttonCountryPrev"));
		Press("graph", "Population graph", "buttonGraph");
		Press("cure graph", "Cure graph", "buttonCureGraph");
		Row("map", "Back to the map", ItemRole.Button, ToMap);
		for (int i = 0; i < Screen.ItemCount; i++)
		{
			AccessibleItem item = Screen.GetItemAt(i);
			item.OnLeft = () => Turn("buttonCountryPrev");
			item.OnRight = () => Turn("buttonCountryNext");
		}
	}

	private void Turn(string button)
	{
		Guarded(delegate
		{
			NguiClick.Click(GameRef.Get(Target, button));
			Rebuild();
			Say(Header());
		});
	}

	private void Press(string key, string label, string button)
	{
		if (GameRef.Shown(Target, button))
		{
			Row(key, label, ItemRole.Button, () => NguiClick.Click(GameRef.Get(Target, button)));
		}
	}

	private void Shown(string label, string field)
	{
		string now = GameRef.Text(Target, field + ".text");
		if (!string.IsNullOrEmpty(now) && now != "-")
		{
			Text(field, PopWords.Adjust(label)).ValueProvider = () => GameRef.Text(Target, field + ".text");
		}
	}

	private string ExtraPopulation()
	{
		if (WindowlessCountryScanner.IsCureGame())
		{
			return "Recovered";
		}
		if (GameRef.Get(WindowlessCountryScanner.PlayerDisease(), "diseaseType")?.ToString() == "XENOLITH_TYPE")
		{
			return "Terrain transformed";
		}
		return PopWords.Adjust("Zombies");
	}

	private List<string> Actions()
	{
		List<string> list = new List<string>();
		foreach (object action in GameRef.Get(Target, "mpActions") as IEnumerable ?? new object[0])
		{
			string text = GameRef.Text(action, "actionText.text");
			if (!string.IsNullOrEmpty(text) && GameRef.Shown(action, "background"))
			{
				// Some screens draw both alike, and then there is nothing to tell apart.
				bool removed = !Equals(GameRef.Get(action, "removedCol"), GameRef.Get(action, "standardCol")) && Equals(GameRef.Get(action, "background.color"), GameRef.Get(action, "removedCol"));
				list.Add(text + (removed ? ", ended" : ""));
			}
		}
		return list;
	}
}
