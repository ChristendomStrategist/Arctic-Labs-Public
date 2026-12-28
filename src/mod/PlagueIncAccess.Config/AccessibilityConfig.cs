using System.Collections.Generic;

namespace PlagueIncAccess.Config;

public sealed class AccessibilityConfig
{
	public int Version { get; set; } = 1;

	public string PreferredBackend { get; set; } = "prism";

	public bool SpeechEnabled { get; set; } = true;

	public int SpeechRate { get; set; }

	public int SpeechVolume { get; set; } = 100;

	public bool CanHear { get; set; } = true;

	public bool DevMode { get; set; }

	public bool ExperimentalOverlayStack { get; set; }

	public bool AnnounceCountryEvents { get; set; } = true;

	public bool AnnounceMutations { get; set; } = true;

	public bool AnnounceCureMilestones { get; set; } = true;

	public bool AnnounceNewsTicker { get; set; }

	public bool AnnounceBubbles { get; set; } = true;

	public bool AutoCollectDnaBubbles { get; set; } = true;

	public Dictionary<string, int> KeyBindings { get; set; } = new Dictionary<string, int>();
}
