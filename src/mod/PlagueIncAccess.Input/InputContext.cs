using System.Collections.Generic;

namespace PlagueIncAccess.Input;

public sealed class InputContext
{
	public string Name { get; }

	public Dictionary<KeyChord, LogicalAction> Bindings { get; } = new Dictionary<KeyChord, LogicalAction>();

	public bool FallThrough { get; set; } = true;

	public InputContext(string name)
	{
		Name = name;
	}

	public void Bind(KeyChord chord, LogicalAction action)
	{
		Bindings[chord] = action;
	}

	public void Bind(int keyCode, LogicalAction action)
	{
		Bindings[new KeyChord(keyCode)] = action;
	}

	public void BindShift(int keyCode, LogicalAction action)
	{
		Bindings[new KeyChord(keyCode, shift: true)] = action;
	}

	public bool TryResolve(KeyChord chord, out LogicalAction action)
	{
		return Bindings.TryGetValue(chord, out action);
	}
}
