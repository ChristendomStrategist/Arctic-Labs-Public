using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace PlagueIncAccess.ScreenReader;

// Speech and braille through Prism (prism.dll), which finds the running screen reader itself and
// falls back to the voices in Windows.
//
// Every Prism call is made on one thread of our own: some of its readers are COM objects, and a
// reader that has stopped answering must not hold up the game. Prism stays with the reader it chose
// even after that reader closes, so a failed line makes it choose again, and while it is on a
// Windows voice it looks for a reader that has started since.
public sealed class PrismBackend : IScreenReaderBackend
{
	private const int Ok = 0;
	private const ulong SupportedNow = 1uL << 0;
	private const ulong SupportsBraille = 1uL << 4;
	private const ulong IsScreenReader = 1uL << 56;
	private const ulong ExplicitOnly = 1uL << 58;
	private const int LookAgainMs = 3000;
	private const int StartupWaitMs = 10000;

	private struct Job
	{
		public string Text;
		public bool Interrupt;
	}

	private readonly object _lock = new object();
	private readonly Queue<Job> _jobs = new Queue<Job>();
	private readonly ManualResetEvent _ready = new ManualResetEvent(false);
	private Thread _thread;
	private bool _cancel;
	private bool _stop;
	private volatile bool _available;
	private volatile string _name = "Prism";

	// Only touched on the Prism thread.
	private IntPtr _context;
	private IntPtr _backend;
	private ulong _features;
	private int _lastLook;

	public string Name => _name;

	public bool IsAvailable => _available;

	public bool Initialize()
	{
		if (_thread != null)
		{
			return _available;
		}
		_thread = new Thread(Run) { IsBackground = true, Name = "PIE Access Prism" };
		_thread.Start();
		if (!_ready.WaitOne(StartupWaitMs))
		{
			// A reader slow to answer is still a reader; lines wait for it in the queue.
			PIALog.Warn("Prism is still starting after " + StartupWaitMs + " ms");
			_available = true;
		}
		return _available;
	}

	public bool Speak(string text, bool interrupt)
	{
		if (!_available || string.IsNullOrEmpty(text))
		{
			return false;
		}
		lock (_lock)
		{
			if (interrupt)
			{
				_jobs.Clear();
			}
			_jobs.Enqueue(new Job { Text = text, Interrupt = interrupt });
			Monitor.Pulse(_lock);
		}
		return true;
	}

	public void Cancel()
	{
		if (!_available)
		{
			return;
		}
		lock (_lock)
		{
			_jobs.Clear();
			_cancel = true;
			Monitor.Pulse(_lock);
		}
	}

	public void Shutdown()
	{
		_available = false;
		lock (_lock)
		{
			_stop = true;
			Monitor.Pulse(_lock);
		}
		_thread?.Join(1000);
	}

	private void Run()
	{
		try
		{
			_context = prism_init(IntPtr.Zero);
			_available = _context != IntPtr.Zero && Choose();
			if (!_available)
			{
				PIALog.Warn("Prism found nothing to speak with");
			}
		}
		catch (Exception e)
		{
			_available = false;
			PIALog.Error("Prism did not start", e);
		}
		_ready.Set();
		if (_available)
		{
			Loop();
		}
		try
		{
			Release();
			if (_context != IntPtr.Zero)
			{
				prism_shutdown(_context);
				_context = IntPtr.Zero;
			}
		}
		catch (Exception e)
		{
			PIALog.Error("Prism did not close", e);
		}
	}

	private void Loop()
	{
		while (true)
		{
			bool cancel;
			Job? job = null;
			lock (_lock)
			{
				while (!_stop && !_cancel && _jobs.Count == 0)
				{
					Monitor.Wait(_lock);
				}
				if (_stop)
				{
					return;
				}
				cancel = _cancel;
				_cancel = false;
				if (_jobs.Count > 0)
				{
					job = _jobs.Dequeue();
				}
			}
			try
			{
				if (cancel && _backend != IntPtr.Zero)
				{
					prism_backend_stop(_backend);
				}
				if (job.HasValue)
				{
					Say(job.Value);
				}
			}
			catch (Exception e)
			{
				PIALog.Error("Prism", e);
			}
		}
	}

