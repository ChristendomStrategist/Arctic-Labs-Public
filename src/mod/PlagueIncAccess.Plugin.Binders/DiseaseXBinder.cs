using System;
using System.Collections;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Speech;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

// The Cure's build-your-own disease: what it is based on, then sixteen figures. The game shows them
// on four tabs; here they are one list, and the figures are the ones the sliders show, 0 to 1,000.
public sealed class DiseaseXBinder : SetupListBinder
{
	public override string TargetTypeName => "CGSDiseaseXSubScreen";

	public override string[] RequiredGameMembers => new string[]
	{
		"CGSDiseaseXSubScreen.buttons", "CGSDiseaseXSubScreen.OnClickDisease", "CGSDiseaseXSubScreen.ResetOverlay", "CGSDiseaseXSubScreen.nextButton", "CGSDiseaseXSubScreen.diseaseXToggles",
		"CGSDiseaseSelectButton.diseaseType", "DiseaseSimulator.diseaseType", "DiseaseSimulator.StatValues", "DiseaseSimulator.statStrings", "DiseaseSimulator.statToolTips", "DiseaseSimulator.SetSimulatorValuePercentage"
	};

	protected override string Title => "Disease X";

	private IList Bases => GameRef.Get(Target, "buttons") as IList;

	private static object Simulator => GameRef.Get(GameRef.Static("CGameManager", "game"), "diseaseSimulator");

	private static float[][] Values => GameRef.Get(Simulator, "StatValues") as float[][];

	protected override bool Ready => Bases != null && Bases.Count > 0 && Values != null;

	protected override string Signature()
	{
		return (Bases?.Count ?? 0) + " " + (Values?.Length ?? 0);
	}

	protected override string Header()
	{
		return "Disease X. Build the disease you will fight. Based on " + (GameRef.DiseaseName(GameRef.Get(Simulator, "diseaseType")) ?? "nothing yet") + ". Up and Down move, Left and Right change a figure, Space explains it, Tab moves by section, Continue goes on.";
	}

	protected override void AddRows()
	{
		Group("Based on");
		foreach (object found in Bases ?? new object[0])
		{
			object button = found;
			object type = GameRef.Get(button, "diseaseType");
			string name = GameRef.DiseaseName(type) ?? type?.ToString() ?? "Unknown disease";
			Row("base " + type, name, ItemRole.ListItem, delegate
			{
				// Choosing one also loads that disease's own figures, all but the last few.
				GameRef.Call(Target, "OnClickDisease", button);
				Say(name + " chosen, with its own spread and climate figures.");
			}, () => "Enter bases Disease X on " + name + " and sets its spread, climate and wealth figures to match.").IsSelectedProvider = () => Equals(GameRef.Get(Simulator, "diseaseType"), type);
		}
		float[][] values = Values;
		IList names = GameRef.Get(Simulator, "statStrings") as IList;
		IList tips = GameRef.Get(Simulator, "statToolTips") as IList;
		for (int i = 0; values != null && names != null && i < values.Length && i < names.Count; i++)
		{
			if (i == 0)
			{
				Group("Disease");
			}
			else if (i == 3)
			{
				Group("Transmission");
			}
			else if (i == 6)
			{
				Group("Countries and response");
			}
			int index = i;
			string tip = (tips != null && i < tips.Count) ? Loc.Resolve(tips[i] as string) ?? tips[i] as string : null;
			AccessibleItem row = Row("stat " + i, Loc.Resolve(names[i] as string) ?? names[i] as string, ItemRole.Slider, null, () => tip + " From 0 to 1,000.");
			row.ValueProvider = () => (Percent(index) * 10).ToString("N0");
			row.OnLeft = () => Change(index, -5);
			row.OnRight = () => Change(index, 5);
		}
		Group("Go on");
		Row("reset", "Reset", ItemRole.Button, () => GameRef.Call(Target, "ResetOverlay"), () => "Puts Disease X back as it was at the start. The game asks first.");
		Row("continue", "Continue", ItemRole.Button, () => NguiClick.Click(GameRef.Get(Target, "nextButton")));
	}

	private static int Percent(int index)
	{
		float[] v = Values[index];
		return Mathf.RoundToInt(v[1] * 100f / v[2]);
	}

	private void Change(int index, int by)
	{
		Guarded(delegate
		{
			int to = Mathf.Clamp(Percent(index) + by, 0, 100);
			GameRef.Call(Simulator, "SetSimulatorValuePercentage", index, (float)to);
			// The sliders are only drawn on their own tabs, so make sure an old one cannot write back.
			if (GameRef.Get(Target, "diseaseXToggles") is IList tabs && tabs.Count > 0 && !GameRef.Bool(tabs[0], "value"))
			{
				tabs[0].GetType().GetProperty("value").SetValue(tabs[0], true, null);
			}
			int now = Percent(index);
			Say((now == 0) ? "0, lowest" : ((now == 100) ? "1,000, highest" : (now * 10).ToString("N0")));
		});
	}
}
