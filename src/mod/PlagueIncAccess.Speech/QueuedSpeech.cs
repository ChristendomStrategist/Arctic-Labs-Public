using System;

namespace PlagueIncAccess.Speech;

public readonly struct QueuedSpeech
{
	public readonly string Text;

	public readonly SpeechPriority Priority;

	public readonly string CoalesceKey;

	public readonly DateTime EnqueuedAt;

	public readonly bool Interrupt;

	public QueuedSpeech(string text, SpeechPriority priority, string coalesceKey, bool interrupt)
	{
		Text = text;
		Priority = priority;
		CoalesceKey = coalesceKey;
		EnqueuedAt = DateTime.UtcNow;
		Interrupt = interrupt;
	}
}
