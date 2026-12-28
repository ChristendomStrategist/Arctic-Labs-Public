using Accessibility;
using System;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Windowless;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

// The statistics page a single player game ends on.
public sealed class EndGameScreenBinder : SetupListBinder
{
	private readonly WindowlessEndGameScreen _model = new WindowlessEndGameScreen();

	private readonly WindowlessGraphScreen _graphs = new WindowlessGraphScreen();

	public override string TargetTypeName => "CEndGameScreen";

	public override string[] RequiredGameMembers => new string[] { "CEndGameScreen.resultDescription", "CEndGameScreen.mainTitle", "CEndGameScreen.OnClickRetry", "CEndGameScreen.OnClickExit" };

	protected override string Title => "Game statistics";

	// The game's disease key leaves from here and its world key starts over, both at once.
	protected override string[] GuardedActions => new string[7] { "INPUT_ACCEPT", "INPUT_GOBACK", "INPUT_CONTINUE", "INPUT_EXIT", "INPUT_DISEASE", "INPUT_WORLD", "INPUT_APE_TOGGLE" };

	protected override bool Ready => !string.IsNullOrEmpty(GameRef.Text(Target, "mainTitle.text"));

	protected override void OnBound()
	{
		AccessibilityMgr.ReplayWanted = false;
		_model.Attach(Core);
		_graphs.Attach(Core);
		_graphs.ResetToSeriesList();
	}

	protected override Action ResolveBack()
	{
		return delegate
		{
			if (_graphs.TryCloseDetail())
			{
				Rebuild();
				Say(_graphs.Summary());
			}
			else
			{
				Say("Tab to What next, then choose Main menu to leave.");
			}
		};
	}

	protected override string Signature()
	{
		return GameRef.Text(Target, "mainTitle.text") + _graphs.InDetail;
	}

	protected override string Header()
	{
		return GameRef.Sentence(_model.Outcome(), "Up and Down read the statistics, Tab moves on to what next, graphs, replay and sharing");
	}

	protected override void AddRows()
	{
		_model.Refresh();
		Group("Result");
		string words = GameRef.Shown(Target, "resultDescription") ? GameRef.Text(Target, "resultDescription.text") : null;
		if (!string.IsNullOrEmpty(words))
		{
			Text("words", words);
		}
		AddModel("Result");
		AddModel("Statistics");
		Group("What next");
		AddModel("Actions");
		AddModel("Leave");
		_graphs.Refresh();
		if (_graphs.Rows.Count > 0)
		{
			Group("Graphs");
			int n = 0;
			foreach (ModelRow found in _graphs.Rows)
			{
				ModelRow row = found;
				Row((_graphs.InDetail ? "point " : "graph ") + n++, row.Label, ItemRole.ListItem, (row.Commit == null) ? null : (Action)delegate
				{
					bool detail = _graphs.InDetail;
					row.Commit();
					Rebuild();
					if (_graphs.InDetail != detail)
					{
						Say(_graphs.Summary());
					}
				}, row.Detail);
			}
		}
		Group("Replay on the map");
		AddModel("Replay");
		Group("Share");
		AddModel("Share");
	}

	private void AddModel(string group)
	{
		int n = 0;
		foreach (ModelRow found in _model.Rows)
		{
			if (found.Group == group)
			{
				ModelRow row = found;
				if (row.Commit == null)
				{
					Text(group + n++, row.Label, row.Detail);
				}
				else
				{
					Row(group + n++, row.Label, ItemRole.Button, row.Commit, row.Detail);
				}
			}
		}
	}
}
