using System;
using System.Collections.Generic;
using System.Threading;
using PlagueIncAccess.ScreenReader;

namespace PlagueIncAccess.Speech;

public sealed class SpeechMgr : IDisposable
{
	private readonly PlagueIncAccess.ScreenReader.ScreenReader _reader;

	private readonly LinkedList<QueuedSpeech>[] _queues;

	private readonly Dictionary<string, LinkedListNode<QueuedSpeech>> _coalesceIndex = new Dictionary<string, LinkedListNode<QueuedSpeech>>(StringComparer.Ordinal);

	private readonly object _lock = new object();

	private readonly ManualResetEventSlim _signal = new ManualResetEventSlim(initialState: false);

	private readonly Thread _worker;

	private volatile bool _running;

	private readonly List<SpeechOptimizer.SpokenRecord> _recentSpoken = new List<SpeechOptimizer.SpokenRecord>();

	public TimeSpan CoalesceDelay { get; set; } = TimeSpan.FromMilliseconds(80.0);

	public TimeSpan AmbientStaleAfter { get; set; } = TimeSpan.FromMilliseconds(1500.0);

	public SpeechMgr(PlagueIncAccess.ScreenReader.ScreenReader reader)
	{
		_reader = reader ?? throw new ArgumentNullException("reader");
		int num = 4;
		_queues = new LinkedList<QueuedSpeech>[num];
		for (int i = 0; i < num; i++)
		{
			_queues[i] = new LinkedList<QueuedSpeech>();
		}
		_running = true;
		_worker = new Thread(WorkerLoop)
		{
			Name = "PlagueIncAccess.SpeechMgr",
			IsBackground = true
		};
		_worker.Start();
	}

	public void Speak(string text, SpeechPriority priority = SpeechPriority.UI, string coalesceKey = null, bool interrupt = false)
	{
		text = PlagueIncAccess.Plugin.PopWords.NamePoints(text);
		if (string.IsNullOrEmpty(text))
		{
			return;
		}
		text = AccessibilityUtils.ResolveLocalisationTags(text);
		QueuedSpeech value = new QueuedSpeech(text, priority, coalesceKey, interrupt);
		lock (_lock)
		{
			if (coalesceKey != null && _coalesceIndex.TryGetValue(coalesceKey, out var value2))
			{
				value2.List.Remove(value2);
				LinkedListNode<QueuedSpeech> value3 = _queues[(int)priority].AddLast(value);
				_coalesceIndex[coalesceKey] = value3;
			}
			else
			{
				LinkedListNode<QueuedSpeech> value4 = _queues[(int)priority].AddLast(value);
				if (coalesceKey != null)
				{
					_coalesceIndex[coalesceKey] = value4;
				}
			}
			if (interrupt || priority == SpeechPriority.Critical)
			{
				_reader.Cancel();
			}
		}
		_signal.Set();
	}

	public void FlushBelow(SpeechPriority priority)
	{
		lock (_lock)
		{
			for (int i = 0; i < (int)priority; i++)
			{
				_queues[i].Clear();
			}
			List<string> list = new List<string>();
			foreach (KeyValuePair<string, LinkedListNode<QueuedSpeech>> item in _coalesceIndex)
			{
				if (item.Value.List == null)
				{
					list.Add(item.Key);
				}
			}
			foreach (string item2 in list)
			{
				_coalesceIndex.Remove(item2);
			}
			_reader.Cancel();
		}
	}

	public void FlushAll()
	{
		lock (_lock)
		{
			for (int i = 0; i < _queues.Length; i++)
			{
				_queues[i].Clear();
			}
			_coalesceIndex.Clear();
			_reader.Cancel();
		}
	}

	private void WorkerLoop()
	{
		while (_running)
		{
			QueuedSpeech? queuedSpeech = null;
			lock (_lock)
			{
				queuedSpeech = TryDequeueLocked();
			}
			if (!queuedSpeech.HasValue)
			{
				_signal.Wait(50);
				_signal.Reset();
				continue;
			}
			QueuedSpeech value = queuedSpeech.Value;
			if (value.CoalesceKey != null && !value.Interrupt && CoalesceDelay > TimeSpan.Zero)
			{
				Thread.Sleep(CoalesceDelay);
				lock (_lock)
				{
					if (_coalesceIndex.TryGetValue(value.CoalesceKey, out var value2) && (object)value2.Value.Text != value.Text)
					{
						continue;
					}
					_coalesceIndex.Remove(value.CoalesceKey);
					goto IL_00f7;
				}
			}
			goto IL_00f7;
			IL_00f7:
			if (value.Priority == SpeechPriority.Ambient && DateTime.UtcNow - value.EnqueuedAt > AmbientStaleAfter)
			{
				continue;
			}
			string text = value.Text;
			if (!value.Interrupt && (value.Priority == SpeechPriority.Ambient || value.Priority == SpeechPriority.Gameplay))
			{
				text = SpeechOptimizer.Optimize(text, _recentSpoken);
				if (text == null)
				{
					continue;
				}
			}
			try
			{
				_reader.Speak(text, value.Interrupt);
			}
			catch
			{
			}
			_recentSpoken.Add(new SpeechOptimizer.SpokenRecord
			{
				Text = text,
				At = DateTime.UtcNow
			});
			if (_recentSpoken.Count > 5)
			{
				_recentSpoken.RemoveAt(0);
			}
			if (value.Priority != 0 || value.Interrupt)
			{
				continue;
			}
			int num = Math.Min(3000, 250 + text.Length * 55);
			DateTime dateTime = DateTime.UtcNow.AddMilliseconds(num);
			while (_running && DateTime.UtcNow < dateTime)
			{
				bool flag;
				lock (_lock)
				{
					flag = _queues[1].Count > 0 || _queues[2].Count > 0 || _queues[3].Count > 0;
				}
				if (flag)
				{
					break;
				}
				Thread.Sleep(40);
			}
		}
	}

	private QueuedSpeech? TryDequeueLocked()
	{
		for (int num = _queues.Length - 1; num >= 0; num--)
		{
			LinkedList<QueuedSpeech> linkedList = _queues[num];
			if (linkedList.Count != 0)
			{
				LinkedListNode<QueuedSpeech> first = linkedList.First;
				linkedList.RemoveFirst();
				if (first.Value.CoalesceKey != null && _coalesceIndex.TryGetValue(first.Value.CoalesceKey, out var value) && value == first)
				{
					_coalesceIndex.Remove(first.Value.CoalesceKey);
				}
				return first.Value;
			}
		}
		return null;
	}

	public void Dispose()
	{
		_running = false;
		_signal.Set();
		try
		{
			_worker.Join(500);
		}
		catch
		{
		}
		FlushAll();
		_reader.Shutdown();
		_signal.Dispose();
	}
}
