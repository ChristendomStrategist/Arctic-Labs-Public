using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using UnityEngine;

namespace PlagueIncAccess;

public static class PIALog
{
	private static string s_path;

	private static volatile bool s_disabled;

	private static readonly Queue<string> s_queue = new Queue<string>(256);

	private static readonly object s_queueLock = new object();

	private static readonly ManualResetEventSlim s_signal = new ManualResetEventSlim(initialState: false);

	private static Thread s_drain;

	private static volatile bool s_running;

	private const int MAX_QUEUE = 2048;

	public static void Disable()
	{
		s_disabled = true;
	}

	public static void Init(string preferredDir = null)
	{
		Init(preferredDir, "PIE-access.log");
	}

	public static void Init(string preferredDir, string fileName)
	{
		if (string.IsNullOrEmpty(fileName))
		{
			fileName = "PIE-access.log";
		}
		s_disabled = false;
		try
		{
			s_path = Path.Combine((!string.IsNullOrEmpty(preferredDir)) ? preferredDir : Directory.GetCurrentDirectory(), fileName);
			File.WriteAllText(s_path, $"=== PIE access log started {DateTime.Now:yyyy-MM-dd HH:mm:ss} ===\n", Encoding.UTF8);
		}
		catch
		{
			try
			{
				s_path = Path.Combine(Environment.GetEnvironmentVariable("LOCALAPPDATA") ?? Path.GetTempPath(), fileName);
				File.WriteAllText(s_path, $"=== PIE access log started {DateTime.Now:yyyy-MM-dd HH:mm:ss} ===\n", Encoding.UTF8);
			}
			catch
			{
				s_path = null;
			}
		}
		s_running = true;
		s_drain = new Thread(DrainLoop)
		{
			Name = "PIALog.Drain",
			IsBackground = true
		};
		try
		{
			s_drain.Start();
		}
		catch
		{
		}
	}

	public static void Info(string msg)
	{
		Enqueue("INFO", msg);
	}

	public static void Warn(string msg)
	{
		Enqueue("WARN", msg);
	}

	public static void Error(string msg)
	{
		Enqueue("ERROR", msg);
	}

	public static void Error(string context, Exception e)
	{
		Enqueue("ERROR", context + ": " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
	}

	private static void Enqueue(string level, string msg)
	{
		if (level == "ERROR" || level == "WARN")
		{
			try
			{
				if (level == "ERROR")
				{
					Debug.LogError("[PIE access] " + msg);
				}
				else
				{
					Debug.LogWarning("[PIE access] " + msg);
				}
			}
			catch
			{
			}
		}
		if (s_disabled)
		{
			return;
		}
		string item = $"{DateTime.Now:HH:mm:ss.fff} [{level}] {msg}\n";
		lock (s_queueLock)
		{
			if (s_queue.Count >= 2048)
			{
				int num = Math.Min(s_queue.Count, 32);
				string text = null;
				for (int i = 0; i < num; i++)
				{
					string text2 = s_queue.Dequeue();
					if (text2.IndexOf("[INFO]", StringComparison.Ordinal) > 0)
					{
						text = text2;
						break;
					}
					s_queue.Enqueue(text2);
				}
				if (text == null && s_queue.Count >= 2048)
				{
					s_queue.Dequeue();
				}
			}
			s_queue.Enqueue(item);
		}
		s_signal.Set();
	}

	private static void DrainLoop()
	{
		StringBuilder stringBuilder = new StringBuilder(8192);
		while (s_running)
		{
			s_signal.Wait();
			s_signal.Reset();
			int count;
			lock (s_queueLock)
			{
				count = s_queue.Count;
				while (s_queue.Count > 0)
				{
					stringBuilder.Append(s_queue.Dequeue());
				}
			}
			if (count == 0)
			{
				continue;
			}
			if (s_path == null)
			{
				stringBuilder.Length = 0;
				continue;
			}
			try
			{
				File.AppendAllText(s_path, stringBuilder.ToString(), Encoding.UTF8);
			}
			catch
			{
			}
			stringBuilder.Length = 0;
			if (!s_signal.IsSet)
			{
				Thread.Sleep(50);
			}
		}
	}
}
