using System;
using System.Collections.Generic;

namespace PlagueIncAccess.Input;

public sealed class InputMgr
{
	private readonly List<InputContext> _stack = new List<InputContext>();

	public bool IsBlocked { get; set; }

	public InputContext Top
	{
		get
		{
			if (_stack.Count != 0)
			{
				return _stack[_stack.Count - 1];
			}
			return null;
		}
	}

	public event Action<LogicalAction> OnAction;

	public event Action<char> OnText;

	public void Push(InputContext ctx)
	{
		if (ctx == null)
		{
			throw new ArgumentNullException("ctx");
		}
		_stack.Add(ctx);
	}

	public InputContext Pop()
	{
		if (_stack.Count == 0)
		{
			return null;
		}
		InputContext result = _stack[_stack.Count - 1];
		_stack.RemoveAt(_stack.Count - 1);
		return result;
	}

	public void Clear()
	{
		_stack.Clear();
	}

	public bool OnKey(KeyChord chord)
	{
		for (int num = _stack.Count - 1; num >= 0; num--)
		{
			InputContext inputContext = _stack[num];
			if (inputContext.TryResolve(chord, out var action))
			{
				this.OnAction?.Invoke(action);
				return true;
			}
			if (!inputContext.FallThrough)
			{
				return false;
			}
		}
		return false;
	}

	public bool OnKey(int keyCode)
	{
		return OnKey(new KeyChord(keyCode));
	}

	public void OnTextInput(char ch)
	{
		this.OnText?.Invoke(ch);
	}
}
