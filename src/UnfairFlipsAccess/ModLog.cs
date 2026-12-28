using System;
using System.IO;
using System.Text;

namespace UnfairFlipsAccess;

internal static class ModLog
{
	private static string _path;

	private static readonly object _gate = new object();

	public static void Init(string dllDir)
	{
		try
		{
			_path = Path.Combine(dllDir ?? ".", "UnfairFlipsAccess.log");
			File.WriteAllText(_path, "Unfair Flips Access log - " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + Environment.NewLine, Encoding.UTF8);
		}
		catch
		{
			_path = null;
		}
	}

	public static void Info(string msg)
	{
		Write("INFO ", msg);
	}

	public static void Warn(string msg)
	{
		Write("WARN ", msg);
	}

	public static void Error(string msg)
	{
		Write("ERROR", msg);
	}

	public static void Error(string msg, Exception e)
	{
		Write("ERROR", msg + " :: " + ((e == null) ? "(null)" : e.ToString()));
	}

	private static void Write(string level, string msg)
	{
		if (_path == null)
		{
			return;
		}
		try
		{
			lock (_gate)
			{
				File.AppendAllText(_path, DateTime.Now.ToString("HH:mm:ss.fff") + " [" + level + "] " + msg + Environment.NewLine, Encoding.UTF8);
			}
		}
		catch
		{
		}
	}
}
