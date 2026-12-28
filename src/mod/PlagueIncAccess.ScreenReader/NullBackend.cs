namespace PlagueIncAccess.ScreenReader;

public sealed class NullBackend : IScreenReaderBackend
{
	public string Name => "Null";

	public bool IsAvailable => true;

	public bool Initialize()
	{
		return true;
	}

	public bool Speak(string text, bool interrupt)
	{
		PIALog.Info("UNHEARD: " + text);
		return true;
	}

	public void Cancel()
	{
	}

	public void Shutdown()
	{
	}
}
