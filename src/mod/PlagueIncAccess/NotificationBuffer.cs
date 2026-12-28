using System;
using System.Collections.Generic;
using System.Reflection;

namespace PlagueIncAccess;

public sealed class NotificationBuffer
{
	public struct Entry
	{
		public string Text;

		public DateTime At;
	}

	private const int BUF_CAPACITY = 32;

	private readonly Dictionary<BufferKind, LinkedList<Entry>> _buffers = new Dictionary<BufferKind, LinkedList<Entry>>();

	private readonly Dictionary<BufferKind, int> _cursors = new Dictionary<BufferKind, int>();

	private BufferKind _activeKind;

	private readonly object _lock = new object();

	public BufferKind ActiveKind
	{
		get
		{
			lock (_lock)
			{
				return _activeKind;
			}
		}
	}

	public NotificationBuffer()
	{
		foreach (BufferKind value in Enum.GetValues(typeof(BufferKind)))
		{
			_buffers[value] = new LinkedList<Entry>();
			_cursors[value] = -1;
		}
		_activeKind = BufferKind.All;
	}

	public void Add(BufferKind kind, string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return;
		}
		lock (_lock)
		{
			LinkedList<Entry> linkedList = _buffers[kind];
			linkedList.AddFirst(new Entry
			{
				Text = text,
				At = DateTime.UtcNow
			});
			while (linkedList.Count > 32)
			{
				linkedList.RemoveLast();
			}
			_cursors[kind] = -1;
		}
	}

	private static bool IsMpActive()
	{
		try
		{
			Type type = ResolveType("CGameManager");
			if (type == null)
			{
				return false;
			}
			PropertyInfo property = type.GetProperty("IsMultiplayerGame", BindingFlags.Static | BindingFlags.Public);
			if (property == null)
			{
				return false;
			}
			object value = property.GetValue(null, null);
			bool flag = false;
			int num;
			if (value is bool)
			{
				flag = (bool)value;
				num = 1;
			}
			else
			{
				num = 0;
			}
			return (byte)(num & (flag ? 1 : 0)) != 0;
		}
		catch
		{
			return false;
		}
	}

	private static Type ResolveType(string name)
	{
		Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
		foreach (Assembly assembly in assemblies)
		{
			Type[] types;
			try
			{
				types = assembly.GetTypes();
			}
			catch (ReflectionTypeLoadException ex)
			{
				types = ex.Types;
			}
			catch
			{
				continue;
			}
			if (types == null)
			{
				continue;
			}
			Type[] array = types;
			foreach (Type type in array)
			{
				if (type != null && type.Name == name)
				{
					return type;
				}
			}
		}
		return null;
	}

	private static bool IsKindVisible(BufferKind k)
	{
		if (k == BufferKind.MP || k == BufferKind.Chat)
		{
			return IsMpActive();
		}
		return true;
	}

	public string CycleType()
	{
		return CycleType(forward: true);
	}

	public string CycleType(bool forward)
	{
		lock (_lock)
		{
			int length = Enum.GetValues(typeof(BufferKind)).Length;
			int num = (forward ? 1 : (-1));
			int num2 = (int)_activeKind;
			BufferKind bufferKind;
			do
			{
				num2 += num;
				if (num2 < 0)
				{
					return _activeKind.ToString() + ". Already on first buffer.";
				}
				if (num2 >= length)
				{
					return _activeKind.ToString() + ". Already on last buffer.";
				}
				bufferKind = (BufferKind)num2;
			}
			while (!IsKindVisible(bufferKind));
			_activeKind = bufferKind;
			int num3 = TotalCountForKind(_activeKind);
			return _activeKind.ToString() + ", " + num3 + " item" + ((num3 == 1) ? "" : "s") + ".";
		}
	}

	private int TotalCountForKind(BufferKind k)
	{
		if (k != 0)
		{
			return _buffers[k].Count;
		}
		int num = 0;
		foreach (BufferKind value in Enum.GetValues(typeof(BufferKind)))
		{
			if (value != 0 && IsKindVisible(value))
			{
				num += _buffers[value].Count;
			}
		}
		return num;
	}

	private List<Entry> BuildMergedAll()
	{
		List<Entry> list = new List<Entry>();
		foreach (BufferKind value in Enum.GetValues(typeof(BufferKind)))
		{
			if (value == BufferKind.All || !IsKindVisible(value))
			{
				continue;
			}
			foreach (Entry item in _buffers[value])
			{
				list.Add(new Entry
				{
					Text = value.ToString() + ": " + item.Text,
					At = item.At
				});
			}
		}
		list.Sort((Entry a, Entry b) => b.At.CompareTo(a.At));
		return list;
	}

	public string Previous()
	{
		return Walk(1);
	}

	public string Next()
	{
		return Walk(-1);
	}

	private string Walk(int direction)
	{
		lock (_lock)
		{
			List<Entry> list = ((_activeKind == BufferKind.All) ? BuildMergedAll() : new List<Entry>(_buffers[_activeKind]));
			int count = list.Count;
			if (count == 0)
			{
				return $"{_activeKind} buffer empty.";
			}
			int num = _cursors[_activeKind];
			if (num < 0)
			{
				num = 0;
			}
			else
			{
				int num2 = num + direction;
				if (num2 < 0)
				{
					return "Newest " + _activeKind.ToString().ToLowerInvariant() + " entry.";
				}
				if (num2 >= count)
				{
					return "Oldest " + _activeKind.ToString().ToLowerInvariant() + " entry.";
				}
				num = num2;
			}
			_cursors[_activeKind] = num;
			if (_activeKind == BufferKind.All)
			{
				return (num < list.Count) ? list[num].Text : "(entry missing)";
			}
			LinkedList<Entry> linkedList = _buffers[_activeKind];
			int num3 = 0;
			foreach (Entry item in linkedList)
			{
				if (num3 == num)
				{
					return item.Text;
				}
				num3++;
			}
			return "(entry missing)";
		}
	}

	public string JumpToOldest()
	{
		lock (_lock)
		{
			List<Entry> list = ((_activeKind == BufferKind.All) ? BuildMergedAll() : new List<Entry>(_buffers[_activeKind]));
			int count = list.Count;
			if (count == 0)
			{
				return $"{_activeKind} buffer empty.";
			}
			int num = count - 1;
			_cursors[_activeKind] = num;
			return "Oldest. " + list[num].Text;
		}
	}

	public string JumpToNewest()
	{
		lock (_lock)
		{
			List<Entry> list = ((_activeKind == BufferKind.All) ? BuildMergedAll() : new List<Entry>(_buffers[_activeKind]));
			if (list.Count == 0)
			{
				return $"{_activeKind} buffer empty.";
			}
			_cursors[_activeKind] = 0;
			return "Newest. " + list[0].Text;
		}
	}

	public void Clear(BufferKind kind)
	{
		lock (_lock)
		{
			_buffers[kind].Clear();
			_cursors[kind] = -1;
		}
	}

	public void ClearAll()
	{
		lock (_lock)
		{
			foreach (KeyValuePair<BufferKind, LinkedList<Entry>> buffer in _buffers)
			{
				buffer.Value.Clear();
			}
			foreach (BufferKind item in new List<BufferKind>(_cursors.Keys))
			{
				_cursors[item] = -1;
			}
		}
	}
}
