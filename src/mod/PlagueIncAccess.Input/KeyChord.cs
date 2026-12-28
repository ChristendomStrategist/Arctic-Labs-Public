using System;

namespace PlagueIncAccess.Input;

public readonly struct KeyChord : IEquatable<KeyChord>
{
	public readonly int KeyCode;

	public readonly bool Shift;

	public readonly bool Ctrl;

	public readonly bool Alt;

	public KeyChord(int keyCode, bool shift = false, bool ctrl = false, bool alt = false)
	{
		KeyCode = keyCode;
		Shift = shift;
		Ctrl = ctrl;
		Alt = alt;
	}

	public bool Equals(KeyChord o)
	{
		if (KeyCode == o.KeyCode && Shift == o.Shift && Ctrl == o.Ctrl)
		{
			return Alt == o.Alt;
		}
		return false;
	}

	public override bool Equals(object obj)
	{
		if (obj is KeyChord o)
		{
			return Equals(o);
		}
		return false;
	}

	public override int GetHashCode()
	{
		int num = KeyCode;
		if (Shift)
		{
			num |= 0x1000000;
		}
		if (Ctrl)
		{
			num |= 0x2000000;
		}
		if (Alt)
		{
			num |= 0x4000000;
		}
		return num;
	}

	public static bool operator ==(KeyChord a, KeyChord b)
	{
		return a.Equals(b);
	}

	public static bool operator !=(KeyChord a, KeyChord b)
	{
		return !a.Equals(b);
	}
}