	private void Say(Job job)
	{
		if ((_features & IsScreenReader) == 0 && Environment.TickCount - _lastLook > LookAgainMs)
		{
			_lastLook = Environment.TickCount;
			if (_backend == IntPtr.Zero || ReaderRunning())
			{
				Choose();
			}
		}
		if (_backend == IntPtr.Zero)
		{
			return;
		}
		byte[] text = Utf8(job.Text);
		int error = prism_backend_speak(_backend, text, job.Interrupt);
		if (error != Ok)
		{
			PIALog.Warn(_name + " did not take a line (" + ErrorText(error) + "), choosing again");
			if (!Choose())
			{
				return;
			}
			error = prism_backend_speak(_backend, text, job.Interrupt);
			if (error != Ok)
			{
				PIALog.Warn(_name + " did not take it either: " + ErrorText(error));
				return;
			}
		}
		// Not prism_backend_output: that reports a braille failure as if the line went unspoken.
		if ((_features & SupportsBraille) != 0)
		{
			prism_backend_braille(_backend, text);
		}
	}

	private bool Choose()
	{
		Release();
		_lastLook = Environment.TickCount;
		_backend = prism_registry_create_best(_context);
		if (_backend == IntPtr.Zero)
		{
			return false;
		}
		_features = prism_backend_get_features(_backend);
		_name = Marshal.PtrToStringAnsi(prism_backend_name(_backend)) ?? "Prism";
		PIALog.Info("Prism speaks through " + _name);
		return true;
	}

	private void Release()
	{
		if (_backend != IntPtr.Zero)
		{
			prism_backend_free(_backend);
			_backend = IntPtr.Zero;
		}
		_features = 0;
	}

	private bool ReaderRunning()
	{
		const ulong wanted = SupportedNow | IsScreenReader;
		ulong count = prism_registry_count(_context).ToUInt64();
		for (ulong i = 0; i < count; i++)
		{
			IntPtr candidate = prism_registry_create(_context, prism_registry_id_at(_context, new UIntPtr(i)));
			if (candidate == IntPtr.Zero)
			{
				continue;
			}
			ulong features = prism_backend_get_features(candidate);
			prism_backend_free(candidate);
			if ((features & (wanted | ExplicitOnly)) == wanted)
			{
				return true;
			}
		}
		return false;
	}

	private static byte[] Utf8(string text)
	{
		// Half a surrogate pair becomes a replacement character here; Prism refuses invalid text.
		return Encoding.UTF8.GetBytes(text.Replace('\0', ' ') + "\0");
	}

	private static string ErrorText(int error)
	{
		return Marshal.PtrToStringAnsi(prism_error_string(error)) ?? error.ToString();
	}

	private const string DLL = "prism.dll";
	private const CallingConvention CC = CallingConvention.Cdecl;

	[DllImport(DLL, CallingConvention = CC)]
	private static extern IntPtr prism_init(IntPtr config);

	[DllImport(DLL, CallingConvention = CC)]
	private static extern void prism_shutdown(IntPtr context);

	[DllImport(DLL, CallingConvention = CC)]
	private static extern UIntPtr prism_registry_count(IntPtr context);

	[DllImport(DLL, CallingConvention = CC)]
	private static extern ulong prism_registry_id_at(IntPtr context, UIntPtr index);

	[DllImport(DLL, CallingConvention = CC)]
	private static extern IntPtr prism_registry_create(IntPtr context, ulong id);

	[DllImport(DLL, CallingConvention = CC)]
	private static extern IntPtr prism_registry_create_best(IntPtr context);

	[DllImport(DLL, CallingConvention = CC)]
	private static extern void prism_backend_free(IntPtr backend);

	[DllImport(DLL, CallingConvention = CC)]
	private static extern IntPtr prism_backend_name(IntPtr backend);

	[DllImport(DLL, CallingConvention = CC)]
	private static extern ulong prism_backend_get_features(IntPtr backend);

	[DllImport(DLL, CallingConvention = CC)]
	private static extern int prism_backend_speak(IntPtr backend, byte[] text, [MarshalAs(UnmanagedType.I1)] bool interrupt);

	[DllImport(DLL, CallingConvention = CC)]
	private static extern int prism_backend_braille(IntPtr backend, byte[] text);

	[DllImport(DLL, CallingConvention = CC)]
	private static extern int prism_backend_stop(IntPtr backend);

	[DllImport(DLL, CallingConvention = CC)]
	private static extern IntPtr prism_error_string(int error);
}
