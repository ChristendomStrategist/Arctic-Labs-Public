using System.Collections.Generic;

namespace PlagueIncAccess.ScreenReader;

public sealed class ScreenReader
{
	private IScreenReaderBackend _backend;

	public IScreenReaderBackend Backend => _backend;

	public string Name => _backend.Name;

	public bool IsAvailable => _backend.IsAvailable;

	public ScreenReader(IScreenReaderBackend backend)
	{
		_backend = backend;
	}

	public static ScreenReader CreateWithFallback(IEnumerable<IScreenReaderBackend> candidates)
	{
		IScreenReaderBackend screenReaderBackend = null;
		foreach (IScreenReaderBackend candidate in candidates)
		{
			if (candidate.Initialize())
			{
				screenReaderBackend = candidate;
				break;
			}
		}
		return new ScreenReader(screenReaderBackend ?? new NullBackend());
	}

	public bool Speak(string text, bool interrupt)
	{
		return _backend.Speak(text, interrupt);
	}

	public void Cancel()
	{
		_backend.Cancel();
	}

	public void Shutdown()
	{
		_backend.Shutdown();
	}

	public void SetBackend(IScreenReaderBackend next)
	{
		if (next != _backend)
		{
			_backend?.Shutdown();
			if (!next.Initialize())
			{
				next = new NullBackend();
			}
			_backend = next;
		}
	}
}
