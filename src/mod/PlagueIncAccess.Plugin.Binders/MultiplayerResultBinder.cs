using PlagueIncAccess.Menu;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

// What comes up over the map the moment a match is decided.
public sealed class MultiplayerResultBinder : SetupListBinder
{
	public override string TargetTypeName => "MultiplayerResultOverlay";

	public override string[] RequiredGameMembers => new string[] { "MultiplayerResultOverlay.result", "MultiplayerResultOverlay.resultSubTitle", "MultiplayerResultOverlay.resultDescription", "MultiplayerResultOverlay.Continue", "MultiplayerResultOverlay.GoToEndScreen" };

	protected override string Title => "Match over";

	private string Outcome
	{
		get
		{
			switch (GameRef.Get(Target, "result")?.ToString())
			{
			case "Win":
				return "You won the match";
			case "Lose":
				return "You lost the match";
			case "Draw":
				return "The match was a draw";
			}
			return GameRef.Text(Target, "resultTitle.text") ?? "The match is over";
		}
	}

	protected override string Signature()
	{
		return Outcome + Why;
	}

	// The game writes "Draw" under "Draw" when it has no more to say.
	private string Why
	{
		get
		{
			string text = GameRef.Text(Target, "resultSubTitle.text");
			return (text == null || Outcome.ToLowerInvariant().EndsWith(text.Trim('.', '!', ' ').ToLowerInvariant())) ? null : text;
		}
	}

	protected override string Header()
	{
		return GameRef.Sentence(Outcome, Why, "Down and Enter goes to the full result");
	}

	protected override void AddRows()
	{
		Text("outcome", GameRef.Sentence(Outcome, Why), () => GameRef.Text(Target, "resultDescription.text"));
		Row("end", "Go to the full result", ItemRole.Button, () => GameRef.Call(Target, "GoToEndScreen"), () => "Leaves the map for both plagues' figures, the graphs and what each side evolved.");
		Row("stay", "Stay on the map", ItemRole.Button, () => GameRef.Call(Target, "Continue"), () => "Watches the rest of the match play out.");
	}
}
