using System;
using System.IO;
using System.Runtime.InteropServices;

namespace PlagueIncAccess.ScreenReader;

public sealed class NvdaBackend : IScreenReaderBackend
{
	private const string DLL = "nvdaControllerClient64.dll";

	public string Name => "NVDA";

	public bool IsAvailable => SafeTestRunning() == 0;

	public bool Initialize()
	{
		try
		{
			string text = Path.Combine(Directory.GetCurrentDirectory(), "PlagueIncEvolved_Data", "Managed");
			string text2 = Path.Combine(text, "Accessibility");
			string modFolder = ModHealth.ModFolder();
			if (!string.IsNullOrEmpty(modFolder))
			{
				AppendToPath(modFolder);
			}
			AppendToPath(text);
			if (Directory.Exists(text2))
			{
				AppendToPath(text2);
			}
			PIALog.Info("NvdaBackend: PATH augmented with mod=[" + modFolder + "] managed=[" + text + "] accessibility=[" + text2 + "]");
		}
		catch (Exception e)
		{
			PIALog.Error("NvdaBackend.PATH augment failed", e);
		}
		try
		{
			int num = nvdaController_testIfRunning();
			PIALog.Info($"NvdaBackend: nvdaController_testIfRunning => {num} (0 means NVDA is running)");
			return num == 0;
		}
		catch (DllNotFoundException ex)
		{
			PIALog.Warn("NvdaBackend: nvdaControllerClient64.dll not found (" + ex.Message + "). Falling through to Tolk/SAPI.");
			return false;
		}
		catch (Exception e2)
		{
			PIALog.Error("NvdaBackend.Initialize", e2);
			return false;
		}
	}

	private static int SafeTestRunning()
	{
		try
		{
			return nvdaController_testIfRunning();
		}
		catch
		{
			return 1;
		}
	}

	private static void AppendToPath(string dir)
	{
		string text = Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.Process) ?? "";
		if (text.IndexOf(dir, StringComparison.OrdinalIgnoreCase) < 0)
		{
			Environment.SetEnvironmentVariable("PATH", text + ";" + dir, EnvironmentVariableTarget.Process);
		}
	}

	public bool Speak(string text, bool interrupt)
	{
		if (string.IsNullOrEmpty(text))
		{
			return false;
		}
		try
		{
			if (interrupt)
			{
				nvdaController_cancelSpeech();
			}
			return nvdaController_speakText(text) == 0;
		}
		catch
		{
			return false;
		}
	}

	public void Cancel()
	{
		try
		{
			nvdaController_cancelSpeech();
		}
		catch
		{
		}
	}

	public void Shutdown()
	{
	}

	[DllImport("nvdaControllerClient64.dll", CallingConvention = CallingConvention.StdCall, CharSet = CharSet.Unicode)]
	private static extern int nvdaController_speakText([MarshalAs(UnmanagedType.LPWStr)] string text);

	[DllImport("nvdaControllerClient64.dll", CallingConvention = CallingConvention.StdCall)]
	private static extern int nvdaController_cancelSpeech();

	[DllImport("nvdaControllerClient64.dll", CallingConvention = CallingConvention.StdCall)]
	private static extern int nvdaController_testIfRunning();

	[DllImport("nvdaControllerClient64.dll", CallingConvention = CallingConvention.StdCall, CharSet = CharSet.Unicode)]
	private static extern int nvdaController_brailleMessage([MarshalAs(UnmanagedType.LPWStr)] string text);
}
