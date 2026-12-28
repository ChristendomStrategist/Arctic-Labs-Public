namespace PlagueIncAccess.ScreenReader;

public interface IScreenReaderBackend
{
	string Name { get; }

	bool IsAvailable { get; }

	bool Initialize();

	bool Speak(string text, bool interrupt);

	void Cancel();

	void Shutdown();
}
